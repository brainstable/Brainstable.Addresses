namespace Brainstable.Addresses.Fias;

/// <summary>Параметры официального публичного API ФИАС (SPAS v2.0).</summary>
internal sealed class FiasOptions
{
    public const string SectionName = "Fias";

    public string BaseUrl { get; set; } = "https://fias-public-service.nalog.ru/api/spas/v2.0/";

    public string AuthUrl { get; set; } = "https://fias.nalog.ru/Home/GetSpasSettings";

    public string TokenScopeUrl { get; set; } = "https://fias.nalog.ru/";

    /// <summary>1 — административное деление, 2 — муниципальное.</summary>
    public int AddressType { get; set; } = 1;

    public int TimeoutSeconds { get; set; } = 15;

    public int TokenLifetimeMinutes { get; set; } = 50;

    /// <summary>Время жизни кэша результатов сопоставления; 0 отключает кэш.</summary>
    public int MatchCacheMinutes { get; set; } = 720;

    public int MaxCandidates { get; set; } = 5;
}

internal static class FiasHttpClients
{
    public const string Api = "FiasApi";
    public const string Auth = "FiasAuth";
}
