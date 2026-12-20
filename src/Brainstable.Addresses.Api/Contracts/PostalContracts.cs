namespace Brainstable.Addresses.Contracts;

/// <summary>Объект почтовой связи из эталонного справочника Почты России.</summary>
public sealed record PostalOffice
{
    public required string Index { get; init; }

    public string? OpsName { get; init; }

    public string? OpsType { get; init; }

    public string? OpsSubm { get; init; }

    public string? Region { get; init; }

    public string? Autonom { get; init; }

    public string? Area { get; init; }

    public string? City { get; init; }

    public string? City1 { get; init; }

    public string? ActDate { get; init; }

    public string? IndexOld { get; init; }
}

/// <summary>Результат поиска объектов почтовой связи по индексу.</summary>
public sealed record PostalCodeLookupResponse
{
    public required string Index { get; init; }

    public required IReadOnlyList<PostalOffice> Offices { get; init; }

    public DateTimeOffset? ReferenceUpdatedAt { get; init; }
}

/// <summary>Состояние локальной копии справочника Почты России.</summary>
public sealed record PostalReferenceStatusResponse
{
    public required bool Enabled { get; init; }

    public required int RecordCount { get; init; }

    public DateTimeOffset? LastRefreshAt { get; init; }

    public bool? LastRefreshSucceeded { get; init; }

    public string? LastRefreshError { get; init; }

    public string? SourceUrl { get; init; }

    public required int RefreshIntervalMinutes { get; init; }
}
