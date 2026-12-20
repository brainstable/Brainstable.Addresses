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
        new(AddressPartKind.Region, "автономный округ", ["автономный округ", "авт. округ", "а.окр", "ао"], SuffixCapable: true),
        new(AddressPartKind.Region, "автономная обл.", ["автономная область", "автономная обл", "а.обл"], SuffixCapable: true),

        // Районы, муниципальные и административно-территориальные единицы
        new(AddressPartKind.District, "р-н", ["район", "р-н", "р-он"], SuffixCapable: true),
        new(AddressPartKind.District, "м.р-н", ["муниципальный район", "м.р-н"], SuffixCapable: true),
        new(AddressPartKind.District, "м.о.", ["муниципальный округ", "м.о."], SuffixCapable: true),
        new(AddressPartKind.District, "г.о.", ["городской округ", "г.о."], SuffixCapable: true),
        new(
            AddressPartKind.District,
            "г.о.вн.д.",
            ["городской округ с внутригородским делением", "г.о.вн.д."],
            SuffixCapable: true),
        new(AddressPartKind.District, "г.п.", ["городское поселение", "г.п."], SuffixCapable: true),
        new(AddressPartKind.District, "с.п.", ["сельское поселение", "с.п."], SuffixCapable: true),
        new(AddressPartKind.District, "вн.р-н", ["внутригородской район", "вн.р-н"], SuffixCapable: true),
        new(
            AddressPartKind.District,
            "вн.тер.г.",
            ["внутригородское муниципальное образование", "вн.тер.г."],
            SuffixCapable: true),
        new(AddressPartKind.District, "с/с", ["сельсовет", "с/с"], SuffixCapable: true),
        new(AddressPartKind.District, "ж/р", ["жилой район", "ж/р"], SuffixCapable: true),
        new(AddressPartKind.District, "п/р", ["промышленный район", "п/р"], SuffixCapable: true),

        // Населённые пункты
        new(AddressPartKind.Locality, "г.", ["город", "г", "гор"], SuffixCapable: true),
        new(AddressPartKind.Locality, "пос.", ["посёлок", "поселок", "поселение", "пос", "п"], SuffixCapable: true),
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
        new(AddressPartKind.Locality, "дп.", ["дачный посёлок", "дачный поселок", "дп"], SuffixCapable: true),
        new(AddressPartKind.Locality, "сп.", ["сельский посёлок", "сельский поселок", "сп"], SuffixCapable: true),
        new(AddressPartKind.Locality, "кп.", ["курортный посёлок", "курортный поселок", "кп"], SuffixCapable: true),
        new(AddressPartKind.Locality, "гп.", ["городской посёлок", "городской поселок", "гп"], SuffixCapable: true),
        new(AddressPartKind.Locality, "нп.", ["населённый пункт", "населенный пункт", "нп"], SuffixCapable: true),
        new(AddressPartKind.Locality, "д.", ["деревня", "дер"], SuffixCapable: true),
        new(AddressPartKind.Locality, "с.", ["село", "с"], SuffixCapable: true),
        new(AddressPartKind.Locality, "сл.", ["слобода", "сл"], SuffixCapable: true),
        new(AddressPartKind.Locality, "ст-ца", ["станица", "ст-ца"], SuffixCapable: true),
        new(AddressPartKind.Locality, "х.", ["хутор", "х"], SuffixCapable: true),
        new(AddressPartKind.Locality, "у.", ["улус", "у"], SuffixCapable: true),
        new(AddressPartKind.Locality, "аул", ["аул"], SuffixCapable: true),
        new(AddressPartKind.Locality, "аал", ["аал"], SuffixCapable: true),
        new(AddressPartKind.Locality, "арбан", ["арбан"], SuffixCapable: true),
        new(AddressPartKind.Locality, "ст.", ["станция", "ст"], SuffixCapable: true),
        new(AddressPartKind.Locality, "платф.", ["платформа", "платф"], SuffixCapable: true),
        new(AddressPartKind.Locality, "разъезд", ["разъезд", "рзд"], SuffixCapable: true),
        new(AddressPartKind.Locality, "м-ко", ["местечко", "м-ко"], SuffixCapable: true),
        new(AddressPartKind.Locality, "зим.", ["зимовье", "зим"], SuffixCapable: true),
        new(AddressPartKind.Locality, "в-ки", ["выселки", "в-ки"], SuffixCapable: true),
        new(AddressPartKind.Locality, "г-к", ["городок", "г-к"], SuffixCapable: true),
        new(AddressPartKind.Locality, "з-ка", ["заимка", "з-ка"], SuffixCapable: true),
        new(AddressPartKind.Locality, "п-к", ["починок", "п-к"], SuffixCapable: true),
        new(AddressPartKind.Locality, "киш.", ["кишлак", "киш"], SuffixCapable: true),
        new(
            AddressPartKind.Locality,
            "п. ст.",
            ["посёлок при станции", "поселок при станции", "посёлок станции", "поселок станции", "п. ст."],
            SuffixCapable: true),
        new(
            AddressPartKind.Locality,
            "п. ж/д ст.",
            [
                "посёлок при железнодорожной станции",
                "поселок при железнодорожной станции",
                "п. ж/д ст.",
            ],
            SuffixCapable: true),
        new(
            AddressPartKind.Locality,
            "ж/д бл-ст",
            ["железнодорожный блокпост", "ж/д бл-ст"],
            SuffixCapable: true),
        new(
            AddressPartKind.Locality,
            "ж/д б-ка",
            ["железнодорожная будка", "ж/д б-ка"],
            SuffixCapable: true),
        new(
            AddressPartKind.Locality,
            "ж/д в-ка",
            ["железнодорожная ветка", "ж/д в-ка"],
            SuffixCapable: true),
        new(
            AddressPartKind.Locality,
            "ж/д к-ма",
            ["железнодорожная казарма", "ж/д к-ма"],
            SuffixCapable: true),
        new(
            AddressPartKind.Locality,
            "ж/д к-т",
            ["железнодорожный комбинат", "ж/д к-т"],
            SuffixCapable: true),
        new(
            AddressPartKind.Locality,
            "ж/д пл-ма",
            ["железнодорожная платформа", "ж/д пл-ма"],
            SuffixCapable: true),
        new(
            AddressPartKind.Locality,
            "ж/д пл-ка",
            ["железнодорожная площадка", "ж/д пл-ка"],
            SuffixCapable: true),
        new(
            AddressPartKind.Locality,
            "ж/д п.п.",
            ["железнодорожный путевой пост", "ж/д п.п."],
            SuffixCapable: true),
        new(
            AddressPartKind.Locality,
            "ж/д о.п.",
            ["железнодорожный остановочный пункт", "ж/д о.п."],
            SuffixCapable: true),
        new(
            AddressPartKind.Locality,
            "ж/д рзд.",
            ["железнодорожный разъезд", "ж/д рзд."],
            SuffixCapable: true),
        new(
            AddressPartKind.Locality,
            "ж/д ст.",
            ["железнодорожная станция", "ж/д ст."],
            SuffixCapable: true),
        new(AddressPartKind.Locality, "юрты", ["юрты", "ю"], SuffixCapable: true),

        // Улицы и иные элементы улично-дорожной сети
        new(AddressPartKind.Street, "ул.", ["улица", "ул"], SuffixCapable: true),
        new(AddressPartKind.Street, "пр-кт", ["проспект", "просп", "пр-кт", "пр-т", "пр"], SuffixCapable: true),
        new(AddressPartKind.Street, "пер.", ["переулок", "пер"], SuffixCapable: true),
        new(AddressPartKind.Street, "пр-д", ["проезд", "пр-д"], SuffixCapable: true),
        new(AddressPartKind.Street, "ш.", ["шоссе", "ш", "шосс"], SuffixCapable: true),
        new(AddressPartKind.Street, "наб.", ["набережная", "наб"], SuffixCapable: true),
        new(AddressPartKind.Street, "б-р", ["бульвар", "б-р", "бул"], SuffixCapable: true),
        new(AddressPartKind.Street, "пл.", ["площадь", "пл"], SuffixCapable: true),
        new(AddressPartKind.Street, "мкр.", ["микрорайон", "мкр", "мкр-н"], SuffixCapable: true),
        new(AddressPartKind.Street, "ал.", ["аллея", "ал"], SuffixCapable: true),
        new(AddressPartKind.Street, "туп.", ["тупик", "туп"], SuffixCapable: true),
        new(AddressPartKind.Street, "кв-л", ["квартал", "кв-л"], SuffixCapable: true),
        new(AddressPartKind.Street, "линия", ["линия", "лн"], SuffixCapable: true),
        new(AddressPartKind.Street, "тракт", ["тракт"], SuffixCapable: true),
        new(AddressPartKind.Street, "тер.", ["территория", "тер"], SuffixCapable: true),
        new(AddressPartKind.Street, "спуск", ["спуск", "с-к"], SuffixCapable: true),
        new(AddressPartKind.Street, "подъём", ["подъём", "подъем"], SuffixCapable: true),
        new(AddressPartKind.Street, "взвоз", ["взвоз", "взв"], SuffixCapable: true),
        new(AddressPartKind.Street, "въезд", ["въезд", "взд"], SuffixCapable: true),
        new(AddressPartKind.Street, "дорога", ["дорога", "дор"], SuffixCapable: true),
        new(AddressPartKind.Street, "заезд", ["заезд", "ззд"], SuffixCapable: true),
        new(AddressPartKind.Street, "км", ["километр", "км"], SuffixCapable: true),
        new(AddressPartKind.Street, "кольцо", ["кольцо", "к-цо"], SuffixCapable: true),
        new(AddressPartKind.Street, "коса", ["коса"], SuffixCapable: true),
        new(AddressPartKind.Street, "магистраль", ["магистраль", "мгстр"], SuffixCapable: true),
        new(AddressPartKind.Street, "переезд", ["переезд", "пер-д"], SuffixCapable: true),
        new(AddressPartKind.Street, "площадка", ["площадка", "пл-ка"], SuffixCapable: true),
        new(AddressPartKind.Street, "просек", ["просек", "пр-к"], SuffixCapable: true),
        new(AddressPartKind.Street, "просека", ["просека", "пр-ка"], SuffixCapable: true),
        new(AddressPartKind.Street, "проселок", ["проселок", "пр-лок"], SuffixCapable: true),
        new(AddressPartKind.Street, "проулок", ["проулок", "проул"], SuffixCapable: true),
        new(AddressPartKind.Street, "ряд", ["ряд", "ряды"], SuffixCapable: true),
        new(AddressPartKind.Street, "сквер", ["сквер", "с-р"], SuffixCapable: true),
        new(AddressPartKind.Street, "съезд", ["съезд", "сзд"], SuffixCapable: true),

        // Элементы планировочной структуры, встречающиеся как часть адреса
        new(AddressPartKind.Street, "берег", ["берег", "б-г"], SuffixCapable: true),
        new(AddressPartKind.Street, "вал", ["вал"], SuffixCapable: true),
        new(AddressPartKind.Street, "зона", ["зона"], SuffixCapable: true),
        new(AddressPartKind.Street, "остров", ["остров", "ост-в"], SuffixCapable: true),
        new(AddressPartKind.Street, "парк", ["парк"], SuffixCapable: true),
        new(AddressPartKind.Street, "сад", ["сад"], SuffixCapable: true),
        new(AddressPartKind.Street, "усадьба", ["усадьба", "ус"], SuffixCapable: true),

        // Дома и владения
        new(AddressPartKind.House, "д.", ["дом"]),
        new(AddressPartKind.House, "д.", ["д"], AutoHouseOrVillage: true),
        new(AddressPartKind.House, "влд.", ["владение", "влд", "вл"]),
        new(AddressPartKind.House, "двлд.", ["домовладение", "двлд"]),
        new(AddressPartKind.House, "уч.", ["участок", "уч"]),
        new(AddressPartKind.House, "з/у", ["земельный участок", "з/у"]),
        new(AddressPartKind.House, "зд.", ["здание", "зд"]),
        new(AddressPartKind.House, "гар.", ["гараж", "гар", "г-ж"]),
        new(AddressPartKind.House, "м/м", ["машино-место", "машиноместо", "м/м"]),
        new(
            AddressPartKind.House,
            "ОНС",
            ["объект незавершённого строительства", "объект незавершенного строительства", "онс"]),

        // Корпуса, строения, литеры
        new(AddressPartKind.Building, "корп.", ["корпус", "корп", "к"]),
        new(AddressPartKind.Building, "стр.", ["строение", "стр"]),
        new(AddressPartKind.Building, "соор.", ["сооружение", "соор"]),
        new(AddressPartKind.Building, "лит.", ["литера", "лит"]),
        new(AddressPartKind.Building, "шахта", ["шахта"]),

        // Квартиры и помещения
        new(AddressPartKind.Apartment, "кв.", ["квартира", "кв"]),
        new(AddressPartKind.Apartment, "комн.", ["комната", "комн", "ком"]),
        new(AddressPartKind.Apartment, "оф.", ["офис", "оф"]),
        new(AddressPartKind.Apartment, "помещ.", ["помещение", "помещ", "пом"]),
        new(AddressPartKind.Apartment, "каб.", ["кабинет", "каб"]),
        new(AddressPartKind.Apartment, "пав.", ["павильон", "пав"]),
        new(AddressPartKind.Apartment, "подв.", ["подвал", "подв"]),
        new(AddressPartKind.Apartment, "кот.", ["котельная", "кот"]),
        new(AddressPartKind.Apartment, "п-б", ["погреб", "п-б"]),
        new(AddressPartKind.Apartment, "скл.", ["склад", "скл"]),
        new(AddressPartKind.Apartment, "торг.зал", ["торговый зал", "торг.зал"]),
        new(AddressPartKind.Apartment, "цех", ["цех"]),
        new(AddressPartKind.Apartment, "раб.уч.", ["рабочий участок", "раб.уч"]),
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
