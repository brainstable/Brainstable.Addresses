using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Brainstable.Addresses.Contracts;

namespace Brainstable.Addresses.Postal;

/// <summary>Разбирает DBF-файл PIndx, публикуемый Почтой России.</summary>
internal static class PostalDbfParser
{
    private static readonly Encoding Cp866;

    static PostalDbfParser()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Cp866 = Encoding.GetEncoding(866);
    }

    public static IReadOnlyList<PostalOffice> Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length < 32)
        {
            throw new InvalidDataException("DBF-файл справочника Почты России слишком короткий.");
        }

        var headerLength = BinaryPrimitives.ReadUInt16LittleEndian(data[8..]);
        var recordLength = BinaryPrimitives.ReadUInt16LittleEndian(data[10..]);
        var recordCount = BinaryPrimitives.ReadInt32LittleEndian(data[4..]);
        if (headerLength < 32 ||
            recordLength < 1 ||
            recordCount < 0 ||
            (long)headerLength + (long)recordCount * recordLength > data.Length)
        {
            throw new InvalidDataException("Заголовок DBF-файла справочника Почты России некорректен.");
        }

        var fields = ReadFields(data, headerLength);
        if (!fields.TryGetValue("INDEX", out _))
        {
            throw new InvalidDataException("В DBF-файле справочника Почты России нет поля INDEX.");
        }

        var offices = new List<PostalOffice>(recordCount);
        for (var recordIndex = 0; recordIndex < recordCount; recordIndex++)
        {
            var recordStart = headerLength + recordIndex * recordLength;
            if (data[recordStart] == 0x2A)
            {
                continue;
            }

            var index = ReadField(data, recordStart, recordLength, fields, "INDEX");
            if (index.Length == 0)
            {
                continue;
            }

            offices.Add(new PostalOffice
            {
                Index = index,
                OpsName = NullIfEmpty(ReadField(data, recordStart, recordLength, fields, "OPSNAME")),
                OpsType = NullIfEmpty(ReadField(data, recordStart, recordLength, fields, "OPSTYPE")),
                OpsSubm = NullIfEmpty(ReadField(data, recordStart, recordLength, fields, "OPSSUBM")),
                Region = NullIfEmpty(ReadField(data, recordStart, recordLength, fields, "REGION")),
                Autonom = NullIfEmpty(ReadField(data, recordStart, recordLength, fields, "AUTONOM")),
                Area = NullIfEmpty(ReadField(data, recordStart, recordLength, fields, "AREA")),
                City = NullIfEmpty(ReadField(data, recordStart, recordLength, fields, "CITY")),
                City1 = NullIfEmpty(ReadField(data, recordStart, recordLength, fields, "CITY_1")),
                ActDate = NormalizeDate(ReadField(data, recordStart, recordLength, fields, "ACTDATE")),
                IndexOld = NullIfEmpty(ReadField(data, recordStart, recordLength, fields, "INDEXOLD")),
            });
        }

        return offices;
    }

    private static Dictionary<string, FieldDescriptor> ReadFields(
        ReadOnlySpan<byte> data,
        int headerLength)
    {
        var fields = new Dictionary<string, FieldDescriptor>(StringComparer.OrdinalIgnoreCase);
        var position = 32;
        var offset = 1; // Первый байт записи — признак удаления.

        while (position < headerLength && data[position] != 0x0D)
        {
            if (position + 32 > data.Length)
            {
                throw new InvalidDataException("Обрезан заголовок полей DBF-файла.");
            }

            var name = Encoding.ASCII.GetString(data.Slice(position, 11))
                .TrimEnd('\0')
                .Trim();
            var length = data[position + 16];
            if (name.Length > 0)
            {
                fields[name] = new FieldDescriptor(offset, length);
            }

            offset += length;
            position += 32;
        }

        if (position >= headerLength)
        {
            throw new InvalidDataException("В DBF-файле не найден конец описания полей.");
        }

        return fields;
    }

    private static string ReadField(
        ReadOnlySpan<byte> data,
        int recordStart,
        int recordLength,
        IReadOnlyDictionary<string, FieldDescriptor> fields,
        string name)
    {
        if (!fields.TryGetValue(name, out var field))
        {
            return string.Empty;
        }

        if (field.Offset + field.Length > recordLength ||
            recordStart + recordLength > data.Length)
        {
            throw new InvalidDataException("Обрезана запись DBF-файла.");
        }

        return Cp866.GetString(data.Slice(recordStart + field.Offset, field.Length))
            .Trim('\0', ' ')
            .Trim();
    }

    private static string? NullIfEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? NormalizeDate(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length == 8 &&
               DateOnly.TryParseExact(
                   trimmed,
                   "yyyyMMdd",
                   CultureInfo.InvariantCulture,
                   DateTimeStyles.None,
                   out var date)
            ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : trimmed;
    }

    private sealed record FieldDescriptor(int Offset, int Length);
}
