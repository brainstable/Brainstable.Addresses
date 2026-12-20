using System.Text.Json.Serialization;

namespace Brainstable.Addresses.Fias;

internal sealed class FiasAddressesResult
{
    [JsonPropertyName("addresses")]
    public List<FiasAddressItem>? Addresses { get; set; }
}

internal sealed class FiasHintsResult
{
    [JsonPropertyName("hints")]
    public List<FiasHintItem>? Hints { get; set; }
}

internal sealed class FiasHintItem
{
    [JsonPropertyName("object_id")]
    public long ObjectId { get; set; }

    [JsonPropertyName("path")]
    public string? Path { get; set; }

    [JsonPropertyName("full_name")]
    public string? FullName { get; set; }

    [JsonPropertyName("full_name_html")]
    public string? FullNameHtml { get; set; }
}

internal sealed class FiasCheckResult
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("check")]
    public bool Check { get; set; }
}

internal sealed class FiasAddressFilter
{
    [JsonPropertyName("path")]
    public string? Path { get; set; }

    [JsonPropertyName("address_level")]
    public int? AddressLevel { get; set; }

    [JsonPropertyName("name_part")]
    public string? NamePart { get; set; }

    [JsonPropertyName("address_type")]
    public int AddressType { get; set; }

    [JsonPropertyName("include_descendants")]
    public bool? IncludeDescendants { get; set; }

    [JsonPropertyName("include_hist")]
    public bool? IncludeHist { get; set; }
}

internal sealed class FiasAddressItem
{
    [JsonPropertyName("object_id")]
    public long ObjectId { get; set; }

    [JsonPropertyName("object_guid")]
    public Guid? ObjectGuid { get; set; }

    [JsonPropertyName("object_level_id")]
    public int ObjectLevelId { get; set; }

    [JsonPropertyName("operation_type_id")]
    public int? OperationTypeId { get; set; }

    [JsonPropertyName("address_type")]
    public int? AddressType { get; set; }

    [JsonPropertyName("region_code")]
    public int? RegionCode { get; set; }

    [JsonPropertyName("is_active")]
    public bool IsActive { get; set; }

    [JsonPropertyName("full_name")]
    public string? FullName { get; set; }

    [JsonPropertyName("hierarchy_place")]
    public int? HierarchyPlace { get; set; }

    [JsonPropertyName("path")]
    public string? Path { get; set; }

    [JsonPropertyName("address_details")]
    public FiasAddressDetails? AddressDetails { get; set; }

    [JsonPropertyName("hierarchy")]
    public List<FiasHierarchyItem>? Hierarchy { get; set; }

    [JsonPropertyName("successor_ref")]
    public FiasObjectRef? SuccessorRef { get; set; }

    [JsonPropertyName("federal_district")]
    public FiasFederalDistrict? FederalDistrict { get; set; }
}

internal sealed class FiasAddressDetails
{
    [JsonPropertyName("postal_code")]
    public string? PostalCode { get; set; }

    [JsonPropertyName("okato")]
    public string? Okato { get; set; }

    [JsonPropertyName("oktmo")]
    public string? Oktmo { get; set; }

    [JsonPropertyName("kladr_code")]
    public string? KladrCode { get; set; }

    [JsonPropertyName("cadastral_number")]
    public string? CadastralNumber { get; set; }

    [JsonPropertyName("ifns_ul")]
    public string? IfnsUl { get; set; }

    [JsonPropertyName("ifns_fl")]
    public string? IfnsFl { get; set; }

    [JsonPropertyName("ifns_tul")]
    public string? IfnsTul { get; set; }

    [JsonPropertyName("ifns_tfl")]
    public string? IfnsTfl { get; set; }

    [JsonPropertyName("apart_building")]
    public string? ApartBuilding { get; set; }

    [JsonPropertyName("remove_cadastr")]
    public string? RemoveCadastr { get; set; }

    [JsonPropertyName("oktmo_budget")]
    public string? OktmoBudget { get; set; }

    [JsonPropertyName("is_adm_capital")]
    public string? IsAdmCapital { get; set; }

    [JsonPropertyName("is_mun_capital")]
    public string? IsMunCapital { get; set; }
}

internal sealed class FiasHierarchyItem
{
    [JsonPropertyName("object_id")]
    public long ObjectId { get; set; }

    [JsonPropertyName("object_guid")]
    public Guid? ObjectGuid { get; set; }

    [JsonPropertyName("object_level_id")]
    public int ObjectLevelId { get; set; }

    [JsonPropertyName("full_name")]
    public string? FullName { get; set; }

    [JsonPropertyName("full_name_short")]
    public string? FullNameShort { get; set; }

    [JsonPropertyName("object_type")]
    public string? ObjectType { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("type_name")]
    public string? TypeName { get; set; }

    [JsonPropertyName("type_short_name")]
    public string? TypeShortName { get; set; }

    [JsonPropertyName("number")]
    public string? Number { get; set; }

    [JsonPropertyName("kladr_code")]
    public string? KladrCode { get; set; }

    [JsonPropertyName("hierarchy_place")]
    public int? HierarchyPlace { get; set; }

    [JsonPropertyName("hist_names")]
    public List<FiasHistoricalName>? HistNames { get; set; }
}

internal sealed class FiasHistoricalName
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("short_type")]
    public string? ShortType { get; set; }
}

internal sealed class FiasObjectRef
{
    [JsonPropertyName("object_id")]
    public long ObjectId { get; set; }

    [JsonPropertyName("object_guid")]
    public Guid? ObjectGuid { get; set; }
}

internal sealed class FiasFederalDistrict
{
    [JsonPropertyName("id")]
    public int? Id { get; set; }

    [JsonPropertyName("full_name")]
    public string? FullName { get; set; }

    [JsonPropertyName("short_name")]
    public string? ShortName { get; set; }

    [JsonPropertyName("center_id")]
    public long? CenterId { get; set; }
}
