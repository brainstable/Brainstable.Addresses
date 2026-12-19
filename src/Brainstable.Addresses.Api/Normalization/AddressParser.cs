using System.Text.RegularExpressions;

namespace Brainstable.Addresses.Normalization;

internal sealed record AddressPart(
    AddressPartKind Kind,
    string Value,
    string Type,
    bool TypeAssumed = false);

/// <summary>Разбирает свободную запись российского адреса на типизированные компоненты.</summary>
internal static class AddressParser
{
    private static readonly IReadOnlyDictionary<string, MarkerInfo> Markers = BuildMarkerMap();
    private static readonly Regex MarkerRegex = BuildMarkerRegex();

    public static IReadOnlyList<AddressPart> Parse(string cleanedInput)
    {
        var candidates = new List<Candidate>();

        foreach (var rawChunk in cleanedInput.Split(
                     ',',
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var chunk = TextNormalizer.CleanFragment(rawChunk);
            if (chunk.Length == 0)
            {
                continue;
            }

            candidates.AddRange(ParseChunk(chunk));
        }

        return Classify(ExpandUntyped(candidates));
    }

    private static List<Candidate> ParseChunk(string chunk)
    {
        var result = new List<Candidate>();

        if (TextNormalizer.TryParsePostalCode(chunk, out var postalCode))
        {
            result.Add(Candidate.FromPart(new AddressPart(
                AddressPartKind.PostalCode,
                postalCode,
                string.Empty)));
            return result;
        }

        if (TextNormalizer.IsCountry(chunk))
        {
            result.Add(CountryCandidate());
            return result;
        }

        var withoutCountry = TextNormalizer.StripLeadingCountry(chunk);
        if (withoutCountry is not null)
        {
            result.Add(CountryCandidate());
            if (withoutCountry.Length > 0)
            {
                result.AddRange(ParseChunk(withoutCountry));
            }

            return result;
        }

        if (RussianAddressVocabulary.TryGetCanonicalCity(chunk, out var canonicalCity))
        {
            result.Add(Candidate.FromPart(new AddressPart(
                AddressPartKind.Locality,
                canonicalCity,
                "г.")));
            return result;
        }

        var matches = MarkerRegex.Matches(chunk);
        if (matches.Count == 0)
        {
            result.Add(Candidate.FromUntyped(chunk));
            return result;
        }

        var tokens = new List<RawToken>();
        var position = 0;

        foreach (Match match in matches)
        {
            if (match.Index > position)
            {
                var before = TextNormalizer.CleanFragment(chunk[position..match.Index]);
                if (before.Length > 0)
                {
                    tokens.Add(RawToken.FromText(before));
                }
            }

            var alias = RussianAddressVocabulary.NormalizeAlias(match.Groups["marker"].Value);
            if (!Markers.TryGetValue(alias, out var marker))
            {
                throw new InvalidOperationException($"Не найден маркер адреса «{alias}».");
            }

            tokens.Add(RawToken.FromMarker(marker));
            position = match.Index + match.Length;
        }

        if (position < chunk.Length)
        {
            var tail = TextNormalizer.CleanFragment(chunk[position..]);
            if (tail.Length > 0)
            {
                tokens.Add(RawToken.FromText(tail));
            }
        }

        return ResolveTokens(tokens);
    }

    private static List<Candidate> ResolveTokens(List<RawToken> tokens)
    {
        var result = new List<Candidate>();
        string? pending = null;

        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];

            if (!token.IsMarker)
            {
                pending = pending is null ? token.Text! : $"{pending} {token.Text}";
                continue;
            }

            var info = token.Marker!;
            var nextText = index + 1 < tokens.Count && !tokens[index + 1].IsMarker
                ? tokens[index + 1].Text
                : null;
            var nextIsHouse = nextText is not null && TextNormalizer.LooksLikeHouseNumber(nextText);

            if (info.AutoHouseOrVillage)
            {
                if (nextText is not null)
                {
                    info = nextIsHouse
                        ? new MarkerInfo(AddressPartKind.House, "д.")
                        : new MarkerInfo(AddressPartKind.Locality, "д.", SuffixCapable: true);
                }
                else
                {
                    info = pending is not null
                        ? new MarkerInfo(AddressPartKind.Locality, "д.", SuffixCapable: true)
                        : new MarkerInfo(AddressPartKind.House, "д.");
                }
            }

            var treatAsSuffix = false;
            if (info.SuffixCapable && pending is not null)
            {
                if (nextText is null)
                {
                    treatAsSuffix = true;
                }
                else if (info.Kind == AddressPartKind.Street && nextIsHouse)
                {
                    treatAsSuffix = true;
                }
                else if (info.Kind is AddressPartKind.Region or AddressPartKind.District)
                {
                    treatAsSuffix = true;
                }
                else if (info.Kind == AddressPartKind.Locality &&
                         (nextIsHouse || TextNormalizer.IsPostalCode(nextText)))
                {
                    treatAsSuffix = true;
                }
            }

            if (treatAsSuffix)
            {
                var value = pending!;
                pending = null;

                // Уточнение автономного округа после дефиса: «... автономный округ — Югра».
                if (info.Kind == AddressPartKind.Region &&
                    info.CanonicalType == "автономный округ" &&
                    nextText is not null &&
                    nextText.StartsWith('-'))
                {
                    var clarification = TextNormalizer.CleanFragment(nextText.TrimStart('-'));
                    if (clarification.Length > 0)
                    {
                        value = $"{value} - {clarification}";
                        index++;
                    }
                }

                AddTyped(result, info, value, typeAssumed: false);
                continue;
            }

            if (pending is not null)
            {
                result.Add(Candidate.FromUntyped(pending));
                pending = null;
            }

            if (nextText is not null)
            {
                index++;
                AddTyped(result, info, nextText, typeAssumed: false);
            }
        }

