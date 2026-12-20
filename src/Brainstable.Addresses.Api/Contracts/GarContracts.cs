using System.ComponentModel.DataAnnotations;

namespace Brainstable.Addresses.Contracts;

/// <summary>Запрос на сопоставление адреса с объектом ГАР/ФИАС.</summary>
public sealed record GarMatchRequest
{
    /// <summary>Адрес в свободной форме.</summary>
    [Required(ErrorMessage = "Укажите адрес.")]
    [StringLength(
        AddressLimits.MaxLength,
        MinimumLength = 1,
        ErrorMessage = "Адрес должен содержать от 1 до 500 символов.")]
    public string? Address { get; init; }

    /// <summary>Включать в выдачу неактуальные (архивные) объекты ГАР.</summary>
    public bool IncludeInactive { get; init; }
}

/// <summary>Итог сопоставления адреса с ГАР.</summary>
public enum GarMatchStatus
{
    Exact,
    Partial,
    Ambiguous,
    NotFound,
}

/// <summary>Уровень объекта ГАР, используемый в ответах API.</summary>
public enum GarObjectLevel
{
    Unknown,
    Region,
    Locality,
    Street,
    LandPlot,
    House,
    Premises,
    Room,
    Other,
}

/// <summary>Федеральный округ объекта ГАР.</summary>
public sealed record GarFederalDistrict
{
    public int? Id { get; init; }

    public string? FullName { get; init; }

    public string? ShortName { get; init; }

    public long? CenterId { get; init; }
}

/// <summary>Ссылка на другой объект ГАР (например, преемника адреса).</summary>
public sealed record GarObjectRef
{
    public required long ObjectId { get; init; }

    public required Guid ObjectGuid { get; init; }
}

/// <summary>Историческое название элемента адресной иерархии.</summary>
public sealed record GarHistoricalName
{
    public string? Name { get; init; }

    public string? ShortType { get; init; }
}

/// <summary>Дополнительные реквизиты адресного объекта из address_details.</summary>
public sealed record GarAddressDetails
{
    public string? PostalCode { get; init; }

    public string? IfnsUl { get; init; }

    public string? IfnsFl { get; init; }

    public string? IfnsTul { get; init; }

    public string? IfnsTfl { get; init; }

    public string? Okato { get; init; }

    public string? Oktmo { get; init; }

    public string? KladrCode { get; init; }

    public string? CadastralNumber { get; init; }

    public string? ApartBuilding { get; init; }

    public string? RemoveCadastr { get; init; }

    public string? OktmoBudget { get; init; }

    public string? IsAdmCapital { get; init; }

    public string? IsMunCapital { get; init; }
}

/// <summary>Элемент иерархии адресного объекта ГАР.</summary>
public sealed record GarHierarchyItem
{
    public required long ObjectId { get; init; }

    public required Guid ObjectGuid { get; init; }

    public required int ObjectLevelId { get; init; }

    public required GarObjectLevel Level { get; init; }

    public string? FullName { get; init; }

    public string? FullNameShort { get; init; }

    public string? ObjectType { get; init; }

    public string? Name { get; init; }

    public string? TypeName { get; init; }

    public string? TypeShortName { get; init; }

    public string? Number { get; init; }

    public string? KladrCode { get; init; }

    public int? HierarchyPlace { get; init; }

    public IReadOnlyList<GarHistoricalName> HistNames { get; init; } = [];
}

/// <summary>Адресный объект ГАР с идентификаторами и реквизитами.</summary>
public sealed record GarAddressObject
{
    public required long ObjectId { get; init; }

    public required Guid ObjectGuid { get; init; }

    public required int ObjectLevelId { get; init; }

    public required GarObjectLevel Level { get; init; }

    public required bool IsActive { get; init; }

    public int? RegionCode { get; init; }

    public string? FullName { get; init; }

    public string? Path { get; init; }

    public string? PostalCode { get; init; }

    public string? Okato { get; init; }

    public string? Oktmo { get; init; }

    public string? KladrCode { get; init; }

    public string? CadastralNumber { get; init; }

