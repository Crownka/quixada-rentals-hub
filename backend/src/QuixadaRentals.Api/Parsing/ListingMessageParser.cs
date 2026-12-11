using System.Globalization;
using System.Text.RegularExpressions;

namespace QuixadaRentals.Api.Parsing;

public sealed partial class ListingMessageParser
{
    private const string DefaultQuixadaAreaCode = "88";

    private static readonly (string CanonicalName, string[] Aliases)[] QuixadaNeighborhoods =
    [
        ("Planalto Universitário", ["planalto universitario", "planalto univ"]),
        ("Planalto Renascer", ["planalto renascer", "renascer"]),
        ("Jardim dos Monólitos", ["jardim dos monolitos", "jardim monolitos", "monolitos"]),
        ("Alto da Boa Vista", ["alto da boa vista", "boa vista"]),
        ("Alto São Francisco", ["alto sao francisco", "alto de sao francisco"]),
        ("Cipó dos Anjos", ["cipo dos anjos"]),
        ("Campo Novo", ["campo novo"]),
        ("Campo Velho", ["campo velho"]),
        ("Monte Alegre", ["monte alegre"]),
        ("São João", ["sao joao"]),
        ("Centro", ["centro"]),
        ("Combate", ["combate"]),
        ("Irajá", ["iraja"]),
        ("Baviera", ["baviera"]),
        ("Putiú", ["putiu"]),
        ("Carrascal", ["carrascal"]),
        ("Herval", ["herval"]),
        ("Cohab", ["cohab"]),
        ("Triângulo", ["triangulo"]),
        ("Cedro", ["cedro"]),
        ("Curicaca", ["curicaca"]),
        ("Lagoa", ["lagoa"]),
        ("Varjota", ["varjota"]),
        ("Renascença", ["renascenca"]),
        ("Boto", ["boto"]),
        ("Juá", ["jua"])
    ];

