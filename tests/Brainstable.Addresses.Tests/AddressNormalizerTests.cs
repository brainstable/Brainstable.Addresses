using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Errors;
using Brainstable.Addresses.Normalization;

namespace Brainstable.Addresses.Tests;

public sealed class AddressNormalizerTests
{
    private readonly AddressNormalizer _normalizer = new();

    [Theory]
    [InlineData("г Москва, ул Тверская, д 7, кв 12", "Россия, г. Москва, ул. Тверская, д. 7, кв. 12")]
    [InlineData("г.Москва,ул.Тверская,д.7", "Россия, г. Москва, ул. Тверская, д. 7")]
    [InlineData(
        "московская обл., г. Химки, ул. Победы, д. 1, к. 2, офис 3",
        "Россия, Московская обл., г. Химки, ул. Победы, д. 1, корп. 2, оф. 3")]
    [InlineData("Москва, Тверская, 7", "Россия, г. Москва, ул. Тверская, д. 7")]
    [InlineData("Тверская улица, 7", "Россия, ул. Тверская, д. 7")]
    [InlineData(
        "Татарстан респ., г. Казань, улица Баумана, 5",
        "Россия, Республика Татарстан, г. Казань, ул. Баумана, д. 5")]
    [InlineData(
        "Ханты-Мансийский автономный округ — Югра, г. Сургут, ул. Ленина, д. 1",
        "Россия, Ханты-Мансийский автономный округ - Югра, г. Сургут, ул. Ленина, д. 1")]
    [InlineData(
        "191186, Россия, г. Санкт-Петербург, Невский проспект, 28",
        "191186, Россия, г. Санкт-Петербург, пр-кт Невский, д. 28")]
    [InlineData(
        "г. Москва, ул. Тверская, д. 7a, стр. 1, этаж 3",
        "Россия, г. Москва, ул. Тверская, д. 7А, стр. 1, этаж 3")]
    [InlineData(
        "г. Москва, ул. Тверская, д. 7, корп. 1, стр. 2",
        "Россия, г. Москва, ул. Тверская, д. 7, корп. 1, стр. 2")]
    [InlineData("Г МОСКВА, УЛ ТВЕРСКАЯ, Д 7", "Россия, г. Москва, ул. Тверская, д. 7")]
    [InlineData(
        "г. ростов-на-дону, ул. большая садовая, д. 1",
        "Россия, г. Ростов-на-Дону, ул. Большая Садовая, д. 1")]
    [InlineData("Казань, улица Баумана, 5", "Россия, г. Казань, ул. Баумана, д. 5")]
    [InlineData("Химки, Победы, 1", "Россия, г. Химки, ул. Победы, д. 1")]
    [InlineData("г Москва ул Тверская д 7 кв 12", "Россия, г. Москва, ул. Тверская, д. 7, кв. 12")]
    [InlineData("Тверская улица 7", "Россия, ул. Тверская, д. 7")]
    [InlineData("г. Москва, ул. 8 марта, д. 7", "Россия, г. Москва, ул. 8 Марта, д. 7")]
    [InlineData("г. Москва, ул. 1905 года, д. 1", "Россия, г. Москва, ул. 1905 года, д. 1")]
    [InlineData(
        "Московская обл., д. Ивановка, ул. Центральная, д. 1",
        "Россия, Московская обл., д. Ивановка, ул. Центральная, д. 1")]
    [InlineData("Московская область", "Россия, Московская обл.")]
    [InlineData("Москва", "Россия, г. Москва")]
    [InlineData(
        "Краснодарский край, г. Сочи, ул. Навагинская, д. 9",
        "Россия, Краснодарский край, г. Сочи, ул. Навагинская, д. 9")]
    [InlineData(
        "Московская обл., Одинцовский район, г. Одинцово, ул. Маршала Жукова, д. 5",
        "Россия, Московская обл., Одинцовский р-н, г. Одинцово, ул. Маршала Жукова, д. 5")]
    [InlineData(
        "Республика Саха (Якутия), г. Якутск, ул. Ленина, д. 1",
        "Россия, Республика Саха (Якутия), г. Якутск, ул. Ленина, д. 1")]
    [InlineData(
        "г. Москва, ул. Тверская, д. 7/9, кв. 12",
        "Россия, г. Москва, ул. Тверская, д. 7/9, кв. 12")]
    [InlineData(
        "г. Москва, ул. Тверская, д. 7 а",
        "Россия, г. Москва, ул. Тверская, д. 7А")]
    [InlineData(
        "г. Москва, ул. Тверская, д. 7, подъезд 2, кв. 5",
        "Россия, г. Москва, ул. Тверская, д. 7, кв. 5, подъезд 2")]
    [InlineData(
        "460051, Г.ОРЕНБУРГ, ПР.ГАГАРИНА, Д.27/1",
        "460051, Россия, г. Оренбург, пр-кт Гагарина, д. 27/1")]
    [InlineData(
        "460051, г. Оренбург, ПР. ГАГАРИНА, д. 27/1",
        "460051, Россия, г. Оренбург, пр-кт Гагарина, д. 27/1")]
    [InlineData(
        "460051, г. Оренбург, просп. Гагарина, д. 27/1",
        "460051, Россия, г. Оренбург, пр-кт Гагарина, д. 27/1")]
    [InlineData(
        "460051, г. Оренбург, Гагарина пр., д. 27/1",
        "460051, Россия, г. Оренбург, пр-кт Гагарина, д. 27/1")]
    public void Normalize_returns_expected_canonical_address(string input, string expected)
    {
        var result = _normalizer.Normalize(input);

        Assert.Equal(expected, result.NormalizedAddress);
    }

