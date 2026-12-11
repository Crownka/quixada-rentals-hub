using System.Globalization;
using System.Text.Json;
using QuixadaRentals.Api.Models;

namespace QuixadaRentals.Api.Parsing;

public sealed class WebhookParseResult
{
    public bool IsIgnored { get; init; }

    public string? IgnoreReason { get; init; }

    public IncomingMessage? Message { get; init; }

    public string? GroupName { get; init; }

    public string? InstanceName { get; init; }
}

/// <summary>
/// Interpreta payloads JSON de coletores automáticos de WhatsApp.
/// Suporta o formato da Evolution API (evento "messages.upsert") e um formato simples:
/// { "text", "senderPhone", "groupName", "externalId" }.
/// </summary>
public sealed class WhatsAppWebhookParser
{
    public WebhookParseResult Parse(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object)
        {
            return Ignored("Payload inválido: esperado um objeto JSON.");
        }

        var instance = FirstString(payload, "instance", "instanceName");
        var eventName = FirstString(payload, "event");

        if (eventName is not null)
        {
            var normalizedEvent = eventName.Trim().ToLowerInvariant().Replace('_', '.');
            if (normalizedEvent != "messages.upsert")
            {
                return Ignored($"Evento '{eventName}' ignorado: apenas 'messages.upsert' é processado.", instance);
            }
        }

        var data = Find(payload, "data");

        if (data is { ValueKind: JsonValueKind.Array } dataArray)
        {
            data = dataArray.GetArrayLength() > 0 ? dataArray[0] : null;
        }

        if (data is { ValueKind: JsonValueKind.Object } dataObject)
        {
            var nestedMessages = Find(dataObject, "messages");
            if (nestedMessages is { ValueKind: JsonValueKind.Array } nestedArray && nestedArray.GetArrayLength() > 0)
            {
                dataObject = nestedArray[0];
            }

            return ParseEvolution(payload, dataObject, instance);
        }

