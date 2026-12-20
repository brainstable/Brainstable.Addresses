namespace Brainstable.Addresses.Contracts;

/// <summary>Тип изменения объекта в локальном журнале ГАР.</summary>
public enum GarIndexChangeType
{
    Discovered,
    Updated,
    Archived,
    Reactivated,
}

/// <summary>Запись журнала изменений локального индекса ГАР.</summary>
public sealed record GarIndexChange
{
    public required long Id { get; init; }

    public required Guid ObjectGuid { get; init; }

    public required long ObjectId { get; init; }

    public string? FullName { get; init; }

    public required DateTimeOffset ChangedAt { get; init; }

    public required GarIndexChangeType ChangeType { get; init; }

    public IReadOnlyList<string> ChangedFields { get; init; } = [];

    public required bool IsActive { get; init; }

    public required string Source { get; init; }
}

/// <summary>Последние изменения локального индекса ГАР.</summary>
public sealed record GarIndexChangesResponse
{
    public IReadOnlyList<GarIndexChange> Items { get; init; } = [];
}

/// <summary>Состояние локального индекса ГАР.</summary>
public sealed record GarIndexStatusResponse
{
    public required bool Enabled { get; init; }

    public required int IndexedObjects { get; init; }

    public required int ChangeCount { get; init; }

    public DateTimeOffset? LastRefreshAt { get; init; }

    public bool? LastRefreshSucceeded { get; init; }

    public string? LastRefreshError { get; init; }

    public required int RefreshIntervalMinutes { get; init; }
}

/// <summary>Итог обновления локального индекса ГАР по официальному API.</summary>
public sealed record GarIndexRefreshResponse
{
    public required DateTimeOffset RefreshedAt { get; init; }

    public required int Checked { get; init; }

    public required int Updated { get; init; }

    public required int Archived { get; init; }

    public required int Reactivated { get; init; }

    public required int Unchanged { get; init; }

    public required int Failed { get; init; }

    public string? Error { get; init; }
}
