namespace QuixadaRentals.Api.Services;

/// <summary>
/// Opções de comportamento do pipeline de ingestão de mensagens de WhatsApp.
/// </summary>
public sealed class MessageIngestionOptions
{
    /// <summary>
    /// Quando false e nenhuma mensagem do lote for uma oferta, nada é gravado no banco
    /// (usado pelo webhook para não criar lote/log a cada conversa casual do grupo).
    /// </summary>
    public bool PersistWhenAllIgnored { get; init; } = true;

    /// <summary>Mensagens mais antigas que este limite (em dias) são ignoradas. Nulo = sem limite.</summary>
    public int? MaxMessageAgeDays { get; init; }

    public string DefaultSourceName { get; init; } = "whatsapp-text";
}

/// <summary>
/// Configuração da seção "Ingestion" do appsettings.
/// </summary>
public sealed class IngestionSettings
{
    public const string SectionName = "Ingestion";

    /// <summary>Idade máxima (dias) das mensagens aceitas na importação de .txt. Zero ou negativo desativa.</summary>
    public int MaxMessageAgeDays { get; set; } = 30;
}

/// <summary>
/// Contadores de mensagens ignoradas, registradas apenas em um resumo único ao final do lote.
/// </summary>
public sealed class IgnoredCounts
{
    public int Seeking { get; set; }

    public int Unknown { get; set; }

    public int TooOld { get; set; }

    public int? MaxAgeDays { get; init; }

    public int Total => Seeking + Unknown + TooOld;
}