        return ParseFlat(payload, instance);
    }

    private static WebhookParseResult ParseEvolution(JsonElement root, JsonElement data, string? instance)
    {
        var key = Find(data, "key");
        var remoteJid = FirstString(key, "remoteJid");
        var participant = FirstString(key, "participant");
        var externalId = FirstString(key, "id");

        if (remoteJid is not null && remoteJid.EndsWith("@broadcast", StringComparison.OrdinalIgnoreCase))
        {
            return Ignored("Mensagem de status/broadcast ignorada.", instance);
        }

        var isGroup = remoteJid?.EndsWith("@g.us", StringComparison.OrdinalIgnoreCase) == true;

        var message = Find(data, "message");
        var text = FirstString(message, "conversation")
            ?? ReadString(FindPath(message, "extendedTextMessage", "text"))
            ?? ReadString(FindPath(message, "imageMessage", "caption"))
            ?? ReadString(FindPath(message, "videoMessage", "caption"))
            ?? ReadString(FindPath(message, "documentMessage", "caption"))
            ?? ReadString(FindPath(message, "ephemeralMessage", "message", "extendedTextMessage", "text"))
            ?? ReadString(FindPath(message, "ephemeralMessage", "message", "conversation"));

        var groupName = FirstString(root, "groupName", "group")
            ?? FirstString(data, "groupName", "subject")
            ?? (isGroup ? remoteJid : null);

        if (string.IsNullOrWhiteSpace(text))
        {
            return Ignored("Mensagem sem conteúdo de texto (mídia, figurinha ou evento de sistema).", instance, groupName);
        }

        var senderPhone = NormalizeSenderPhone(participant) ?? (isGroup ? null : NormalizeSenderPhone(remoteJid));

        return new WebhookParseResult
        {
            GroupName = groupName,
            InstanceName = instance,
            Message = new IncomingMessage
            {
                Text = text,
                SenderPhone = senderPhone,
                SenderName = FirstString(data, "pushName", "senderName"),
                ExternalId = externalId,
                GroupName = groupName,
                SentAtUtc = ParseTimestamp(Find(data, "messageTimestamp"))
            }
        };
    }

    private static WebhookParseResult ParseFlat(JsonElement root, string? instance)
    {
        var text = FirstString(root, "text", "message", "body", "content");
        var groupName = FirstString(root, "groupName", "group");

        if (string.IsNullOrWhiteSpace(text))
        {
            return Ignored("Mensagem sem conteúdo de texto.", instance, groupName);
        }

        return new WebhookParseResult
        {
            GroupName = groupName,
            InstanceName = instance,
            Message = new IncomingMessage
            {
                Text = text,
                SenderPhone = NormalizeSenderPhone(FirstString(root, "senderPhone", "sender_phone", "phone", "from", "sender")),
                SenderName = FirstString(root, "senderName", "pushName", "name"),
                ExternalId = FirstString(root, "externalId", "external_id", "messageId", "id"),
                GroupName = groupName,
                SentAtUtc = ParseTimestamp(Find(root, "timestamp") ?? Find(root, "sentAt"))
            }
        };
    }

    public static string? NormalizeSenderPhone(string? rawJidOrPhone)
    {
        if (string.IsNullOrWhiteSpace(rawJidOrPhone))
        {
            return null;
        }

        var value = rawJidOrPhone.Trim();
        if (value.Contains("@lid", StringComparison.OrdinalIgnoreCase)
            || value.Contains("@g.us", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var atIndex = value.IndexOf('@');
        if (atIndex >= 0)
        {
            value = value[..atIndex];
        }

        var colonIndex = value.IndexOf(':');
        if (colonIndex >= 0)
        {
            value = value[..colonIndex];
        }

        return ListingMessageParser.NormalizePhoneNumber(value);
    }

    private static DateTime? ParseTimestamp(JsonElement? element)
    {
        if (element is not { } value)
        {
            return null;
        }

        switch (value.ValueKind)
        {
            case JsonValueKind.Number when value.TryGetInt64(out var number):
                return FromUnix(number);
            case JsonValueKind.String:
                var text = value.GetString();
                if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedNumber))
                {
                    return FromUnix(parsedNumber);
                }

                if (DateTimeOffset.TryParse(
                        text,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal,
                        out var parsedDate))
                {
                    return parsedDate.UtcDateTime;
                }

                return null;
            case JsonValueKind.Object:
                // Alguns coletores serializam Long do protobuf como { "low": ..., "high": ... }.
                var low = Find(value, "low");
                if (low is { ValueKind: JsonValueKind.Number } lowValue && lowValue.TryGetInt64(out var lowNumber))
                {
                    return FromUnix(lowNumber);
                }

                return null;
            default:
                return null;
        }
    }

    private static DateTime? FromUnix(long value)
    {
        try
        {
            var dateTime = value > 100_000_000_000
                ? DateTimeOffset.FromUnixTimeMilliseconds(value)
                : DateTimeOffset.FromUnixTimeSeconds(value);

            return dateTime.UtcDateTime;
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static WebhookParseResult Ignored(string reason, string? instance = null, string? groupName = null)
    {
        return new WebhookParseResult
        {
            IsIgnored = true,
            IgnoreReason = reason,
            InstanceName = instance,
            GroupName = groupName
        };
    }

    private static JsonElement? Find(JsonElement? parent, string name)
    {
        if (parent is not { ValueKind: JsonValueKind.Object } objectElement)
        {
            return null;
        }

        foreach (var property in objectElement.EnumerateObject())
        {
            if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return property.Value;
            }
        }

        return null;
    }

    private static JsonElement? FindPath(JsonElement? root, params string[] path)
    {
        var current = root;
        foreach (var segment in path)
        {
            current = Find(current, segment);
            if (current is null)
            {
                return null;
            }
        }

        return current;
    }

    private static string? ReadString(JsonElement? element)
    {
        if (element is not { } value)
        {
            return null;
        }

        var text = value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };

        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static string? FirstString(JsonElement? parent, params string[] names)
    {
        foreach (var name in names)
        {
            var text = ReadString(Find(parent, name));
            if (text is not null)
            {
                return text;
            }
        }

        return null;
    }
}
