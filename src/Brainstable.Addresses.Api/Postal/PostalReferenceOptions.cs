namespace Brainstable.Addresses.Postal;

/// <summary>Параметры локальной копии эталонного справочника Почты России.</summary>
internal sealed class PostalReferenceOptions
{
    public const string SectionName = "PostalReference";

    public bool Enabled { get; set; } = true;

    public string DatabasePath { get; set; } = "data/postal-reference.db";

    /// <summary>Страница, на которой опубликована ссылка на актуальный Pindx.zip.</summary>
    public string SourcePageUrl { get; set; } = "https://info.pochta.ru/support/database/ops";

    /// <summary>Готовая ссылка на архив. Если пусто, ссылка ищется на SourcePageUrl.</summary>
    public string? ZipUrl { get; set; }

    public int RefreshIntervalMinutes { get; set; } = 1440;

    public bool RefreshOnStartup { get; set; } = true;

    public int TimeoutSeconds { get; set; } = 60;

    public long MaxDownloadBytes { get; set; } = 64_000_000;
}
