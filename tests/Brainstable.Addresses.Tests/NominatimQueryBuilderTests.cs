using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Geocoding;
using Brainstable.Addresses.Normalization;

namespace Brainstable.Addresses.Tests;

public sealed class NominatimQueryBuilderTests
{
    [Fact]
    public void Build_uses_full_street_type_after_street_name()
    {
        var components = new AddressComponents
        {
            Street = "ул. Тверская",
            House = "д. 7",
            Locality = "г. Москва",
            Country = "Россия",
        };

        var query = NominatimQueryBuilder.Build(components, includeHouse: true);

        Assert.Equal("Тверская улица, 7, Москва, Россия", query);
    }

    [Fact]
    public void Build_without_house_omits_house_for_street_fallback()
    {
        var components = new AddressComponents
        {
            Street = "ул. Тверская",
            House = "д. 7",
            Locality = "г. Москва",
            Country = "Россия",
        };

        var query = NominatimQueryBuilder.Build(components, includeHouse: false);

        Assert.Equal("Тверская улица, Москва, Россия", query);
    }

    [Fact]
    public void Build_expands_region_district_and_postal_code()
    {
        var components = new AddressComponents
        {
            PostalCode = "143000",
            Region = "Московская обл.",
            District = "Одинцовский р-н",
            Locality = "г. Одинцово",
            Street = "ул. Маршала Жукова",
            House = "д. 5",
            Country = "Россия",
        };

        var query = NominatimQueryBuilder.Build(components, includeHouse: true);

        Assert.Equal(
            "Маршала Жукова улица, 5, Одинцово, Одинцовский район, Московская область, 143000, Россия",
            query);
    }

    [Theory]
    [InlineData("пр-кт Мира", "Мира проспект")]
    [InlineData("пер. Сивцев Вражек", "Сивцев Вражек переулок")]
    [InlineData("пл. Красная", "Красная площадь")]
    [InlineData("мкр. Северный", "микрорайон Северный")]
    [InlineData("линия 1-я", "1-я линия")]
    public void Build_expands_street_types_and_orders_them_for_osm(string street, string expectedStreet)
    {
        var components = new AddressComponents
        {
            Street = street,
            House = "д. 1",
            Locality = "г. Москва",
            Country = "Россия",
        };

        var query = NominatimQueryBuilder.Build(components, includeHouse: true);

        Assert.Equal($"{expectedStreet}, 1, Москва, Россия", query);
    }

    [Fact]
    public void Build_keeps_autonomous_okrug_and_expands_autonomous_oblast()
    {
        var okrug = new AddressComponents
        {
            Region = "Ханты-Мансийский автономный округ - Югра",
            Locality = "г. Сургут",
            Country = "Россия",
        };
        var oblast = new AddressComponents
        {
            Region = "Еврейская автономная обл.",
            Locality = "г. Биробиджан",
            Country = "Россия",
        };

        Assert.Equal(
            "Сургут, Ханты-Мансийский автономный округ - Югра, Россия",
            NominatimQueryBuilder.Build(okrug, includeHouse: false));
        Assert.Equal(
            "Биробиджан, Еврейская автономная область, Россия",
            NominatimQueryBuilder.Build(oblast, includeHouse: false));
    }

    [Fact]
    public void Build_strips_prefixes_from_multiple_localities()
    {
        var components = new AddressComponents
        {
            Locality = "г. Москва, пос. Сосенское",
            Street = "ул. Летово",
            House = "д. 1",
            Country = "Россия",
        };

        var query = NominatimQueryBuilder.Build(components, includeHouse: true);

        Assert.Equal("Летово улица, 1, Москва, Сосенское, Россия", query);
    }

    [Theory]
    [InlineData("д. 7", "7")]
    [InlineData("д. 7А", "7А")]
    [InlineData("влд. 12/4", "12/4")]
    [InlineData("д. 7 а", "7А")]
    public void ExtractExpectedHouseNumber_normalizes_house_value(string house, string expected)
    {
        Assert.Equal(expected, NominatimQueryBuilder.ExtractExpectedHouseNumber(house));
    }

