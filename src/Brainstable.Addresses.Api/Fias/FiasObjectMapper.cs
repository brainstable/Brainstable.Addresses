using Brainstable.Addresses.Contracts;

namespace Brainstable.Addresses.Fias;

/// <summary>Преобразует DTO официального API ФИАС в контракты приложения.</summary>
internal static class FiasObjectMapper
{
    public static GarAddressObject? MapOrNull(FiasAddressItem item)
    {
        if (item.ObjectGuid is not { } objectGuid || objectGuid == Guid.Empty)
        {
            return null;
        }

        var details = item.AddressDetails;
        var hierarchy = (item.Hierarchy ?? [])
            .Where(part => part.ObjectGuid is not null && part.ObjectGuid != Guid.Empty)
            .Select(part => new GarHierarchyItem
            {
                ObjectId = part.ObjectId,
                ObjectGuid = part.ObjectGuid!.Value,
                ObjectLevelId = part.ObjectLevelId,
                Level = MapLevel(part.ObjectLevelId),
                FullName = part.FullName,
                FullNameShort = part.FullNameShort,
                ObjectType = part.ObjectType,
                Name = part.Name,
                TypeName = part.TypeName,
                TypeShortName = part.TypeShortName,
                Number = part.Number,
                KladrCode = part.KladrCode,
                HierarchyPlace = part.HierarchyPlace,
                HistNames = (part.HistNames ?? [])
                    .Where(history => !string.IsNullOrWhiteSpace(history.Name))
                    .Select(history => new GarHistoricalName
                    {
                        Name = history.Name,
                        ShortType = history.ShortType,
                    })
                    .ToArray(),
            })
            .ToArray();

        return new GarAddressObject
        {
            ObjectId = item.ObjectId,
            ObjectGuid = objectGuid,
            ObjectLevelId = item.ObjectLevelId,
            Level = MapLevel(item.ObjectLevelId),
            IsActive = item.IsActive,
            RegionCode = item.RegionCode,
            FullName = item.FullName,
            Path = item.Path,
            PostalCode = details?.PostalCode,
            Okato = details?.Okato,
            Oktmo = details?.Oktmo,
            KladrCode = details?.KladrCode,
            CadastralNumber = details?.CadastralNumber,
            AddressType = item.AddressType,
            OperationTypeId = item.OperationTypeId,
            HierarchyPlace = item.HierarchyPlace,
            FederalDistrict = item.FederalDistrict is null
                ? null
                : new GarFederalDistrict
                {
                    Id = item.FederalDistrict.Id,
                    FullName = item.FederalDistrict.FullName,
                    ShortName = item.FederalDistrict.ShortName,
                    CenterId = item.FederalDistrict.CenterId,
                },
            SuccessorRef = MapRef(item.SuccessorRef),
            AddressDetails = details is null
                ? null
                : new GarAddressDetails
                {
                    PostalCode = details.PostalCode,
                    IfnsUl = details.IfnsUl,
                    IfnsFl = details.IfnsFl,
                    IfnsTul = details.IfnsTul,
                    IfnsTfl = details.IfnsTfl,
                    Okato = details.Okato,
                    Oktmo = details.Oktmo,
                    KladrCode = details.KladrCode,
                    CadastralNumber = details.CadastralNumber,
                    ApartBuilding = details.ApartBuilding,
                    RemoveCadastr = details.RemoveCadastr,
                    OktmoBudget = details.OktmoBudget,
                    IsAdmCapital = details.IsAdmCapital,
                    IsMunCapital = details.IsMunCapital,
                },
            Hierarchy = hierarchy,
        };
    }

    public static GarObjectLevel MapLevel(int objectLevelId) => objectLevelId switch
    {
        0 => GarObjectLevel.Unknown,
        1 => GarObjectLevel.Region,
        6 => GarObjectLevel.Locality,
        8 => GarObjectLevel.Street,
        9 => GarObjectLevel.LandPlot,
        10 => GarObjectLevel.House,
        11 => GarObjectLevel.Premises,
        12 => GarObjectLevel.Room,
        _ => GarObjectLevel.Other,
    };

    private static GarObjectRef? MapRef(FiasObjectRef? source)
    {
        if (source?.ObjectGuid is not { } objectGuid || objectGuid == Guid.Empty)
        {
            return null;
        }

        return new GarObjectRef
        {
            ObjectId = source.ObjectId,
            ObjectGuid = objectGuid,
        };
    }
}
