namespace Brainstable.Addresses.Routing;

/// <summary>Параметры провайдера маршрутизации OSRM.</summary>
public sealed class RoutingOptions
{
    public const string SectionName = "Routing";

    /// <summary>
    /// Базовый URL OSRM. Сейчас это демо-сервер; для собственного экземпляра
    /// достаточно указать его адрес, например https://osrm.example.ru/.
    /// </summary>
    public string BaseUrl { get; set; } = "https://router.project-osrm.org/";

    /// <summary>Профиль OSRM: driving, foot или bike — зависит от сборки сервера.</summary>
    public string Profile { get; set; } = "driving";

    public int TimeoutSeconds { get; set; } = 15;
}
