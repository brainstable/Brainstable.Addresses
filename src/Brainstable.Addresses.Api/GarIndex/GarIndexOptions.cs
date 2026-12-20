namespace Brainstable.Addresses.GarIndex;

/// <summary>Параметры локального индекса ГАР.</summary>
internal sealed class GarIndexOptions
{
    public const string SectionName = "GarIndex";

    public bool Enabled { get; set; } = true;

    /// <summary>Путь к SQLite; относительный путь считается от ContentRoot API.</summary>
    public string DatabasePath { get; set; } = "data/gar-index.db";

    /// <summary>Интервал фонового обновления в минутах; 0 отключает фон.</summary>
    public int RefreshIntervalMinutes { get; set; } = 360;

    public int MaxObjectsPerRefresh { get; set; } = 50;
}
