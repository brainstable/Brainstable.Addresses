namespace Brainstable.Addresses.Normalization;

internal enum AddressPartKind
{
    PostalCode,
    Country,
    Region,
    District,
    Locality,
    Street,
    House,
    Building,
    Apartment,
    Unclassified,
}

internal sealed record MarkerInfo(
    AddressPartKind Kind,
    string CanonicalType,
    bool SuffixCapable = false,
    bool AutoHouseOrVillage = false);

internal sealed record MarkerDefinition(
    AddressPartKind Kind,
    string CanonicalType,
    string[] Aliases,
    bool SuffixCapable = false,
    bool AutoHouseOrVillage = false);

internal static class RussianAddressVocabulary
{
    public static readonly IReadOnlyList<MarkerDefinition> MarkerDefinitions =
    [
        // Регионы
        new(AddressPartKind.Region, "обл.", ["область", "обл"], SuffixCapable: true),
        new(AddressPartKind.Region, "край", ["край"], SuffixCapable: true),
        new(AddressPartKind.Region, "Республика", ["республика", "респ"], SuffixCapable: true),
        new(AddressPartKind.Region, "автономный округ", ["автономный округ", "ао"], SuffixCapable: true),
        new(AddressPartKind.Region, "автономная обл.", ["автономная область", "автономная обл"], SuffixCapable: true),

        // Районы
        new(AddressPartKind.District, "р-н", ["район", "р-н", "р-он"], SuffixCapable: true),

        // Населённые пункты
        new(AddressPartKind.Locality, "г.", ["город", "г", "гор"], SuffixCapable: true),
        new(AddressPartKind.Locality, "пос.", ["посёлок", "поселок", "пос"], SuffixCapable: true),
        new(
            AddressPartKind.Locality,
            "пгт",
            ["посёлок городского типа", "поселок городского типа", "пгт"],
            SuffixCapable: true),
        new(
            AddressPartKind.Locality,
            "рп",
            ["рабочий посёлок", "рабочий поселок", "рп"],
            SuffixCapable: true),
        new(AddressPartKind.Locality, "д.", ["деревня", "дер"], SuffixCapable: true),
        new(AddressPartKind.Locality, "с.", ["село", "с"], SuffixCapable: true),
        new(AddressPartKind.Locality, "ст-ца", ["станица", "ст-ца"], SuffixCapable: true),
        new(AddressPartKind.Locality, "х.", ["хутор", "х"], SuffixCapable: true),
        new(AddressPartKind.Locality, "аул", ["аул"], SuffixCapable: true),
        new(AddressPartKind.Locality, "ст.", ["станция", "ст"], SuffixCapable: true),
        new(AddressPartKind.Locality, "платф.", ["платформа", "платф"], SuffixCapable: true),
        new(AddressPartKind.Locality, "разъезд", ["разъезд"], SuffixCapable: true),

        // Улицы и иные элементы адресации
        new(AddressPartKind.Street, "ул.", ["улица", "ул"], SuffixCapable: true),
        new(AddressPartKind.Street, "пр-кт", ["проспект", "просп", "пр-кт", "пр-т", "пр"], SuffixCapable: true),
        new(AddressPartKind.Street, "пер.", ["переулок", "пер"], SuffixCapable: true),
        new(AddressPartKind.Street, "пр-д", ["проезд", "пр-д"], SuffixCapable: true),
        new(AddressPartKind.Street, "ш.", ["шоссе", "ш"], SuffixCapable: true),
        new(AddressPartKind.Street, "наб.", ["набережная", "наб"], SuffixCapable: true),
        new(AddressPartKind.Street, "б-р", ["бульвар", "б-р"], SuffixCapable: true),
        new(AddressPartKind.Street, "пл.", ["площадь", "пл"], SuffixCapable: true),
        new(AddressPartKind.Street, "мкр.", ["микрорайон", "мкр", "мкр-н"], SuffixCapable: true),
        new(AddressPartKind.Street, "ал.", ["аллея", "ал"], SuffixCapable: true),
        new(AddressPartKind.Street, "туп.", ["тупик", "туп"], SuffixCapable: true),
        new(AddressPartKind.Street, "кв-л", ["квартал", "кв-л"], SuffixCapable: true),
        new(AddressPartKind.Street, "линия", ["линия"], SuffixCapable: true),
        new(AddressPartKind.Street, "тракт", ["тракт"], SuffixCapable: true),
        new(AddressPartKind.Street, "тер.", ["территория", "тер"], SuffixCapable: true),
        new(AddressPartKind.Street, "спуск", ["спуск"], SuffixCapable: true),
        new(AddressPartKind.Street, "подъём", ["подъём", "подъем"], SuffixCapable: true),
        new(AddressPartKind.Street, "взвоз", ["взвоз"], SuffixCapable: true),

        // Дома и владения
        new(AddressPartKind.House, "д.", ["дом"]),
        new(AddressPartKind.House, "д.", ["д"], AutoHouseOrVillage: true),
        new(AddressPartKind.House, "влд.", ["владение", "влд", "вл"]),
        new(AddressPartKind.House, "уч.", ["участок", "уч"]),
        new(AddressPartKind.House, "зд.", ["здание", "зд"]),
        new(AddressPartKind.House, "гар.", ["гараж", "гар"]),

        // Корпуса, строения, литеры
        new(AddressPartKind.Building, "корп.", ["корпус", "корп", "к"]),
        new(AddressPartKind.Building, "стр.", ["строение", "стр"]),
        new(AddressPartKind.Building, "соор.", ["сооружение", "соор"]),
        new(AddressPartKind.Building, "лит.", ["литера", "лит"]),

        // Квартиры и помещения
        new(AddressPartKind.Apartment, "кв.", ["квартира", "кв"]),
        new(AddressPartKind.Apartment, "оф.", ["офис", "оф"]),
        new(AddressPartKind.Apartment, "помещ.", ["помещение", "помещ", "пом"]),
        new(AddressPartKind.Apartment, "комн.", ["комната", "комн"]),
        new(AddressPartKind.Apartment, "каб.", ["кабинет", "каб"]),
    ];

