using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using QuixadaRentals.Api.Models;

namespace QuixadaRentals.Api.Parsing;

/// <summary>
/// Converte o .txt exportado do WhatsApp ("dd/mm/aaaa HH:mm - Remetente: mensagem")
/// em mensagens individuais, juntando mensagens de várias linhas e descartando
/// linhas de sistema, mídia oculta e mensagens apagadas.
/// </summary>
public sealed partial class WhatsAppExportParser
{
    private const int MaxSenderLength = 64;
    private static readonly TimeSpan BrazilOffset = TimeSpan.FromHours(-3);

    private static readonly HashSet<string> NoiseMessages = new(StringComparer.Ordinal)
    {
        "mensagem apagada",
        "esta mensagem foi apagada",
        "voce apagou esta mensagem",
        "<midia oculta>",
        "<media omitted>",
        "null"
    };

    public IReadOnlyList<IncomingMessage> Parse(string? rawExport)
    {
        if (string.IsNullOrWhiteSpace(rawExport))
        {
            return [];
        }

        var lines = Sanitize(rawExport).Split('\n');
        var messages = new List<IncomingMessage>();
        PendingMessage? current = null;

        foreach (var line in lines)
        {
            var header = TryParseHeader(line);
            if (header is not null)
            {
                Flush(current, messages);
                current = header;
                continue;
            }

            // Linhas de continuação só pertencem a mensagens de usuário (não a linhas de sistema).
            if (current?.Sender is not null)
            {
                current.Text.Append('\n').Append(line);
            }
        }

        Flush(current, messages);
        return messages;
    }

    private static void Flush(PendingMessage? pending, List<IncomingMessage> messages)
    {
        if (pending?.Sender is null)
        {
            return;
        }

        var text = EditedMarkerRegex().Replace(pending.Text.ToString(), string.Empty).Trim();
        if (text.Length == 0 || IsNoise(text))
        {
            return;
        }

        var sender = pending.Sender.TrimStart('~').Trim();
        string? senderPhone = null;
        string? senderName = null;

        if (PhoneLikeSenderRegex().IsMatch(sender))
        {
            senderPhone = ListingMessageParser.NormalizePhoneNumber(sender);
        }
        else if (sender.Length > 0)
        {
            senderName = sender;
        }

        messages.Add(new IncomingMessage
        {
            Text = text,
            SenderPhone = senderPhone,
            SenderName = senderName,
            SentAtUtc = pending.SentAtUtc
        });
    }

    private static PendingMessage? TryParseHeader(string line)
    {
        var match = AndroidHeaderRegex().Match(line);
        if (!match.Success)
        {
            match = IosHeaderRegex().Match(line);
        }

        if (!match.Success)
        {
            return null;
        }

        var sentAtUtc = BuildTimestamp(match);
        var rest = match.Groups["rest"].Value;
        var separatorIndex = rest.IndexOf(": ", StringComparison.Ordinal);

        // Sem "Remetente: " (ou remetente implausível) => linha de sistema.
        if (separatorIndex <= 0 || separatorIndex > MaxSenderLength)
        {
            return new PendingMessage { Sender = null, SentAtUtc = sentAtUtc };
        }

        var pending = new PendingMessage
        {
            Sender = rest[..separatorIndex].Trim(),
            SentAtUtc = sentAtUtc
        };
        pending.Text.Append(rest[(separatorIndex + 2)..]);

        return pending;
    }

    private static DateTime? BuildTimestamp(Match match)
    {
        try
        {
            var day = int.Parse(match.Groups["d"].Value, CultureInfo.InvariantCulture);
            var month = int.Parse(match.Groups["m"].Value, CultureInfo.InvariantCulture);
            var year = int.Parse(match.Groups["y"].Value, CultureInfo.InvariantCulture);
            var hour = int.Parse(match.Groups["h"].Value, CultureInfo.InvariantCulture);
            var minute = int.Parse(match.Groups["min"].Value, CultureInfo.InvariantCulture);
            var second = match.Groups["s"].Success
                ? int.Parse(match.Groups["s"].Value, CultureInfo.InvariantCulture)
                : 0;

            if (year < 100)
            {
                year += 2000;
            }

            var meridiem = match.Groups["ampm"].Value.Replace(".", string.Empty).ToLowerInvariant();
            if (meridiem == "pm" && hour < 12)
            {
                hour += 12;
            }
            else if (meridiem == "am" && hour == 12)
            {
                hour = 0;
            }

            // O Brasil não adota horário de verão desde 2019: UTC-3 fixo (America/Fortaleza).
            return new DateTimeOffset(year, month, day, hour, minute, second, BrazilOffset).UtcDateTime;
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static string Sanitize(string raw)
    {
        var builder = new StringBuilder(raw.Length);

        foreach (var ch in raw)
        {
            switch (ch)
            {
                case '\ufeff':
                case '\u200e':
                case '\u200f':
                case >= '\u202a' and <= '\u202e':
                    break;
                case '\u202f':
                case '\u00a0':
                    builder.Append(' ');
                    break;
                default:
                    builder.Append(ch);
                    break;
            }
        }

        return builder.ToString().Replace("\r\n", "\n").Replace('\r', '\n');
    }

    private static bool IsNoise(string text)
    {
        var normalized = ContentHashGenerator.RemoveDiacriticsAndLower(text).Trim();

        return normalized.Length == 0
            || NoiseMessages.Contains(normalized)
            || PlaceholderRegex().IsMatch(normalized)
            || AttachmentLineRegex().IsMatch(normalized);
    }

    private sealed class PendingMessage
    {
        public string? Sender { get; init; }

        public DateTime? SentAtUtc { get; init; }

        public StringBuilder Text { get; } = new();
    }

    // Android: "10/12/2026 21:30 - Remetente: mensagem" (também "10/12/26, 9:30 PM - ...")
    [GeneratedRegex(
        @"^(?<d>\d{1,2})/(?<m>\d{1,2})/(?<y>\d{2,4}),?\s+(?<h>\d{1,2}):(?<min>\d{2})(?::(?<s>\d{2}))?(?:\s*(?<ampm>[AaPp]\.?[Mm]\.?))?\s+[-–—]\s+(?<rest>.*)$")]
    private static partial Regex AndroidHeaderRegex();

    // iOS: "[10/12/2026 21:30:15] Remetente: mensagem"
    [GeneratedRegex(
        @"^\[(?<d>\d{1,2})/(?<m>\d{1,2})/(?<y>\d{2,4}),?\s+(?<h>\d{1,2}):(?<min>\d{2})(?::(?<s>\d{2}))?(?:\s*(?<ampm>[AaPp]\.?[Mm]\.?))?\]\s*(?<rest>.*)$")]
    private static partial Regex IosHeaderRegex();

    [GeneratedRegex(@"^\+?\d[\d\s\-().]{7,}$")]
    private static partial Regex PhoneLikeSenderRegex();

    [GeneratedRegex(@"\s*<(?:mensagem editada|this message was edited)>\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex EditedMarkerRegex();

    [GeneratedRegex(@"^<[^<>]{1,60}>$")]
    private static partial Regex PlaceholderRegex();

    [GeneratedRegex(@"^[\w\-. ]+\(arquivo anexado\)$")]
    private static partial Regex AttachmentLineRegex();
}