    [Fact]
    public void HouseMatches_accepts_case_and_latin_lookalikes_but_not_other_number()
    {
        Assert.True(NominatimQueryBuilder.HouseMatches("7а", "7А"));
        Assert.True(NominatimQueryBuilder.HouseMatches("7A", "7А"));
        Assert.True(NominatimQueryBuilder.HouseMatches(" 7 / 9 ", "7/9"));
        Assert.False(NominatimQueryBuilder.HouseMatches("7", "7А"));
        Assert.False(NominatimQueryBuilder.HouseMatches(null, "7"));
        Assert.False(NominatimQueryBuilder.HouseMatches("7", null));
    }

    [Theory]
    [InlineData("ул. Тверская", "тверская")]
    [InlineData("пр-кт Мира", "мира")]
    [InlineData("пл. Красная", "красная")]
    [InlineData("мкр. Северный", "северный")]
    [InlineData("линия 1-я", "1я")]
    public void ExtractExpectedStreetName_normalizes_street_name(string street, string expected)
    {
        Assert.Equal(expected, NominatimQueryBuilder.ExtractExpectedStreetName(street));
    }

    [Theory]
    [InlineData("Тверская улица", "тверская", true)]
    [InlineData("проспект Мира", "мира", true)]
    [InlineData("Красная площадь", "красная", true)]
    [InlineData("1-я линия", "1я", true)]
    [InlineData("улица Гиляровского", "мира", false)]
    [InlineData("проспект Мира (дублёр)", "мира", false)]
    [InlineData(null, "мира", false)]
    public void StreetMatches_compares_names_without_street_type(
        string? actualStreet,
        string expectedStreet,
        bool expected)
    {
        Assert.Equal(expected, NominatimQueryBuilder.StreetMatches(actualStreet, expectedStreet));
    }

    public static IEnumerable<object[]> StreetTypeCases() =>
        RussianAddressVocabulary.MarkerDefinitions
            .Where(definition => definition.Kind == AddressPartKind.Street)
            .GroupBy(definition => definition.CanonicalType, StringComparer.Ordinal)
            .Select(group => new object[] { group.Key, group.First().Aliases[0] });

    [Theory]
    [MemberData(nameof(StreetTypeCases))]
    public void Build_expands_every_supported_street_type(string canonicalType, string fullType)
    {
        var components = new AddressComponents
        {
            Street = $"{canonicalType} Тестовая",
            House = "д. 1",
            Locality = "г. Москва",
            Country = "Россия",
        };

        var query = NominatimQueryBuilder.Build(components, includeHouse: true);

        Assert.True(
            query == $"Тестовая {fullType}, 1, Москва, Россия" ||
            query == $"{fullType} Тестовая, 1, Москва, Россия",
            $"Неожиданный запрос Nominatim для типа «{canonicalType}»: {query}");
    }

    [Theory]
    [InlineData("двлд. 7", "7")]
    [InlineData("з/у 5", "5")]
    [InlineData("м/м 12", "12")]
    [InlineData("ОНС 3", "3")]
    public void ExtractExpectedHouseNumber_strips_new_house_type_prefixes(
        string house,
        string expected)
    {
        Assert.Equal(expected, NominatimQueryBuilder.ExtractExpectedHouseNumber(house));
    }

    [Theory]
    [InlineData("пос. Заречный", "Заречный")]
    [InlineData("ст-ца Тестовая", "Тестовая")]
    [InlineData("м-ко Тестовая", "Тестовая")]
    [InlineData("п. ж/д ст. Тестовая", "Тестовая")]
    public void Build_strips_supported_locality_type_prefixes(string locality, string expectedName)
    {
        var components = new AddressComponents
        {
            Locality = locality,
            Country = "Россия",
        };

        Assert.Equal($"{expectedName}, Россия", NominatimQueryBuilder.Build(components, includeHouse: false));
    }
}
