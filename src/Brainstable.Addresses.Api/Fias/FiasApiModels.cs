using System.Text.Json.Serialization;

namespace Brainstable.Addresses.Fias;

internal sealed class FiasAddressesResult
{
    [JsonPropertyName("addresses")]
    public List<FiasAddressItem>? Addresses { get; set; }
}

internal sealed class FiasAddressItem
{
    [JsonPropertyName("object_id")]
    public long ObjectId { get; set; }

    [JsonPropertyName("object_guid")]
    public Guid? ObjectGuid { get; set; }

    [JsonPropertyName("object_level_id")]
    public int ObjectLevelId { get; set; }

    [JsonPropertyName("region_code")]
    public int? RegionCode { get; set; }

    [JsonPropertyName("is_active")]
    public bool IsActive { get; set; }

    [JsonPropertyName("full_name")]
    public string? FullName { get; set; }

    [JsonPropertyName("path")]
    public string? Path { get; set; }

    [JsonPropertyName("address_details")]
    public FiasAddressDetails? AddressDetails { get; set; }

    [JsonPropertyName("hierarchy")]
    public List<FiasHierarchyItem>? Hierarchy { get; set; }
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
}
