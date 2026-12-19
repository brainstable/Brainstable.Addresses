using System.Text;
using System.Text.RegularExpressions;

namespace Brainstable.Addresses.Normalization;

internal static class TextNormalizer
{
    private static readonly char[] EdgePunctuation =
        [' ', '\t', '\r', '\n', ',', ';', '.', '"', '\'', '«', '»', '“', '”', '„', '`'];

    private static readonly HashSet<string> LowercaseParticles = new(StringComparer.OrdinalIgnoreCase)
    {
        "на", "в", "во", "и", "с", "со", "к", "ко", "по", "за", "под", "над", "о", "об", "от",
        "до", "из", "у", "при", "про", "для", "без", "между", "перед", "через", "имени", "им",
        "лет", "года", "год", "реки", "озера", "ручья", "посёлка", "поселка", "деревни", "села",
        "улицы", "проспекта", "переулка", "проезда", "бульвара", "площади", "набережной",
    };

    private static readonly Regex WhitespaceRegex =
        new(@"\s+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex SpaceBeforeCommaRegex =
        new(@"\s*,\s*", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex SpaceBeforeDotRegex =
        new(@"\s+\.", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex SpaceAroundSlashRegex =
        new(@"\s*/\s*", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex SpaceAroundHyphenRegex =
        new(@"\s*-\s*", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex PostalPlainRegex =
        new(@"^\d{6}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex PostalWordRegex = new(
        @"^(?:почтовый\s+)?индекс\s*[:\-]?\s*(?<code>\d{6})$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex CountryRegex = new(
        @"^(?:россия|рф|российская\s+федерация)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex LeadingCountryRegex = new(
        @"^(?:россия|рф|российская\s+федерация)(?:\s*[,;]\s*|\s+)(?<rest>.+)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex HouseNumberRegex = new(
        @"^(?:№\s*)?\d[\p{L}\p{N}/\-]*(?:\s+[\p{L}])?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex TrailingHouseRegex = new(
        @"^(?<rest>.+?)\s+(?<number>№?\s*\d[\p{L}\p{N}/\-]*(?:\s+[\p{L}])?)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex ExtraPrefixRegex = new(
        @"^(?:этаж|подъезд|секция|блок|вход|лестничная|лестничный|номер)(?:\s|$|:|\.)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex CodeLikeFragmentRegex = new(
        @"^[\p{L}]{1,4}-\d+(?:[-/]\d+)?[\p{L}]?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex NumberWithLetterRegex = new(
        @"^(?<number>\d[\d/\-]*)\s+(?<letter>[\p{L}])$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string CleanRaw(string value)
    {
        var normalized = NormalizeSymbols(value);
        normalized = WhitespaceRegex.Replace(normalized, " ");
        normalized = SpaceBeforeCommaRegex.Replace(normalized, ", ");
        normalized = SpaceBeforeDotRegex.Replace(normalized, ".");
        return normalized.Trim().Trim(',').Trim();
    }

    public static string CleanFragment(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = NormalizeSymbols(value);
        normalized = WhitespaceRegex.Replace(normalized, " ").Trim();
        return normalized.Trim(EdgePunctuation);
    }

    public static string CollapseWhitespace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? string.Empty : WhitespaceRegex.Replace(value.Trim(), " ");

    public static bool TryParsePostalCode(string value, out string postalCode)
    {
        var text = CleanFragment(value);
        if (PostalPlainRegex.IsMatch(text))
        {
            postalCode = text;
            return true;
        }

        var match = PostalWordRegex.Match(text);
        postalCode = match.Success ? match.Groups["code"].Value : string.Empty;
        return match.Success;
    }

    public static bool IsPostalCode(string value) => TryParsePostalCode(value, out _);

    public static bool IsCountry(string value) => CountryRegex.IsMatch(CleanFragment(value));

    public static string? StripLeadingCountry(string value)
    {
        var match = LeadingCountryRegex.Match(CleanFragment(value));
        return match.Success ? CleanFragment(match.Groups["rest"].Value) : null;
    }

    public static bool LooksLikeHouseNumber(string value)
    {
        var text = CleanFragment(value);
        return text.Length > 0 && HouseNumberRegex.IsMatch(text);
    }

    public static bool TrySplitTrailingHouseNumber(string value, out string rest, out string number)
    {
        rest = string.Empty;
        number = string.Empty;

        var text = CleanFragment(value);
        var match = TrailingHouseRegex.Match(text);
        if (!match.Success)
        {
            return false;
        }

        var candidateRest = CleanFragment(match.Groups["rest"].Value);
        var candidateNumber = CleanFragment(match.Groups["number"].Value);
        if (candidateRest.Length == 0 ||
            !candidateRest.Any(char.IsLetter) ||
            !LooksLikeHouseNumber(candidateNumber))
        {
            return false;
        }

        rest = candidateRest;
        number = candidateNumber;
        return true;
    }

    public static bool IsLikelyExtra(string value) => ExtraPrefixRegex.IsMatch(CleanFragment(value));

    /// <summary>Похожий на код фрагмент вроде «И-110»: без явного типа это не улица и не город.</summary>
    public static bool LooksLikeCodeFragment(string value)
    {
        var text = CleanFragment(value);
        return text.Length > 0 && CodeLikeFragmentRegex.IsMatch(text);
    }

    public static string FixNameCasing(string value)
    {
        var name = CollapseWhitespace(value);
        if (name.Length == 0)
        {
            return name;
        }

        var letters = name.Where(char.IsLetter).ToArray();
        if (letters.Length == 0)
        {
            return name;
        }

        var allLower = letters.All(char.IsLower);
        var allUpper = letters.All(char.IsUpper);
        if (!allLower && !allUpper)
        {
            return name;
        }

        var words = name.Split(' ');
        var wordIndex = 0;

        for (var i = 0; i < words.Length; i++)
        {
            if (words[i].Length == 0)
            {
                continue;
            }

            var hyphenParts = words[i].Split('-');
            for (var partIndex = 0; partIndex < hyphenParts.Length; partIndex++)
            {
                var part = hyphenParts[partIndex];
                var core = part.Trim(EdgePunctuation);
                var isParticle =
                    LowercaseParticles.Contains(core) &&
                    (wordIndex > 0 || partIndex > 0);

                hyphenParts[partIndex] = isParticle
                    ? part.ToLowerInvariant()
                    : TitleCasePart(part);
            }

            words[i] = string.Join('-', hyphenParts);
            wordIndex++;
        }

        return string.Join(' ', words);
    }

    public static string NormalizeNumber(string value)
    {
        var text = CleanFragment(value);
        text = Regex.Replace(text, @"^№\s*", string.Empty, RegexOptions.CultureInvariant);
        text = SpaceAroundSlashRegex.Replace(text, "/");
        text = SpaceAroundHyphenRegex.Replace(text, "-");

        var match = NumberWithLetterRegex.Match(text);
        if (match.Success)
        {
            text = match.Groups["number"].Value + match.Groups["letter"].Value;
        }

        text = text.ToUpperInvariant();
        var builder = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            builder.Append(character switch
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
            });
        }

        return builder.ToString();
    }

    private static string NormalizeSymbols(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormKC);
        var builder = new StringBuilder(normalized.Length);

        foreach (var character in normalized)
        {
            // Звёздочки — служебный мусор из внешних выгрузок, в адресе они не значимы.
            if (character is '\u00AD' or '\u200B' or '\uFEFF' or '*')
            {
                continue;
            }

            if (char.IsWhiteSpace(character))
            {
                builder.Append(' ');
            }
            else if (character is >= '\u2010' and <= '\u2015' || character is '\u2212' or '\u2043')
            {
                builder.Append('-');
            }
            else if (character == ';')
            {
                builder.Append(',');
            }
            else
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }

    private static string TitleCasePart(string part)
    {
        var characters = part.ToCharArray();
        var firstLetter = true;

        for (var i = 0; i < characters.Length; i++)
        {
            if (!char.IsLetter(characters[i]))
            {
                continue;
            }

            characters[i] = firstLetter
                ? char.ToUpperInvariant(characters[i])
                : char.ToLowerInvariant(characters[i]);
            firstLetter = false;
        }

        return new string(characters);
    }
}