    public int? AddressType { get; init; }

    public int? OperationTypeId { get; init; }

    public int? HierarchyPlace { get; init; }

    public GarFederalDistrict? FederalDistrict { get; init; }

    public GarObjectRef? SuccessorRef { get; init; }

    public GarAddressDetails? AddressDetails { get; init; }

    public IReadOnlyList<GarHierarchyItem> Hierarchy { get; init; } = [];
}

/// <summary>Кандидат ГАР и эвристическая уверенность сопоставления.</summary>
public sealed record GarMatchCandidate
{
    public required GarAddressObject Object { get; init; }

    public required double Confidence { get; init; }
}

/// <summary>Результат поиска адреса в ГАР.</summary>
public sealed record GarMatchResult
{
    public required GarMatchStatus Status { get; init; }

    public required GarObjectLevel Level { get; init; }

    /// <summary>Эвристическая уверенность от 0 до 1; не является статистической вероятностью.</summary>
    public double? Confidence { get; init; }

    /// <summary>Однозначно выбранный объект для статусов exact/partial.</summary>
    public GarAddressObject? Object { get; init; }

    public IReadOnlyList<GarMatchCandidate> Candidates { get; init; } = [];
}

/// <summary>Результат нормализации и сопоставления адреса с ГАР/ФИАС.</summary>
public sealed record GarMatchResponse
{
    public required string OriginalAddress { get; init; }

    public required string NormalizedAddress { get; init; }

    public required AddressComponents Components { get; init; }

    public required IReadOnlyList<AddressWarning> Warnings { get; init; }

    public required GarMatchResult Gar { get; init; }
}

/// <summary>Подсказка ФИАС по части адреса.</summary>
public sealed record GarHint
{
    public required long ObjectId { get; init; }

    public string? Path { get; init; }

    public string? FullName { get; init; }
}

/// <summary>Список подсказок ФИАС.</summary>
public sealed record GarHintsResponse
{
    public required string Query { get; init; }

    public IReadOnlyList<GarHint> Hints { get; init; } = [];
}

/// <summary>Фильтр списка объектов ГАР (дочерние элементы и поиск по названию).</summary>
public sealed record GarItemsRequest
{
    /// <summary>Путь родительского объекта ФИАС, например 1405113.1410674.</summary>
    [StringLength(500, ErrorMessage = "Путь должен содержать не более 500 символов.")]
    public string? Path { get; init; }

    /// <summary>Часть названия адресного объекта.</summary>
    [StringLength(200, ErrorMessage = "Часть названия должна содержать не более 200 символов.")]
    public string? NamePart { get; init; }

    /// <summary>Уровень объекта ФИАС (AddressLevel).</summary>
    [Range(0, 20, ErrorMessage = "Уровень должен быть от 0 до 20.")]
    public int? AddressLevel { get; init; }

    public bool IncludeDescendants { get; init; }

    public bool IncludeHist { get; init; }

    [Range(1, 100, ErrorMessage = "Количество объектов должно быть от 1 до 100.")]
    public int Limit { get; init; } = 25;
}

/// <summary>Ограниченный список объектов ГАР.</summary>
public sealed record GarItemsResponse
{
    public IReadOnlyList<GarAddressObject> Items { get; init; } = [];

    public bool HasMore { get; init; }
}

/// <summary>Результат поиска объектов ГАР по кадастровому номеру.</summary>
public sealed record GarCadastralLookupResponse
{
    public IReadOnlyList<GarAddressObject> Items { get; init; } = [];
}

/// <summary>Результат проверки вложенности одного объекта ФИАС в иерархию другого.</summary>
public sealed record GarDescendantCheckResponse
{
    public required long AncestorId { get; init; }

    public required long DescendantId { get; init; }

    public required bool IsDescendant { get; init; }
}

/// <summary>Результат проверки наличия дочерних объектов ФИАС.</summary>
public sealed record GarHasDescendantsResponse
{
    public required long ParentId { get; init; }

    public required int UpToLevel { get; init; }

    public required bool HasDescendants { get; init; }
}
