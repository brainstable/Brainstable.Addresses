using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Errors;

namespace Brainstable.Addresses.Normalization;

/// <summary>
/// Локальный детерминированный нормализатор российских адресов.
/// Не обращается к внешним сервисам и не проверяет существование адреса.
/// </summary>
public sealed class AddressNormalizer : IAddressNormalizer
{
    public NormalizeAddressResponse Normalize(string address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "INVALID_ADDRESS",
                "Некорректный адрес",
                "Укажите адрес непустой строкой.");
        }

        if (address.Length > AddressLimits.MaxLength)
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "INVALID_ADDRESS",
                "Некорректный адрес",
                $"Адрес должен содержать не более {AddressLimits.MaxLength} символов.");
        }

        var originalAddress = address.Trim();
        var parts = AddressParser.Parse(TextNormalizer.CleanRaw(address));

        string? postalCode = null;
        string? region = null;
        string? district = null;
        string? locality = null;
        string? street = null;
        string? house = null;
        string? building = null;
        string? apartment = null;
        var unclassified = new List<string>();
        var warnings = new List<AddressWarning>();
        var warningKeys = new HashSet<string>(StringComparer.Ordinal);

        void AddWarning(string code, string message)
        {
            if (warningKeys.Add($"{code}\u001F{message}"))
            {
                warnings.Add(new AddressWarning { Code = code, Message = message });
            }
        }

        void AddUnclassified(string value)
        {
            var extra = TextNormalizer.CleanFragment(value);
            if (extra.Length == 0 || unclassified.Contains(extra, StringComparer.Ordinal))
            {
                return;
            }

            unclassified.Add(extra);
            AddWarning(
                "UNCLASSIFIED_PART",
                $"Часть адреса не распознана и сохранена без изменений: «{extra}».");
        }

        foreach (var part in parts)
        {
            switch (part.Kind)
            {
                case AddressPartKind.PostalCode:
                    if (postalCode is null)
                    {
                        postalCode = part.Value;
                    }
                    else if (!string.Equals(postalCode, part.Value, StringComparison.Ordinal))
                    {
                        AddUnclassified(part.Value);
                    }

                    break;
                case AddressPartKind.Country:
                    break;
                case AddressPartKind.Region:
                    AddSingle(ref region, FormatRegion(part), AddUnclassified);
                    break;
                case AddressPartKind.District:
                    AddSingle(ref district, FormatDistrict(part), AddUnclassified);
                    break;
                case AddressPartKind.Locality:
                    AddLocality(ref locality, FormatLocality(part));
                    break;
                case AddressPartKind.Street:
                    AddSingle(ref street, FormatStreet(part), AddUnclassified);
                    break;
                case AddressPartKind.House:
                    AddSingle(ref house, FormatNumberPart(part), AddUnclassified);
                    break;
                case AddressPartKind.Building:
                    AddBuilding(ref building, FormatNumberPart(part));
                    break;
                case AddressPartKind.Apartment:
                    AddSingle(ref apartment, FormatNumberPart(part), AddUnclassified);
                    break;
                case AddressPartKind.Unclassified:
                    AddUnclassified(part.Value);
                    break;
                default:
                    AddUnclassified(part.Value);
                    break;
            }

            if (part.TypeAssumed)
            {
                switch (part.Kind)
                {
                    case AddressPartKind.Street:
                        AddWarning(
                            "STREET_TYPE_ASSUMED",
                            "Тип улицы не указан — использовано сокращение «ул.». Проверьте результат.");
                        break;
                    case AddressPartKind.Locality:
                        AddWarning(
                            "LOCALITY_TYPE_ASSUMED",
                            "Тип населённого пункта не указан — использовано сокращение «г.». Проверьте результат.");
                        break;
                    case AddressPartKind.House:
                        AddWarning(
                            "HOUSE_TYPE_ASSUMED",
                            "Тип дома не указан — использовано сокращение «д.». Проверьте результат.");
                        break;
                }
            }
        }

        var isRecognized = region is not null ||
                           district is not null ||
                           locality is not null ||
                           street is not null ||
                           house is not null ||
                           building is not null ||
                           apartment is not null;

        if (!isRecognized)
        {
            throw new ApiException(
                StatusCodes.Status422UnprocessableEntity,
                "ADDRESS_NOT_RECOGNIZED",
                "Адрес не распознан",
                "Не удалось выделить компоненты адреса. Укажите населённый пункт, улицу или дом.");
        }

        if (locality is null && region is null && district is null)
        {
            AddWarning(
                "INCOMPLETE_ADDRESS",
                "Не указан регион или населённый пункт — точность геокодирования может быть ниже.");
        }

        var canonicalParts = new List<string>();
        if (postalCode is not null)
        {
            canonicalParts.Add(postalCode);
        }

        canonicalParts.Add("Россия");

        AddIfPresent(canonicalParts, region);
        AddIfPresent(canonicalParts, district);
        AddIfPresent(canonicalParts, locality);
        AddIfPresent(canonicalParts, street);
        AddIfPresent(canonicalParts, house);
        AddIfPresent(canonicalParts, building);
        AddIfPresent(canonicalParts, apartment);
        canonicalParts.AddRange(unclassified);

        return new NormalizeAddressResponse
        {
            OriginalAddress = originalAddress,
            NormalizedAddress = string.Join(", ", canonicalParts),
            Components = new AddressComponents
            {
                PostalCode = postalCode,
                Country = "Россия",
                Region = region,
                District = district,
                Locality = locality,
                Street = street,
                House = house,
                Building = building,
                Apartment = apartment,
                Unclassified = unclassified,
            },
            Warnings = warnings,
        };
    }

    private static void AddSingle(ref string? target, string value, Action<string> addUnclassified)
    {
        if (target is null)
        {
            target = value;
        }
        else if (!string.Equals(target, value, StringComparison.Ordinal))
        {
            addUnclassified(value);
        }
    }

    private static void AddLocality(ref string? target, string value)
    {
        if (target is null)
        {
            target = value;
            return;
        }

        if (target.Split(", ", StringSplitOptions.RemoveEmptyEntries).Contains(value, StringComparer.Ordinal))
        {
            return;
        }

        target = $"{target}, {value}";
    }

    private static void AddBuilding(ref string? target, string value)
    {
        if (target is null)
        {
            target = value;
            return;
        }

        if (target.Split(", ", StringSplitOptions.RemoveEmptyEntries).Contains(value, StringComparer.Ordinal))
        {
            return;
        }

        target = $"{target}, {value}";
    }

    private static void AddIfPresent(List<string> target, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            target.Add(value);
        }
    }

    private static string FormatRegion(AddressPart part)
    {
        var name = TextNormalizer.FixNameCasing(part.Value);

        return part.Type switch
        {
            "обл." => $"{name} обл.",
            "край" => $"{name} край",
            "Республика" => $"Республика {name}",
            "автономный округ" => FormatAutonomousOkrug(name),
            "автономная обл." => $"{name} автономная обл.",
            _ => name,
        };
    }

    private static string FormatAutonomousOkrug(string name)
    {
        var separatorIndex = name.IndexOf(" - ", StringComparison.Ordinal);
        if (separatorIndex > 0)
        {
            var mainPart = name[..separatorIndex];
            var clarification = name[(separatorIndex + 3)..];
            if (clarification.Length > 0)
            {
                return $"{mainPart} автономный округ - {clarification}";
            }
        }

        return $"{name} автономный округ";
    }

    private static string FormatDistrict(AddressPart part)
    {
        var name = TextNormalizer.FixNameCasing(part.Value);
        return part.Type == "р-н" ? $"{name} р-н" : $"{part.Type} {name}";
    }

    private static string FormatLocality(AddressPart part)
    {
        var name = TextNormalizer.FixNameCasing(part.Value);
        if (part.Type == "г." && RussianAddressVocabulary.TryGetCanonicalCity(name, out var canonical))
        {
            name = canonical;
        }

        return $"{part.Type} {name}";
    }

    private static string FormatStreet(AddressPart part) =>
        $"{part.Type} {TextNormalizer.FixNameCasing(part.Value)}";

    private static string FormatNumberPart(AddressPart part) =>
        $"{part.Type} {TextNormalizer.NormalizeNumber(part.Value)}";
}