    // Крупные и административные центры, которые часто вводят без типа населённого пункта.
    private static readonly string[] Cities =
    [
        "Москва", "Санкт-Петербург", "Севастополь",
        "Абакан", "Майкоп", "Уфа", "Улан-Удэ", "Махачкала", "Магас", "Нальчик", "Элиста",
        "Черкесск", "Петрозаводск", "Сыктывкар", "Симферополь", "Йошкар-Ола", "Саранск",
        "Якутск", "Владикавказ", "Казань", "Кызыл", "Ижевск", "Грозный", "Чебоксары",
        "Барнаул", "Чита", "Петропавловск-Камчатский", "Краснодар", "Красноярск", "Пермь",
        "Владивосток", "Ставрополь", "Хабаровск", "Благовещенск", "Архангельск",
        "Астрахань", "Белгород", "Брянск", "Владимир", "Волгоград", "Вологда", "Воронеж",
        "Иваново", "Иркутск", "Калининград", "Калуга", "Кемерово", "Киров", "Кострома",
        "Курган", "Курск", "Липецк", "Магадан", "Мурманск", "Нижний Новгород",
        "Великий Новгород", "Новосибирск", "Омск", "Оренбург", "Орёл", "Пенза", "Псков",
        "Ростов-на-Дону", "Рязань", "Самара", "Саратов", "Южно-Сахалинск", "Екатеринбург",
        "Смоленск", "Тамбов", "Тверь", "Томск", "Тула", "Тюмень", "Ульяновск", "Челябинск",
        "Ярославль", "Луганск", "Донецк", "Херсон", "Запорожье", "Мелитополь",
        "Ханты-Мансийск", "Салехард", "Анадырь", "Сочи", "Химки", "Балашиха", "Подольск",
        "Мытищи", "Люберцы", "Красногорск", "Королёв", "Одинцово", "Домодедово", "Щёлково",
        "Пушкино", "Коломна", "Серпухов", "Ногинск", "Электросталь", "Обнинск",
        "Новороссийск", "Таганрог", "Шахты", "Волгодонск", "Норильск", "Сургут",
        "Нижневартовск", "Нефтеюганск", "Тобольск", "Новый Уренгой", "Ноябрьск", "Ангарск",
        "Братск", "Бийск", "Новокузнецк", "Тольятти", "Сызрань", "Набережные Челны",
        "Нижнекамск", "Альметьевск", "Зеленодольск", "Армавир", "Кисловодск", "Пятигорск",
        "Ессентуки", "Геленджик", "Анапа", "Воркута", "Ухта", "Северодвинск", "Дзержинск",
        "Арзамас", "Старый Оскол", "Керчь",
    ];

    public static readonly IReadOnlyDictionary<string, string> KnownCitiesByAlias = BuildCityAliases();

    public static readonly IReadOnlyList<string> KnownCityAliases =
        KnownCitiesByAlias.Keys.OrderByDescending(alias => alias.Length).ToArray();

    public static string NormalizeAlias(string value) =>
        TextNormalizer.CollapseWhitespace(value)
            .Trim()
            .Trim('.')
            .ToLowerInvariant();

    public static bool TryGetCanonicalCity(string? value, out string canonical)
    {
        canonical = string.Empty;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return KnownCitiesByAlias.TryGetValue(ToCityLookupKey(value), out canonical!);
    }

    private static Dictionary<string, string> BuildCityAliases()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var city in Cities)
        {
            AddCityAlias(result, city, city);
            AddCityAlias(result, city.Replace('ё', 'е'), city);
            AddCityAlias(result, city.Replace('ё', 'е').Replace('-', ' '), city);

            if (city == "Санкт-Петербург")
            {
                AddCityAlias(result, "Санкт Петербург", city);
                AddCityAlias(result, "Петербург", city);
            }
        }

        return result;
    }

    private static void AddCityAlias(Dictionary<string, string> target, string alias, string canonical)
    {
        var key = ToCityLookupKey(alias);
        if (key.Length > 0)
        {
            target[key] = canonical;
        }
    }

    private static string ToCityLookupKey(string value) =>
        TextNormalizer.CollapseWhitespace(value)
            .Trim()
            .ToLowerInvariant()
            .Replace('ё', 'е');
}
