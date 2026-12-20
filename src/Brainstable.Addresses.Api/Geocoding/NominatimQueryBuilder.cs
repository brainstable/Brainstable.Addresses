using System.Text;
using System.Text.RegularExpressions;
using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Normalization;

namespace Brainstable.Addresses.Geocoding;

/// <summary>
/// Готовит строку запроса для Nominatim. В отличие от канонической записи адреса
/// используются полные названия типов улиц в привычном для OSM порядке «имя + тип».
/// </summary>
internal static class NominatimQueryBuilder
{
    private static readonly Dictionary<string, string> StreetTypes = BuildStreetTypes();

    private static readonly HashSet<string> PrefixStreetTypes = new(StringComparer.Ordinal)
    {
        "мкр.",
        "тер.",
        "км",
        "берег",
        "вал",
        "зона",
        "остров",
        "парк",
        "сад",
        "сквер",
        "усадьба",
    };

    private static readonly string[] LocalityPrefixes = BuildLocalityPrefixes();

    private static readonly string[] HousePrefixes = BuildHousePrefixes();

    private static readonly Regex StreetTypePrefixRegex = new(
        $@"^(?:{BuildStreetTypeAlternation()})\.?\s+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex StreetTypeSuffixRegex = new(
        $@"\s+(?:{BuildStreetTypeAlternation()})\.?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static Dictionary<string, string> BuildStreetTypes() =>
        RussianAddressVocabulary.MarkerDefinitions
            .Where(definition => definition.Kind == AddressPartKind.Street)
            .GroupBy(definition => definition.CanonicalType, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.First().Aliases[0],
                StringComparer.Ordinal);

    private static string[] BuildLocalityPrefixes() =>
        RussianAddressVocabulary.MarkerDefinitions
            .Where(definition => definition.Kind == AddressPartKind.Locality)
            .SelectMany(definition => definition.Aliases.Append(definition.CanonicalType))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(value => value.Length)
            .ToArray();

    private static string[] BuildHousePrefixes() =>
        RussianAddressVocabulary.MarkerDefinitions
            .Where(definition => definition.Kind == AddressPartKind.House)
            .Select(definition => definition.CanonicalType)
            .Distinct(StringComparer.Ordinal)
            .OrderByDescending(value => value.Length)
            .ToArray();

    private static string BuildStreetTypeAlternation() =>
        string.Join(
            '|',
            RussianAddressVocabulary.MarkerDefinitions
                .Where(definition => definition.Kind == AddressPartKind.Street)
                .SelectMany(definition => definition.Aliases.Append(definition.CanonicalType))
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(value => value.Length)
                .ThenBy(value => value, StringComparer.Ordinal)
                .Select(value => Regex.Escape(value).Replace(@"\ ", @"\s+", StringComparison.Ordinal)));

    public static string Build(AddressComponents components, bool includeHouse)
    {
        var parts = new List<string>();

        var street = BuildStreet(components.Street);
        if (street is not null)
        {
            parts.Add(street);
        }

        if (includeHouse)
        {
            var house = StripKnownPrefix(components.House, HousePrefixes);
            if (house is not null)
            {
                parts.Add(house);
            }
        }

        AddLocalities(parts, components.Locality);

        var district = StripDistrictSuffix(components.District);
        if (district is not null)
        {
            parts.Add(district);
        }

        var region = ExpandRegion(components.Region);
        if (region is not null)
        {
            parts.Add(region);
        }

        if (!string.IsNullOrWhiteSpace(components.PostalCode))
        {
            parts.Add(components.PostalCode);
        }

        parts.Add(components.Country);
        return string.Join(", ", parts);
    }

    public static string? ExtractExpectedHouseNumber(string? house)
    {
        var stripped = StripKnownPrefix(house, HousePrefixes);
        return stripped is null ? null : NormalizeHouseForComparison(stripped);
    }

    public static string? ExtractExpectedStreetName(string? street)
    {
        var normalized = NormalizeStreetForComparison(street);
        return normalized.Length == 0 ? null : normalized;
    }

    public static bool HouseMatches(string? actualHouse, string? expectedHouse)
    {
        if (string.IsNullOrWhiteSpace(expectedHouse) || string.IsNullOrWhiteSpace(actualHouse))
        {
            return false;
        }

        return string.Equals(
            NormalizeHouseForComparison(actualHouse),
            NormalizeHouseForComparison(expectedHouse),
            StringComparison.Ordinal);
    }

    public static bool StreetMatches(string? actualStreet, string? expectedStreet)
    {
        if (string.IsNullOrWhiteSpace(expectedStreet) || string.IsNullOrWhiteSpace(actualStreet))
        {
            return false;
        }

        var actual = NormalizeStreetForComparison(actualStreet);
        return actual.Length > 0 && string.Equals(actual, expectedStreet, StringComparison.Ordinal);
    }

    public static string NormalizeHouseForComparison(string value)
    {
        var text = value.Trim().TrimStart('№').Trim().ToUpperInvariant();
        var builder = new StringBuilder(text.Length);

        foreach (var character in text)
        {
            if (char.IsWhiteSpace(character))
            {
                continue;
            }

            builder.Append(MapLatinLookalike(character));
        }

        return builder.ToString();
    }

    private static string? BuildStreet(string? street)
    {
        if (string.IsNullOrWhiteSpace(street))
        {
            return null;
        }

        var value = street.Trim();
        var separator = value.IndexOf(' ');
        if (separator <= 0)
        {
            return value;
        }

        var type = value[..separator];
        var name = value[(separator + 1)..].Trim();
        if (!StreetTypes.TryGetValue(type, out var fullType) || name.Length == 0)
        {
            return value;
        }

        return PrefixStreetTypes.Contains(type)
            ? $"{fullType} {name}"
            : $"{name} {fullType}";
    }

    private static void AddLocalities(List<string> parts, string? locality)
    {
        if (string.IsNullOrWhiteSpace(locality))
        {
            return;
        }

        foreach (var rawPart in locality.Split(", ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var part = StripKnownPrefix(rawPart, LocalityPrefixes);
            if (part is not null)
            {
                parts.Add(part);
            }
        }
    }

    private static string? StripKnownPrefix(string? value, string[] prefixes)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var text = value.Trim();
        foreach (var prefix in prefixes.OrderByDescending(item => item.Length))
        {
            if (text.StartsWith(prefix + " ", StringComparison.OrdinalIgnoreCase))
            {
                var rest = text[(prefix.Length + 1)..].Trim();
                return rest.Length > 0 ? rest : null;
            }

            if (string.Equals(text, prefix, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
        }

        return text;
    }

    private static string? StripDistrictSuffix(string? district)
    {
        if (string.IsNullOrWhiteSpace(district))
        {
            return null;
        }

        var value = district.Trim();
        return value.EndsWith(" р-н", StringComparison.OrdinalIgnoreCase)
            ? $"{value[..^4]} район"
            : value;
    }

    private static string? ExpandRegion(string? region)
    {
        if (string.IsNullOrWhiteSpace(region))
        {
            return null;
        }

        var value = region.Trim();
        if (value.EndsWith(" автономная обл.", StringComparison.OrdinalIgnoreCase))
        {
            return $"{value[..^" автономная обл.".Length]} автономная область";
        }

        if (value.EndsWith(" обл.", StringComparison.OrdinalIgnoreCase))
        {
            return $"{value[..^" обл.".Length]} область";
        }

        return value;
    }

    private static string NormalizeStreetForComparison(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var text = value.Trim();
        var changed = true;
        while (changed && text.Length > 0)
        {
            changed = false;

            var prefixMatch = StreetTypePrefixRegex.Match(text);
            if (prefixMatch.Success)
            {
                text = text[prefixMatch.Length..].Trim();
                changed = true;
            }

            var suffixMatch = StreetTypeSuffixRegex.Match(text);
            if (suffixMatch.Success && suffixMatch.Index > 0)
            {
                text = text[..suffixMatch.Index].Trim();
                changed = true;
            }
        }

        var builder = new StringBuilder(text.Length);
        foreach (var character in text.ToLowerInvariant().Replace('ё', 'е'))
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }

    private static char MapLatinLookalike(char character) => character switch
    {
        'A' => 'А',
        'B' => 'В',
        'C' => 'С',
        'E' => 'Е',
        'H' => 'Н',
        'K' => 'К',
        'M' => 'М',
        'O' => 'О',
        'P' => 'Р',
        'T' => 'Т',
        'X' => 'Х',
        _ => character,
    };
}
