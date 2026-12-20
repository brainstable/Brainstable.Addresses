using System.Text;
using System.Text.RegularExpressions;
using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Errors;
using Brainstable.Addresses.GarIndex;
using Brainstable.Addresses.Geocoding;
using Brainstable.Addresses.Normalization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Brainstable.Addresses.Fias;

/// <summary>
/// Сопоставляет нормализованный адрес с объектами ГАР через официальный API ФИАС.
/// Координаты не возвращает: ГАР подтверждает адрес и выдаёт идентификаторы.
/// </summary>
internal sealed class FiasAddressService : IFiasAddressService
{
    private const double ExactConfidence = 0.95;
    private const double PartialHouseConfidence = 0.75;
    private const double PartialStreetConfidence = 0.55;
    private const double AmbiguousConfidence = 0.5;
    private const double GenericConfidence = 0.7;
    private const int MaxHints = 10;

    private static readonly Regex HouseNumberRegex = new(
        @"(?:дом|владение|здание|гараж|сооружение)\s+([^\s,]+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex BuildingNumberRegex = new(
        @"(?:строение|корпус|сооружение|литера|лит\.?)\s+([^\s,]+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex UnitNumberRegex = new(
        @"(?:квартира|офис|помещение|комната|кабинет)\s+([^\s,]+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private readonly IAddressNormalizer _normalizer;
    private readonly IFiasClient _fiasClient;
    private readonly FiasOptions _options;
    private readonly IMemoryCache _cache;
    private readonly ILogger<FiasAddressService> _logger;
    private readonly IGarLocalIndex? _localIndex;

    public FiasAddressService(
        IAddressNormalizer normalizer,
        IFiasClient fiasClient,
        IOptions<FiasOptions> options,
        IMemoryCache cache,
        ILogger<FiasAddressService> logger,
        IGarLocalIndex? localIndex = null)
    {
        _normalizer = normalizer;
        _fiasClient = fiasClient;
        _options = options.Value;
        _cache = cache;
        _logger = logger;
        _localIndex = localIndex;
    }

    public async Task<GarMatchResponse> MatchAsync(
        string address,
        bool includeInactive,
        CancellationToken cancellationToken)
    {
        var normalized = _normalizer.Normalize(address);
        var cacheKey =
            $"fias:match:v1:{_options.AddressType}:{(includeInactive ? 1 : 0)}:" +
            normalized.NormalizedAddress.ToLowerInvariant();

        if (_options.MatchCacheMinutes > 0 &&
            _cache.TryGetValue(cacheKey, out GarMatchResponse? cached) &&
            cached is not null)
        {
            _logger.LogDebug("Результат сопоставления с ГАР взят из кэша.");
            return cached;
        }

        var searchString = BuildSearchString(normalized.Components);
        var items = await _fiasClient.SearchAddressItemsAsync(searchString, cancellationToken);
        var match = Match(normalized.Components, items, includeInactive);

        var response = new GarMatchResponse
        {
            OriginalAddress = normalized.OriginalAddress,
            NormalizedAddress = normalized.NormalizedAddress,
            Components = normalized.Components,
            Warnings = normalized.Warnings,
            Gar = match,
        };

        var objectsToIndex = new List<GarAddressObject>();
        if (match.Object is not null)
        {
            objectsToIndex.Add(match.Object);
        }

        objectsToIndex.AddRange(match.Candidates.Select(candidate => candidate.Object));
        await TryIndexAsync(objectsToIndex, "match", cancellationToken);

        if (_options.MatchCacheMinutes > 0)
        {
            _cache.Set(cacheKey, response, TimeSpan.FromMinutes(_options.MatchCacheMinutes));
        }

        return response;
    }

    public async Task<GarAddressObject> GetByGuidAsync(
        Guid objectGuid,
        CancellationToken cancellationToken)
    {
        var items = await _fiasClient.GetAddressItemsByGuidAsync(objectGuid, cancellationToken);
        var item = items.FirstOrDefault(candidate => candidate.ObjectGuid == objectGuid);

        if (item is null)
        {
            throw new ApiException(
                StatusCodes.Status404NotFound,
                "GAR_OBJECT_NOT_FOUND",
                "Объект ГАР не найден",
                "В ГАР не найден объект с указанным GUID.");
        }

        var garObject = FiasObjectMapper.MapOrNull(item) ??
                        throw new ApiException(
                            StatusCodes.Status502BadGateway,
                            "FIAS_PROVIDER_ERROR",
                            "Ошибка ФИАС",
                            "API ФИАС вернул объект без GUID.");
        await TryIndexAsync([garObject], "object", cancellationToken);
        return garObject;
    }

    public async Task<GarHintsResponse> GetHintsAsync(
        string query,
        CancellationToken cancellationToken)
    {
        var normalizedQuery = query.Trim();
        var hints = await _fiasClient.GetAddressHintsAsync(normalizedQuery, cancellationToken);

        return new GarHintsResponse
        {
            Query = normalizedQuery,
            Hints = hints
                .Where(hint => hint.ObjectId > 0)
                .Take(MaxHints)
                .Select(hint => new GarHint
                {
                    ObjectId = hint.ObjectId,
                    Path = hint.Path,
                    FullName = hint.FullName,
                })
                .ToArray(),
        };
    }

    public async Task<GarItemsResponse> GetItemsAsync(
        GarItemsRequest request,
        CancellationToken cancellationToken)
    {
        var filter = new FiasAddressFilter
        {
            Path = NullIfWhiteSpace(request.Path),
            NamePart = NullIfWhiteSpace(request.NamePart),
            AddressLevel = request.AddressLevel,
            AddressType = _options.AddressType,
            IncludeDescendants = request.IncludeDescendants ? true : null,
            IncludeHist = request.IncludeHist ? true : null,
        };
        var items = await _fiasClient.GetAddressItemsAsync(filter, cancellationToken);
        var mapped = MapItems(items);
        var hasMore = mapped.Count > request.Limit;
        var selectedItems = mapped.Take(request.Limit).ToArray();
        await TryIndexAsync(selectedItems, "items", cancellationToken);

        return new GarItemsResponse
        {
            Items = selectedItems,
            HasMore = hasMore,
        };
    }

    public async Task<GarCadastralLookupResponse> GetByCadastralNumberAsync(
        string cadastralNumber,
        CancellationToken cancellationToken)
    {
        var items = await _fiasClient.GetAddressItemsByCadastralNumberAsync(
            cadastralNumber.Trim(),
            cancellationToken);
        var mapped = MapItems(items);

        if (mapped.Count == 0)
        {
            throw new ApiException(
                StatusCodes.Status404NotFound,
                "GAR_OBJECT_NOT_FOUND",
                "Объект ГАР не найден",
                "В ГАР не найден объект с указанным кадастровым номером.");
        }

        await TryIndexAsync(mapped, "cadastral", cancellationToken);
        return new GarCadastralLookupResponse { Items = mapped };
    }

    public async Task<GarDescendantCheckResponse> IsDescendantAsync(
        long ancestorId,
        long descendantId,
        CancellationToken cancellationToken)
    {
        var isDescendant = await _fiasClient.IsDescendantAsync(
            ancestorId,
            descendantId,
            cancellationToken);

        return new GarDescendantCheckResponse
        {
            AncestorId = ancestorId,
            DescendantId = descendantId,
            IsDescendant = isDescendant,
        };
    }

    public async Task<GarHasDescendantsResponse> HasDescendantsAsync(
        long parentId,
        int upToLevel,
        CancellationToken cancellationToken)
    {
        var hasDescendants = await _fiasClient.HasDescendantsAsync(
            parentId,
            upToLevel,
            cancellationToken);

        return new GarHasDescendantsResponse
        {
            ParentId = parentId,
            UpToLevel = upToLevel,
            HasDescendants = hasDescendants,
        };
    }

    private static List<GarAddressObject> MapItems(IEnumerable<FiasAddressItem> items)
    {
        var mapped = new List<GarAddressObject>();
        foreach (var item in items)
        {
            var mappedItem = FiasObjectMapper.MapOrNull(item);
            if (mappedItem is not null)
            {
                mapped.Add(mappedItem);
            }
        }

        return mapped;
    }

    private async Task TryIndexAsync(
        IEnumerable<GarAddressObject> garObjects,
        string source,
        CancellationToken cancellationToken)
    {
        if (_localIndex is null)
        {
            return;
        }

        var distinctObjects = garObjects
            .Where(item => item.ObjectGuid != Guid.Empty)
            .DistinctBy(item => item.ObjectGuid)
            .ToArray();
        if (distinctObjects.Length == 0)
        {
            return;
        }

        try
        {
            await _localIndex.UpsertManyAsync(distinctObjects, source, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Не удалось обновить локальный индекс ГАР.");
        }
    }

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private GarMatchResult Match(
        AddressComponents components,
        IReadOnlyList<FiasAddressItem> items,
        bool includeInactive)
    {
        var expectedStreet = NominatimQueryBuilder.ExtractExpectedStreetName(components.Street);
        var expectedHouse = ExtractComponentValue(components.House);
        var expectedBuilding = ExtractComponentValue(components.Building);
        var expectedUnit = ExtractComponentValue(components.Apartment);

        var hasHouse = expectedHouse is not null;
        var hasBuilding = expectedBuilding is not null;
        var hasUnit = expectedUnit is not null;
        var hasStreet = expectedStreet is not null;

        var evaluated = new List<EvaluatedCandidate>();
        var seenGuids = new HashSet<Guid>();

        foreach (var item in items)
        {
            if (!includeInactive && !item.IsActive)
            {
                continue;
            }

            if (item.ObjectGuid is not { } objectGuid || objectGuid == Guid.Empty || !seenGuids.Add(objectGuid))
            {
                continue;
            }

            var fullName = item.FullName ?? string.Empty;
            var streetMatch = expectedStreet is null || StreetMatches(item, expectedStreet);
            var houseMatch = expectedHouse is null || HouseMatches(fullName, expectedHouse);
            var buildingMatch = !hasBuilding || TokenMatches(fullName, BuildingNumberRegex, expectedBuilding!);
            var unitMatch = !hasUnit || TokenMatches(fullName, UnitNumberRegex, expectedUnit!);

            evaluated.Add(new EvaluatedCandidate(
                FiasObjectMapper.MapOrNull(item) ??
                throw new ApiException(
                    StatusCodes.Status502BadGateway,
                    "FIAS_PROVIDER_ERROR",
                    "Ошибка ФИАС",
                    "API ФИАС вернул объект без GUID."),
                streetMatch,
                houseMatch,
                buildingMatch,
                unitMatch));
        }

        if (hasHouse)
        {
            var houseBase = evaluated
                .Where(candidate =>
                    candidate.Object.ObjectLevelId == 10 &&
                    candidate.StreetMatch &&
                    candidate.HouseMatch)
                .ToList();

            if (hasUnit)
            {
                var exactPremises = evaluated
                    .Where(candidate =>
                        candidate.Object.ObjectLevelId is 11 or 12 &&
                        candidate.StreetMatch &&
                        candidate.HouseMatch &&
                        candidate.BuildingMatch &&
                        candidate.UnitMatch)
                    .ToList();

                if (exactPremises.Count > 0)
                {
                    return ResolveExactOrAmbiguous(exactPremises, ExactConfidence);
                }
            }

            if (!hasUnit)
            {
                var exactHouses = houseBase.Where(candidate => candidate.BuildingMatch).ToList();
                if (exactHouses.Count > 0)
                {
                    return ResolveExactOrAmbiguous(exactHouses, ExactConfidence);
                }
            }

            if (houseBase.Count == 1)
            {
                return BuildPartial(houseBase[0], PartialHouseConfidence);
            }

            if (houseBase.Count > 1)
            {
                return BuildAmbiguous(houseBase, GarObjectLevel.House);
            }
        }

        if (hasStreet)
        {
            var streetMatches = evaluated
                .Where(candidate =>
                    candidate.Object.ObjectLevelId == 8 &&
                    candidate.StreetMatch)
                .ToList();

            if (streetMatches.Count > 0)
            {
                if (hasHouse)
                {
                    return streetMatches.Count == 1
                        ? BuildPartial(streetMatches[0], PartialStreetConfidence)
                        : BuildAmbiguous(streetMatches, GarObjectLevel.Street);
                }

                return ResolveExactOrAmbiguous(streetMatches, ExactConfidence);
            }

            if (hasHouse)
            {
                return BuildNotFound();
            }
        }

        var genericCandidates = evaluated
            .Where(candidate => candidate.Object.ObjectLevelId != 9)
            .Take(_options.MaxCandidates)
            .ToList();

        if (genericCandidates.Count == 0)
        {
            return BuildNotFound();
        }

        if (genericCandidates.Count == 1)
        {
            return ResolveExactOrAmbiguous(genericCandidates, GenericConfidence);
        }

        return BuildAmbiguous(genericCandidates, GarObjectLevel.Unknown);
    }

    private GarMatchResult ResolveExactOrAmbiguous(
        IReadOnlyList<EvaluatedCandidate> candidates,
        double confidence)
    {
        if (candidates.Count == 1)
        {
            return new GarMatchResult
            {
                Status = GarMatchStatus.Exact,
                Level = candidates[0].Object.Level,
                Confidence = confidence,
                Object = candidates[0].Object,
                Candidates =
                [
                    new GarMatchCandidate
                    {
                        Object = candidates[0].Object,
                        Confidence = confidence,
                    },
                ],
            };
        }

        var level = candidates.Select(candidate => candidate.Object.Level).Distinct().ToArray() is [var singleLevel]
            ? singleLevel
            : GarObjectLevel.Unknown;

        return BuildAmbiguous(candidates, level);
    }

    private GarMatchResult BuildPartial(EvaluatedCandidate candidate, double confidence) => new()
    {
        Status = GarMatchStatus.Partial,
        Level = candidate.Object.Level,
        Confidence = confidence,
        Object = candidate.Object,
        Candidates =
        [
            new GarMatchCandidate
            {
                Object = candidate.Object,
                Confidence = confidence,
            },
        ],
    };

    private GarMatchResult BuildAmbiguous(
        IReadOnlyList<EvaluatedCandidate> candidates,
        GarObjectLevel level)
    {
        var selected = candidates
            .Take(_options.MaxCandidates)
            .Select(candidate => new GarMatchCandidate
            {
                Object = candidate.Object,
                Confidence = AmbiguousConfidence,
            })
            .ToArray();

        return new GarMatchResult
        {
            Status = GarMatchStatus.Ambiguous,
            Level = level,
            Confidence = null,
            Object = null,
            Candidates = selected,
        };
    }

    private static GarMatchResult BuildNotFound() => new()
    {
        Status = GarMatchStatus.NotFound,
        Level = GarObjectLevel.Unknown,
        Confidence = null,
        Object = null,
        Candidates = [],
    };

    private static string BuildSearchString(AddressComponents components)
    {
        var parts = new List<string>();

        if (!string.IsNullOrWhiteSpace(components.PostalCode))
        {
            parts.Add(components.PostalCode);
        }

        parts.Add(components.Country);
        AddIfPresent(parts, components.Region);
        AddIfPresent(parts, components.District);
        AddIfPresent(parts, components.Locality);
        AddIfPresent(parts, components.Street);
        AddIfPresent(parts, components.House);
        AddIfPresent(parts, components.Building);
        AddIfPresent(parts, components.Apartment);
        return string.Join(", ", parts);
    }

    private static void AddIfPresent(List<string> parts, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            parts.Add(value);
        }
    }

    private static bool StreetMatches(FiasAddressItem item, string expectedStreet)
    {
        var street = item.Hierarchy?
            .FirstOrDefault(part => part.ObjectLevelId == 8)?
            .FullName;

        if (string.IsNullOrWhiteSpace(street))
        {
            street = item.FullName;
        }

        return Compact(street).Contains(expectedStreet, StringComparison.Ordinal);
    }

    private static bool HouseMatches(string fullName, string expectedHouse) =>
        TokenMatches(fullName, HouseNumberRegex, expectedHouse);

    private static bool TokenMatches(string fullName, Regex regex, string expected)
    {
        var match = regex.Match(fullName);
        return match.Success &&
               string.Equals(
                   NominatimQueryBuilder.NormalizeHouseForComparison(match.Groups[1].Value),
                   expected,
                   StringComparison.Ordinal);
    }

    private static string? ExtractComponentValue(string? canonicalComponent)
    {
        if (string.IsNullOrWhiteSpace(canonicalComponent))
        {
            return null;
        }

        var trimmed = canonicalComponent.Trim();
        var separatorIndex = trimmed.IndexOf(' ');
        var value = separatorIndex >= 0 ? trimmed[(separatorIndex + 1)..].Trim() : trimmed;
        return value.Length == 0
            ? null
            : NominatimQueryBuilder.NormalizeHouseForComparison(value);
    }

    private static string Compact(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        foreach (var character in value.ToLowerInvariant().Replace('ё', 'е'))
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }

    private sealed record EvaluatedCandidate(
        GarAddressObject Object,
        bool StreetMatch,
        bool HouseMatch,
        bool BuildingMatch,
        bool UnitMatch);
}