        if (pending is not null)
        {
            result.Add(Candidate.FromUntyped(pending));
        }

        return result;
    }

    private static void AddTyped(
        List<Candidate> result,
        MarkerInfo info,
        string rawValue,
        bool typeAssumed)
    {
        var value = TextNormalizer.CleanFragment(rawValue);
        if (value.Length == 0)
        {
            return;
        }

        if (info.Kind == AddressPartKind.Street &&
            TextNormalizer.TrySplitTrailingHouseNumber(value, out var streetName, out var houseNumber))
        {
            result.Add(Candidate.FromPart(new AddressPart(
                AddressPartKind.Street,
                streetName,
                info.CanonicalType,
                typeAssumed)));
            result.Add(Candidate.FromUntyped(houseNumber));
            return;
        }

        result.Add(Candidate.FromPart(new AddressPart(
            info.Kind,
            value,
            info.CanonicalType,
            typeAssumed)));
    }

    private static List<Candidate> ExpandUntyped(List<Candidate> candidates)
    {
        var result = new List<Candidate>(candidates.Count);

        foreach (var candidate in candidates)
        {
            if (candidate.Part is not null)
            {
                result.Add(candidate);
            }
            else
            {
                result.AddRange(ExpandUntypedFragment(candidate.UntypedText!));
            }
        }

        return result;
    }

    private static List<Candidate> ExpandUntypedFragment(string text)
    {
        var cleaned = TextNormalizer.CleanFragment(text);
        if (cleaned.Length == 0)
        {
            return [];
        }

        foreach (var alias in RussianAddressVocabulary.KnownCityAliases)
        {
            var isExact = cleaned.Equals(alias, StringComparison.OrdinalIgnoreCase);
            var hasContinuation = cleaned.Length > alias.Length &&
                                  cleaned.StartsWith(alias, StringComparison.OrdinalIgnoreCase) &&
                                  char.IsWhiteSpace(cleaned[alias.Length]);

            if (!isExact && !hasContinuation)
            {
                continue;
            }

            var canonical = RussianAddressVocabulary.KnownCitiesByAlias[alias];
            var result = new List<Candidate>
            {
                Candidate.FromPart(new AddressPart(AddressPartKind.Locality, canonical, "г.")),
            };

            if (hasContinuation)
            {
                var rest = cleaned[alias.Length..].Trim();
                if (rest.Length > 0)
                {
                    result.AddRange(ExpandUntypedFragment(rest));
                }
            }

            return result;
        }

        // «Этаж 3», «подъезд 2» и подобные уточнения не являются домом и не должны дробиться.
        if (TextNormalizer.IsLikelyExtra(cleaned))
        {
            return [Candidate.FromUntyped(cleaned)];
        }

        if (TextNormalizer.TrySplitTrailingHouseNumber(cleaned, out var restText, out var numberText))
        {
            var result = ExpandUntypedFragment(restText);
            result.Add(Candidate.FromUntyped(numberText));
            return result;
        }

        return [Candidate.FromUntyped(cleaned)];
    }

    private static List<AddressPart> Classify(List<Candidate> candidates)
    {
        var result = new List<AddressPart>(candidates.Count);

        for (var index = 0; index < candidates.Count; index++)
        {
            var candidate = candidates[index];
            if (candidate.Part is not null)
            {
                result.Add(candidate.Part);
                continue;
            }

            var text = TextNormalizer.CleanFragment(candidate.UntypedText);
            if (text.Length == 0)
            {
                continue;
            }

            if (!HasKind(result, AddressPartKind.PostalCode) &&
                TextNormalizer.TryParsePostalCode(text, out var postalCode))
            {
                result.Add(new AddressPart(AddressPartKind.PostalCode, postalCode, string.Empty));
                continue;
            }

            if (TextNormalizer.IsCountry(text))
            {
                continue;
            }

            if (TextNormalizer.IsLikelyExtra(text))
            {
                result.Add(UnclassifiedPart(text));
                continue;
            }

            if (TextNormalizer.LooksLikeCodeFragment(text))
            {
                result.Add(UnclassifiedPart(text));
                continue;
            }

            if (TextNormalizer.LooksLikeHouseNumber(text))
            {
                var hasContext = HasKind(result, AddressPartKind.Locality) ||
                                 HasKind(result, AddressPartKind.Street) ||
                                 HasKind(result, AddressPartKind.Region) ||
                                 HasKind(result, AddressPartKind.District) ||
                                 HasKind(result, AddressPartKind.Building) ||
                                 HasKind(result, AddressPartKind.Apartment);

                if (!HasKind(result, AddressPartKind.House) && hasContext)
                {
                    result.Add(new AddressPart(
                        AddressPartKind.House,
                        text,
                        "д.",
                        TypeAssumed: true));
                }
                else
                {
                    result.Add(UnclassifiedPart(text));
                }

                continue;
            }

            var hasLocality = HasKind(result, AddressPartKind.Locality);
            var hasStreet = HasKind(result, AddressPartKind.Street);

            if (!hasLocality)
            {
                var explicitLocalityAhead = candidates
                    .Skip(index + 1)
                    .Any(candidate => candidate.Part?.Kind == AddressPartKind.Locality);

                if (explicitLocalityAhead)
                {
                    // Явно типизированный населённый пункт важнее: необъявленный фрагмент
                    // перед ним не должен превращаться во второй город.
                    result.Add(UnclassifiedPart(text));
                    continue;
                }

                if (hasStreet)
                {
                    result.Add(new AddressPart(
                        AddressPartKind.Locality,
                        text,
                        "г.",
                        TypeAssumed: true));
                    continue;
                }

                var hasStreetAhead = false;
                var hasNameBeforeHouse = false;
                var hasHouseAhead = false;

                for (var lookahead = index + 1; lookahead < candidates.Count; lookahead++)
                {
                    var next = candidates[lookahead];
                    if (next.Part is not null)
                    {
                        if (next.Part.Kind == AddressPartKind.Street)
                        {
                            hasStreetAhead = true;
                        }
                        else if (next.Part.Kind is AddressPartKind.House
                                 or AddressPartKind.Apartment
                                 or AddressPartKind.Building)
                        {
                            hasHouseAhead = true;
                            break;
                        }

                        continue;
                    }

                    var nextText = TextNormalizer.CleanFragment(next.UntypedText);
                    if (nextText.Length == 0 ||
                        TextNormalizer.IsPostalCode(nextText) ||
                        TextNormalizer.IsLikelyExtra(nextText) ||
                        TextNormalizer.LooksLikeCodeFragment(nextText))
                    {
                        continue;
                    }

                    if (TextNormalizer.LooksLikeHouseNumber(nextText))
                    {
                        hasHouseAhead = true;
                        break;
                    }

                    hasNameBeforeHouse = true;
                    break;
                }

                if (!hasHouseAhead)
                {
                    for (var lookahead = index + 1; lookahead < candidates.Count; lookahead++)
                    {
                        var next = candidates[lookahead];
                        if (next.Part?.Kind is AddressPartKind.House
                            or AddressPartKind.Apartment
                            or AddressPartKind.Building)
                        {
                            hasHouseAhead = true;
                            break;
                        }

                        if (next.UntypedText is { } nextText &&
                            (TextNormalizer.LooksLikeHouseNumber(nextText) ||
                             TextNormalizer.IsPostalCode(nextText)))
                        {
                            hasHouseAhead = true;
                            break;
                        }
                    }
                }

                if (hasStreetAhead || hasNameBeforeHouse)
                {
                    result.Add(new AddressPart(
                        AddressPartKind.Locality,
                        text,
                        "г.",
                        TypeAssumed: true));
                }
                else if (hasHouseAhead)
                {
                    result.Add(new AddressPart(
                        AddressPartKind.Street,
                        text,
                        "ул.",
                        TypeAssumed: true));
                }
                else
                {
                    result.Add(UnclassifiedPart(text));
                }

                continue;
            }

            if (!hasStreet)
            {
                var explicitStreetAhead = candidates
                    .Skip(index + 1)
                    .Any(candidate => candidate.Part?.Kind == AddressPartKind.Street);

                if (explicitStreetAhead)
                {
                    // Явно типизированная улица важнее: необъявленный фрагмент перед ней
                    // не должен превращаться во вторую улицу.
                    result.Add(UnclassifiedPart(text));
                    continue;
                }

                result.Add(new AddressPart(
                    AddressPartKind.Street,
                    text,
                    "ул.",
                    TypeAssumed: true));
                continue;
            }

            result.Add(UnclassifiedPart(text));
        }

        return result;
    }

    private static bool HasKind(List<AddressPart> parts, AddressPartKind kind) =>
        parts.Any(part => part.Kind == kind);

    private static Candidate CountryCandidate() =>
        Candidate.FromPart(new AddressPart(AddressPartKind.Country, "Россия", "Россия"));

    private static AddressPart UnclassifiedPart(string text) =>
        new(AddressPartKind.Unclassified, text, string.Empty);

    private static Dictionary<string, MarkerInfo> BuildMarkerMap()
    {
        var map = new Dictionary<string, MarkerInfo>(StringComparer.OrdinalIgnoreCase);

        foreach (var definition in RussianAddressVocabulary.MarkerDefinitions)
        {
            var info = new MarkerInfo(
                definition.Kind,
                definition.CanonicalType,
                definition.SuffixCapable,
                definition.AutoHouseOrVillage);

            foreach (var rawAlias in definition.Aliases)
            {
                var alias = RussianAddressVocabulary.NormalizeAlias(rawAlias);
                if (!map.TryAdd(alias, info))
                {
                    throw new InvalidOperationException($"Дублирующийся псевдоним маркера адреса: «{rawAlias}».");
                }
            }
        }

        return map;
    }

    private static Regex BuildMarkerRegex()
    {
        var aliases = Markers.Keys
            .OrderByDescending(alias => alias.Length)
            .ThenBy(alias => alias, StringComparer.Ordinal)
            .Select(alias => Regex.Escape(alias).Replace(@"\ ", @"\s+", StringComparison.Ordinal));

        var pattern =
            @"(?<![\p{L}\p{N}])(?<marker>" +
            string.Join('|', aliases) +
            @")(?![\p{L}\p{N}])\s*\.?";

        return new Regex(
            pattern,
            RegexOptions.Compiled |
            RegexOptions.CultureInvariant |
            RegexOptions.IgnoreCase);
    }

    private sealed record RawToken(bool IsMarker, MarkerInfo? Marker, string? Text)
    {
        public static RawToken FromMarker(MarkerInfo marker) => new(true, marker, null);

        public static RawToken FromText(string text) => new(false, null, text);
    }

    private sealed record Candidate(AddressPart? Part, string? UntypedText)
    {
        public static Candidate FromPart(AddressPart part) => new(part, null);

        public static Candidate FromUntyped(string text) => new(null, text);
    }
}