    [Fact]
    public void Normalize_recognizes_pr_as_prospekt_without_street_type_assumption()
    {
        var result = _normalizer.Normalize("460051, Г.ОРЕНБУРГ, ПР.ГАГАРИНА, Д.27/1");

        Assert.Equal("пр-кт Гагарина", result.Components.Street);
        Assert.Equal("460051", result.Components.PostalCode);
        Assert.Equal("г. Оренбург", result.Components.Locality);
        Assert.Equal("д. 27/1", result.Components.House);
        Assert.DoesNotContain(
            result.Warnings,
            warning => warning.Code == "STREET_TYPE_ASSUMED");
    }

    [Fact]
    public void Normalize_fills_all_components_and_trims_original_address()
    {
        const string input = "  г Москва, ул Тверская, д 7, кв 12  ";

        var result = _normalizer.Normalize(input);

        Assert.Equal(input.Trim(), result.OriginalAddress);
        Assert.Equal("Россия, г. Москва, ул. Тверская, д. 7, кв. 12", result.NormalizedAddress);
        Assert.Equal("г. Москва", result.Components.Locality);
        Assert.Equal("ул. Тверская", result.Components.Street);
        Assert.Equal("д. 7", result.Components.House);
        Assert.Equal("кв. 12", result.Components.Apartment);
        Assert.Equal("Россия", result.Components.Country);
        Assert.Null(result.Components.PostalCode);
        Assert.Null(result.Components.Region);
        Assert.Null(result.Components.District);
        Assert.Null(result.Components.Building);
        Assert.Empty(result.Components.Unclassified);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Normalize_adds_warnings_for_assumed_street_and_house_types()
    {
        var result = _normalizer.Normalize("Москва, Тверская, 7");

        Assert.Equal("г. Москва", result.Components.Locality);
        Assert.Equal("ул. Тверская", result.Components.Street);
        Assert.Equal("д. 7", result.Components.House);
        Assert.Equal(
            ["STREET_TYPE_ASSUMED", "HOUSE_TYPE_ASSUMED"],
            result.Warnings.Select(warning => warning.Code).ToArray());
        Assert.All(result.Warnings, warning => Assert.False(string.IsNullOrWhiteSpace(warning.Message)));
    }

    [Fact]
    public void Normalize_adds_incomplete_address_warning_without_locality_or_region()
    {
        var result = _normalizer.Normalize("Тверская улица, 7");

        Assert.Null(result.Components.Locality);
        Assert.Null(result.Components.Region);
        Assert.Equal("ул. Тверская", result.Components.Street);
        Assert.Equal(
            ["HOUSE_TYPE_ASSUMED", "INCOMPLETE_ADDRESS"],
            result.Warnings.Select(warning => warning.Code).ToArray());
    }

    [Fact]
    public void Normalize_preserves_unclassified_parts_and_adds_warning()
    {
        var result = _normalizer.Normalize("г. Москва, ул. Тверская, д. 7, этаж 3");

        Assert.Equal("Россия, г. Москва, ул. Тверская, д. 7, этаж 3", result.NormalizedAddress);
        Assert.Equal(["этаж 3"], result.Components.Unclassified);
        var warning = Assert.Single(result.Warnings);
        Assert.Equal("UNCLASSIFIED_PART", warning.Code);
        Assert.Contains("этаж 3", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Normalize_does_not_turn_code_before_explicit_street_into_second_street()
    {
        var result = _normalizer.Normalize("МОСКВА,И-110,УЛ.ЩЕПКИНА,47,К.17");

        Assert.Equal(
            "Россия, г. Москва, ул. Щепкина, д. 47, корп. 17, И-110",
            result.NormalizedAddress);
        Assert.Equal("ул. Щепкина", result.Components.Street);
        Assert.Equal("д. 47", result.Components.House);
        Assert.Equal("корп. 17", result.Components.Building);
        Assert.Equal(["И-110"], result.Components.Unclassified);
        Assert.Equal(
            ["UNCLASSIFIED_PART", "HOUSE_TYPE_ASSUMED"],
            result.Warnings.Select(warning => warning.Code).ToArray());
        Assert.DoesNotContain("ул. И-110", result.NormalizedAddress, StringComparison.Ordinal);
        Assert.DoesNotContain("STREET_TYPE_ASSUMED", result.Warnings.Select(warning => warning.Code));
    }

    [Fact]
    public void Normalize_prefers_explicit_street_over_untyped_name_before_it()
    {
        var result = _normalizer.Normalize("Москва, Северный, ул. Щепкина, д. 47, к. 17");

        Assert.Equal(
            "Россия, г. Москва, ул. Щепкина, д. 47, корп. 17, Северный",
            result.NormalizedAddress);
        Assert.Equal("ул. Щепкина", result.Components.Street);
        Assert.Equal(["Северный"], result.Components.Unclassified);
        Assert.Equal(
            ["UNCLASSIFIED_PART"],
            result.Warnings.Select(warning => warning.Code).ToArray());
    }

    [Fact]
    public void Normalize_keeps_code_like_fragment_unclassified_without_locality()
    {
        var result = _normalizer.Normalize("И-110, ул. Щепкина, д. 47, к. 17");

        Assert.Equal(
            "Россия, ул. Щепкина, д. 47, корп. 17, И-110",
            result.NormalizedAddress);
        Assert.Null(result.Components.Locality);
        Assert.Equal("ул. Щепкина", result.Components.Street);
        Assert.Equal(["И-110"], result.Components.Unclassified);
        Assert.Equal(
            ["UNCLASSIFIED_PART", "INCOMPLETE_ADDRESS"],
            result.Warnings.Select(warning => warning.Code).ToArray());
    }

    [Fact]
    public void Normalize_discards_asterisks_and_does_not_invent_second_city()
    {
        var result = _normalizer.Normalize(
            "******, Г.МОСКВА, Е-621, УЛ.ОРЕНБУРГСКАЯ, Д.20, К.2, КВ.122");

        Assert.Equal(
            "Россия, г. Москва, ул. Оренбургская, д. 20, корп. 2, кв. 122, Е-621",
            result.NormalizedAddress);
        Assert.Equal("г. Москва", result.Components.Locality);
        Assert.Equal("ул. Оренбургская", result.Components.Street);
        Assert.Equal("д. 20", result.Components.House);
        Assert.Equal("корп. 2", result.Components.Building);
        Assert.Equal("кв. 122", result.Components.Apartment);
        Assert.Equal(["Е-621"], result.Components.Unclassified);
        Assert.Equal(
            ["UNCLASSIFIED_PART"],
            result.Warnings.Select(warning => warning.Code).ToArray());
        Assert.DoesNotContain(
            "LOCALITY_TYPE_ASSUMED",
            result.Warnings.Select(warning => warning.Code));
        Assert.DoesNotContain("*", result.NormalizedAddress, StringComparison.Ordinal);
        Assert.DoesNotContain("*", result.Components.Locality!, StringComparison.Ordinal);
        Assert.DoesNotContain(
            result.Components.Unclassified,
            part => part.Contains('*'));
    }

    [Fact]
    public void Normalize_discards_asterisk_only_fragments_without_warnings()
    {
        var result = _normalizer.Normalize("г. Москва, ***, ул. Щепкина, д. 47, к. 17");

        Assert.Equal("Россия, г. Москва, ул. Щепкина, д. 47, корп. 17", result.NormalizedAddress);
        Assert.Equal("ул. Щепкина", result.Components.Street);
        Assert.Empty(result.Components.Unclassified);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Normalize_combines_multiple_buildings()
    {
        var result = _normalizer.Normalize("г. Москва, ул. Тверская, д. 7, корп. 1, стр. 2");

        Assert.Equal("корп. 1, стр. 2", result.Components.Building);
        Assert.Contains("корп. 1, стр. 2", result.NormalizedAddress, StringComparison.Ordinal);
    }

    [Fact]
    public void Normalize_recognizes_city_without_type()
    {
        var result = _normalizer.Normalize("Казань");

        Assert.Equal("Россия, г. Казань", result.NormalizedAddress);
        Assert.Equal("г. Казань", result.Components.Locality);
        Assert.Empty(result.Warnings);
    }

    [Theory]
    [InlineData("ыыы")]
    [InlineData("123456")]
    [InlineData("******")]
    public void Normalize_throws_422_when_address_is_not_recognized(string input)
    {
        var exception = Assert.Throws<ApiException>(() => _normalizer.Normalize(input));

        Assert.Equal(422, exception.StatusCode);
        Assert.Equal("ADDRESS_NOT_RECOGNIZED", exception.Code);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Normalize_throws_400_for_blank_address(string input)
    {
        var exception = Assert.Throws<ApiException>(() => _normalizer.Normalize(input));

        Assert.Equal(400, exception.StatusCode);
        Assert.Equal("INVALID_ADDRESS", exception.Code);
    }

    [Fact]
    public void Normalize_throws_400_when_address_is_too_long()
    {
        var input = new string('а', AddressLimits.MaxLength + 1);

        var exception = Assert.Throws<ApiException>(() => _normalizer.Normalize(input));

        Assert.Equal(400, exception.StatusCode);
        Assert.Equal("INVALID_ADDRESS", exception.Code);
    }

    public static IEnumerable<object[]> StreetTypeAliases() => AliasCases(AddressPartKind.Street);

    public static IEnumerable<object[]> DistrictTypeAliases() => AliasCases(AddressPartKind.District);

    public static IEnumerable<object[]> LocalityTypeAliases() => AliasCases(AddressPartKind.Locality);

    public static IEnumerable<object[]> RegionTypeAliases() => AliasCases(AddressPartKind.Region);

    public static IEnumerable<object[]> HouseTypeAliases() => AliasCases(AddressPartKind.House);

    public static IEnumerable<object[]> BuildingTypeAliases() => AliasCases(AddressPartKind.Building);

    public static IEnumerable<object[]> ApartmentTypeAliases() => AliasCases(AddressPartKind.Apartment);

    [Theory]
    [MemberData(nameof(StreetTypeAliases))]
    public void Normalize_recognizes_every_supported_street_type_alias(string alias, string canonicalType)
    {
        var result = _normalizer.Normalize($"г. Москва, {alias} Тестовая, д. 1");

        Assert.Equal($"Россия, г. Москва, {canonicalType} Тестовая, д. 1", result.NormalizedAddress);
        Assert.Equal($"{canonicalType} Тестовая", result.Components.Street);
        Assert.DoesNotContain(result.Warnings, warning => warning.Code == "STREET_TYPE_ASSUMED");
    }

    [Theory]
    [MemberData(nameof(DistrictTypeAliases))]
    public void Normalize_recognizes_every_supported_district_type_alias(string alias, string canonicalType)
    {
        var expectedDistrict = canonicalType == "р-н"
            ? "Тестовый р-н"
            : $"{canonicalType} Тестовый";
        var result = _normalizer.Normalize(
            $"г. Москва, {alias} Тестовый, ул. Тверская, д. 1");

        Assert.Equal(expectedDistrict, result.Components.District);
        Assert.Equal(
            $"Россия, {expectedDistrict}, г. Москва, ул. Тверская, д. 1",
            result.NormalizedAddress);
    }

    [Theory]
    [MemberData(nameof(LocalityTypeAliases))]
    public void Normalize_recognizes_every_supported_locality_type_alias(string alias, string canonicalType)
    {
        var result = _normalizer.Normalize($"{alias} Тестовое, ул. Тверская, д. 1");

        Assert.Equal($"{canonicalType} Тестовое", result.Components.Locality);
        Assert.Equal(
            $"Россия, {canonicalType} Тестовое, ул. Тверская, д. 1",
            result.NormalizedAddress);
        Assert.DoesNotContain(result.Warnings, warning => warning.Code == "LOCALITY_TYPE_ASSUMED");
    }

    [Theory]
    [MemberData(nameof(RegionTypeAliases))]
    public void Normalize_recognizes_every_supported_region_type_alias(string alias, string canonicalType)
    {
        var expectedRegion = canonicalType switch
        {
            "обл." => "Тестовая обл.",
            "край" => "Тестовая край",
            "Республика" => "Республика Тестовая",
            "автономный округ" => "Тестовая автономный округ",
            "автономная обл." => "Тестовая автономная обл.",
            _ => $"{canonicalType} Тестовая",
        };
        var result = _normalizer.Normalize($"{alias} Тестовая");

        Assert.Equal(expectedRegion, result.Components.Region);
        Assert.Equal($"Россия, {expectedRegion}", result.NormalizedAddress);
    }

    [Theory]
    [MemberData(nameof(HouseTypeAliases))]
    public void Normalize_recognizes_every_supported_house_type_alias(string alias, string canonicalType)
    {
        var result = _normalizer.Normalize($"г. Москва, ул. Тверская, {alias} 7");

        Assert.Equal($"{canonicalType} 7", result.Components.House);
        Assert.Equal(
            $"Россия, г. Москва, ул. Тверская, {canonicalType} 7",
            result.NormalizedAddress);
        Assert.DoesNotContain(result.Warnings, warning => warning.Code == "HOUSE_TYPE_ASSUMED");
    }

    [Theory]
    [MemberData(nameof(BuildingTypeAliases))]
    public void Normalize_recognizes_every_supported_building_type_alias(string alias, string canonicalType)
    {
        var result = _normalizer.Normalize(
            $"г. Москва, ул. Тверская, д. 7, {alias} 1");

        Assert.Equal($"{canonicalType} 1", result.Components.Building);
        Assert.Equal(
            $"Россия, г. Москва, ул. Тверская, д. 7, {canonicalType} 1",
            result.NormalizedAddress);
    }

    [Theory]
    [MemberData(nameof(ApartmentTypeAliases))]
    public void Normalize_recognizes_every_supported_apartment_type_alias(string alias, string canonicalType)
    {
        var result = _normalizer.Normalize(
            $"г. Москва, ул. Тверская, д. 7, {alias} 5");

        Assert.Equal($"{canonicalType} 5", result.Components.Apartment);
        Assert.Equal(
            $"Россия, г. Москва, ул. Тверская, д. 7, {canonicalType} 5",
            result.NormalizedAddress);
    }

    private static IEnumerable<object[]> AliasCases(AddressPartKind kind) =>
        RussianAddressVocabulary.MarkerDefinitions
            .Where(definition => definition.Kind == kind)
            .SelectMany(
                definition => definition.Aliases,
                (definition, alias) => new object[]
                {
                    RussianAddressVocabulary.NormalizeAlias(alias),
                    definition.CanonicalType,
                });
}