    private static readonly Dictionary<string, short> PortugueseNumberWords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["um"] = 1,
        ["uma"] = 1,
        ["dois"] = 2,
        ["duas"] = 2,
        ["tres"] = 3,
        ["quatro"] = 4,
        ["cinco"] = 5,
        ["seis"] = 6
    };

    public MessageParseResult Parse(string? rawMessage, string? senderPhone = null)
    {
        if (string.IsNullOrWhiteSpace(rawMessage))
        {
            return new MessageParseResult
            {
                IsValid = false,
                Errors = ["A mensagem do anúncio está vazia."]
            };
        }

        var trimmed = rawMessage.Trim();
        var normalized = ContentHashGenerator.RemoveDiacriticsAndLower(trimmed);

        var bodyPhone = ExtractPhone(trimmed);
        var sanitizedForPrice = MaskNonPriceTokens(normalized);
        var price = ExtractMonthlyPrice(sanitizedForPrice);
        var neighborhood = ExtractNeighborhood(normalized);
        var propertyType = ExtractPropertyType(normalized);
        var bedrooms = ExtractBedrooms(normalized);

        // Filtro de intenção: ignora pedidos de imóvel, vendas e conversas casuais.
        // Usa apenas o telefone do corpo da mensagem (não o do remetente), para que
        // toda mensagem de um remetente com telefone conhecido não vire "oferta".
        var intent = ClassifyIntent(normalized, propertyType, price, bodyPhone, out var ignoreReason);
        if (intent != MessageIntent.Offer)
        {
            return new MessageParseResult
            {
                IsValid = false,
                Intent = intent,
                IgnoreReason = ignoreReason
            };
        }

        // Telefone do corpo tem prioridade; o telefone do remetente é apenas fallback.
        var phone = bodyPhone ?? NormalizePhoneNumber(senderPhone);
        var contentHash = ContentHashGenerator.ComputeForText(trimmed);

        // Preço mensal é opcional em ofertas claras ("valor no privado" => A combinar).
        var missingFields = new List<string>();
        if (string.IsNullOrWhiteSpace(phone))
        {
            missingFields.Add("telefone de contato (não consta na mensagem nem foi informado pelo remetente)");
        }

        var listing = new ParsedListingData
        {
            Title = BuildTitle(propertyType, bedrooms, neighborhood),
            Description = trimmed,
            PropertyType = propertyType,
            Neighborhood = neighborhood,
            PriceMonthly = price,
            Bedrooms = bedrooms,
            ContactPhone = phone,
            ContentHash = contentHash,
            RawPayload = trimmed
        };

        if (missingFields.Count > 0)
        {
            var reason = missingFields.Count == 1
                ? $"Campo obrigatório ausente: {missingFields[0]}."
                : $"Campos obrigatórios ausentes: {string.Join(" e ", missingFields)}.";

            return new MessageParseResult
            {
                IsValid = false,
                Listing = listing,
                Errors = [reason]
            };
        }

        return new MessageParseResult
        {
            IsValid = true,
            Listing = listing
        };
    }

    public static IReadOnlyList<string> SplitMessages(string? rawBlock)
    {
        if (string.IsNullOrWhiteSpace(rawBlock))
        {
            return [];
        }

        var normalizedLineEndings = rawBlock.Replace("\r\n", "\n").Trim();

        // Suporta delimitador explicito "---" em linha propria ou separacao por linha em branco dupla.
        string[] chunks = ExplicitSeparatorRegex().IsMatch(normalizedLineEndings)
            ? ExplicitSeparatorRegex().Split(normalizedLineEndings)
            : BlankLineSeparatorRegex().Split(normalizedLineEndings);

        return chunks
            .Select(chunk => chunk.Trim())
            .Where(chunk => !string.IsNullOrWhiteSpace(chunk))
            .ToList();
    }

    public static string? NormalizePhoneNumber(string? rawPhone)
    {
        if (string.IsNullOrWhiteSpace(rawPhone))
        {
            return null;
        }

        var digits = new string(rawPhone.Where(char.IsDigit).ToArray());
        if (digits.Length is 12 or 13 && digits.StartsWith("55", StringComparison.Ordinal))
        {
            digits = digits[2..];
        }

        if (digits.Length is 11 or 12 && digits.StartsWith('0'))
        {
            digits = digits[1..];
        }

        if (digits.Length == 9 && digits.StartsWith('9'))
        {
            return DefaultQuixadaAreaCode + digits;
        }

        if (digits.Length is 10 or 11)
        {
            return digits;
        }

        return null;
    }

    private static string? ExtractPhone(string text)
    {
        var waLinkMatch = WhatsAppLinkRegex().Match(text);
        if (waLinkMatch.Success)
        {
            var normalizedLinkPhone = NormalizePhoneNumber(waLinkMatch.Groups["digits"].Value);
            if (normalizedLinkPhone is not null)
            {
                return normalizedLinkPhone;
            }
        }

        var mobileMatch = MobilePhoneRegex().Match(text);
        if (mobileMatch.Success)
        {
            var normalizedMobile = NormalizePhoneNumber(mobileMatch.Value);
            if (normalizedMobile is not null)
            {
                return normalizedMobile;
            }
        }

        var landlineMatch = LandlineWithDddRegex().Match(text);
        if (landlineMatch.Success)
        {
            return NormalizePhoneNumber(landlineMatch.Value);
        }

        return null;
    }

    private static string MaskNonPriceTokens(string normalizedText)
    {
        var masked = WhatsAppLinkRegex().Replace(normalizedText, " ");
        masked = MobilePhoneRegex().Replace(masked, " ");
        masked = LandlineWithDddRegex().Replace(masked, " ");
        masked = AreaMeasurementRegex().Replace(masked, " ");
        masked = CepRegex().Replace(masked, " ");
        return masked;
    }

    private static decimal? ExtractMonthlyPrice(string sanitizedText)
    {
        var patterns = new[]
        {
            CurrencyPrefixPriceRegex(),
            KeywordPriceRegex(),
            CurrencySuffixPriceRegex()
        };

        foreach (var regex in patterns)
        {
            var match = regex.Match(sanitizedText);
            if (match.Success && TryParseBrazilianDecimal(match.Groups["amount"].Value, out var parsed))
            {
                if (parsed > 0m && parsed < 1_000_000m)
                {
                    return decimal.Round(parsed, 2);
                }
            }
        }

        return null;
    }

    private static bool TryParseBrazilianDecimal(string rawAmount, out decimal value)
    {
        value = 0m;
        if (string.IsNullOrWhiteSpace(rawAmount))
        {
            return false;
        }

        var cleaned = rawAmount.Trim();

        if (cleaned.Contains(','))
        {
            cleaned = cleaned.Replace(".", string.Empty).Replace(',', '.');
        }
        else if (ThousandsDotRegex().IsMatch(cleaned))
        {
            cleaned = cleaned.Replace(".", string.Empty);
        }

        return decimal.TryParse(
            cleaned,
            NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out value);
    }

    private static string? ExtractNeighborhood(string normalizedText)
    {
        foreach (var (canonicalName, aliases) in QuixadaNeighborhoods)
        {
            foreach (var alias in aliases)
            {
                var pattern = $@"(?<![a-z0-9]){Regex.Escape(alias)}(?![a-z0-9])";
                if (Regex.IsMatch(normalizedText, pattern, RegexOptions.CultureInvariant))
                {
                    return canonicalName;
                }
            }
        }

        return null;
    }

    private static string? ExtractPropertyType(string normalizedText)
    {
        if (CommercialTypeRegex().IsMatch(normalizedText))
        {
            return "ponto_comercial";
        }

        if (KitnetTypeRegex().IsMatch(normalizedText))
        {
            return "kitnet";
        }

        if (ApartmentTypeRegex().IsMatch(normalizedText))
        {
            return "apartamento";
        }

        if (RoomRentalTypeRegex().IsMatch(normalizedText))
        {
            return "quarto";
        }

        if (HouseTypeRegex().IsMatch(normalizedText))
        {
            return "casa";
        }

        return null;
    }

    private static short? ExtractBedrooms(string normalizedText)
    {
        var numericMatch = NumericBedroomsRegex().Match(normalizedText);
        if (numericMatch.Success
            && short.TryParse(numericMatch.Groups["count"].Value, CultureInfo.InvariantCulture, out var numericCount)
            && numericCount is > 0 and <= 20)
        {
            return numericCount;
        }

        var wordMatch = WordBedroomsRegex().Match(normalizedText);
        if (wordMatch.Success
            && PortugueseNumberWords.TryGetValue(wordMatch.Groups["word"].Value, out var wordCount))
        {
            return wordCount;
        }

        var suiteMatch = SuiteCountRegex().Match(normalizedText);
        if (suiteMatch.Success)
        {
            var rawCount = suiteMatch.Groups["count"].Value;
            if (short.TryParse(rawCount, CultureInfo.InvariantCulture, out var suiteNumeric)
                && suiteNumeric is > 0 and <= 20)
            {
                return suiteNumeric;
            }

            if (PortugueseNumberWords.TryGetValue(rawCount, out var suiteWord))
            {
                return suiteWord;
            }
        }

        return null;
    }

    private static string BuildTitle(string? propertyType, short? bedrooms, string? neighborhood)
    {
        var typeLabel = propertyType switch
        {
            "casa" => "Casa",
            "apartamento" => "Apartamento",
            "kitnet" => "Kitnet",
            "quarto" => "Quarto",
            "ponto_comercial" => "Ponto comercial",
            _ => "Imóvel para aluguel"
        };

        var parts = new List<string> { typeLabel };

        if (bedrooms.HasValue && propertyType is not "quarto" and not "ponto_comercial")
        {
            parts.Add(bedrooms.Value == 1 ? "com 1 quarto" : $"com {bedrooms.Value} quartos");
        }

        if (!string.IsNullOrWhiteSpace(neighborhood))
        {
            var preposition = neighborhood.Equals("Centro", StringComparison.OrdinalIgnoreCase)
                ? "no"
                : "em";
            parts.Add($"{preposition} {neighborhood}");
        }

        return string.Join(" ", parts);
    }

    private static MessageIntent ClassifyIntent(
        string normalizedText,
        string? propertyType,
        decimal? price,
        string? bodyPhone,
        out string? ignoreReason)
    {
        ignoreReason = null;

        // Verbo explícito de oferta ("alugo", "aluga-se") prevalece sobre qualquer outro sinal.
        if (StrongOfferVerbRegex().IsMatch(normalizedText))
        {
            return MessageIntent.Offer;
        }

        if (SeekingRegex().IsMatch(normalizedText) && !TenantSeekingRegex().IsMatch(normalizedText))
        {
            ignoreReason = "Mensagem de procura de imóvel (não é uma oferta de aluguel).";
            return MessageIntent.Seeking;
        }

        if (SaleRegex().IsMatch(normalizedText))
        {
            ignoreReason = "Anúncio de venda, não de aluguel.";
            return MessageIntent.Unknown;
        }

        // Sem verbo explícito: exige tipo de imóvel + algum sinal de anúncio
        // (expressão típica de oferta, preço ou telefone escrito no corpo).
        if (propertyType is not null
            && (WeakOfferRegex().IsMatch(normalizedText) || price.HasValue || bodyPhone is not null))
        {
            return MessageIntent.Offer;
        }

        ignoreReason = "Mensagem sem indícios de oferta de aluguel (conversa casual ou assunto diverso).";
        return MessageIntent.Unknown;
    }

    [GeneratedRegex(@"\b(?:alugo|aluga-se|aluga se|alugam-se|alugamos|alugase)\b", RegexOptions.CultureInvariant)]
    private static partial Regex StrongOfferVerbRegex();

    [GeneratedRegex(
        @"\b(?:procuro|procurando|procuramos|busco|buscando|buscamos|preciso|precisando|precisamos|necessito)\b"
        + @"|\bquer(?:o|emos)\s+(?:alugar|uma?|morar|casa|kitnet|apartamento|apto|quarto|vaga)\b"
        + @"|\bgostaria\s+de\s+(?:alugar|encontrar|achar|saber)\b"
        + @"|\balguem\s+(?:sabe|tem|conhece|indica|aluga|possui|dispoe)\b"
        + @"|\bquem\s+(?:tem|sabe|aluga|conhece|indica|possui)\b"
        + @"|\btem\s+(?:alguem|alguma?|algum)\b"
        + @"|\bsabem?\s+de\s+(?:alguma?|algum|alguem)\b"
        + @"|\bestou\s+(?:a\s+procura|em\s+busca|atras|querendo|interessad[oa])\b"
        + @"|\bem\s+busca\s+de\b"
        + @"|\bindicacao\s+de\b|\bindiquem\b|\bme\s+indica(?:m)?\b",
        RegexOptions.CultureInvariant)]
    private static partial Regex SeekingRegex();

    [GeneratedRegex(@"\b(?:inquilinos?|locatarios?|moradores?|moradoras?)\b", RegexOptions.CultureInvariant)]
    private static partial Regex TenantSeekingRegex();

    [GeneratedRegex(@"\b(?:vendo|vende-se|vende se|a\s+venda|a\s+vender|vendemos)\b", RegexOptions.CultureInvariant)]
    private static partial Regex SaleRegex();

    [GeneratedRegex(
        @"\b(?:para\s+alugar|pra\s+alugar|disponivel|disponiveis|interessados?|tratar|chamar\s+no|aluguel|locacao|vaga\s+em\s+republica|vago)\b",
        RegexOptions.CultureInvariant)]
    private static partial Regex WeakOfferRegex();

    [GeneratedRegex(@"(?m)^\s*---+\s*$")]
    private static partial Regex ExplicitSeparatorRegex();

    [GeneratedRegex(@"\n\s*\n+")]
    private static partial Regex BlankLineSeparatorRegex();

    [GeneratedRegex(@"(?:wa\.me/|api\.whatsapp\.com/send\?phone=)(?<digits>\+?\d{10,13})", RegexOptions.IgnoreCase)]
    private static partial Regex WhatsAppLinkRegex();

    [GeneratedRegex(@"(?<!\d)(?:\+?55[\s.-]?)?(?:\(?0?[1-9]\d\)?[\s.-]?)?9[\s.-]?\d{4}[\s.-]?\d{4}(?!\d)")]
    private static partial Regex MobilePhoneRegex();

    [GeneratedRegex(@"(?<!\d)(?:\+?55[\s.-]?)?\(?0?[1-9]\d\)?[\s.-]?[2-5]\d{3}[\s.-]?\d{4}(?!\d)")]
    private static partial Regex LandlineWithDddRegex();

    [GeneratedRegex(@"\b\d+(?:[.,]\d+)?\s*(?:m2|m²|metros?\s*quadrados?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex AreaMeasurementRegex();

    [GeneratedRegex(@"\b\d{5}-\d{3}\b")]
    private static partial Regex CepRegex();

    [GeneratedRegex(@"r\$\s*(?<amount>\d{1,3}(?:\.\d{3})*(?:,\d{1,2})?|\d+(?:[.,]\d{1,2})?)", RegexOptions.IgnoreCase)]
    private static partial Regex CurrencyPrefixPriceRegex();

    [GeneratedRegex(@"(?:(?:aluguel|valor|preco|mensalidade|mensal)\s*(?:de|:)?\s*(?:r\$\s*)?|(?:por|apenas)\s+(?:r\$\s*)?)(?<amount>\d{1,3}(?:\.\d{3})*(?:,\d{1,2})?|\d+(?:[.,]\d{1,2})?)(?!\s*(?:meses|dias|anos|semanas|quartos?|qts?|qtos?|dormitorios?|suites?|banheiros?|vagas?|pessoas?|m2|m²))\b", RegexOptions.IgnoreCase)]
    private static partial Regex KeywordPriceRegex();

    [GeneratedRegex(@"\b(?<amount>\d{1,3}(?:\.\d{3})*(?:,\d{1,2})?|\d+(?:[.,]\d{1,2})?)\s*(?:reais|/mes|/\s*mes|por\s+mes|p/\s*mes)\b", RegexOptions.IgnoreCase)]
    private static partial Regex CurrencySuffixPriceRegex();

    [GeneratedRegex(@"^\d{1,3}(?:\.\d{3})+$")]
    private static partial Regex ThousandsDotRegex();

    [GeneratedRegex(@"\b(?:ponto\s+comercial|sala\s+comercial|galpao|loja\s+comercial)\b")]
    private static partial Regex CommercialTypeRegex();

    [GeneratedRegex(@"\b(?:kitnet|kitinete|quitinete|kit\s*net|kit)\b")]
    private static partial Regex KitnetTypeRegex();

    [GeneratedRegex(@"\b(?:apartamento|apto\.?|ape|flat)\b")]
    private static partial Regex ApartmentTypeRegex();

    [GeneratedRegex(@"\b(?:vaga\s+em\s+republica|republica|alugo\s+quarto|aluga-se\s+quarto|quarto\s+(?:para\s+alugar|mobiliado|individual|disponivel))\b")]
    private static partial Regex RoomRentalTypeRegex();

    [GeneratedRegex(@"\b(?:casa|sobrado|residencia)\b")]
    private static partial Regex HouseTypeRegex();

    [GeneratedRegex(@"\b(?<count>\d{1,2})\s*(?:quartos?|qts?\.?|qtos?\.?|dormitorios?|dorms?\.?)\b")]
    private static partial Regex NumericBedroomsRegex();

    [GeneratedRegex(@"\b(?<word>um|uma|dois|duas|tres|quatro|cinco|seis)\s+(?:quartos?|dormitorios?)\b")]
    private static partial Regex WordBedroomsRegex();

    [GeneratedRegex(@"\b(?<count>\d{1,2}|um|uma|dois|duas|tres)\s+suites?\b")]
    private static partial Regex SuiteCountRegex();
}
