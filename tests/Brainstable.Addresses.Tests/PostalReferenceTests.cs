using System.Buffers.Binary;
using System.Text;
using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Postal;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Brainstable.Addresses.Tests;

public sealed class PostalReferenceTests : IDisposable
{
    private static readonly (string Name, int Length)[] DbfSchema =
    [
        ("INDEX", 6),
        ("OPSNAME", 60),
        ("OPSTYPE", 50),
        ("OPSSUBM", 6),
        ("REGION", 60),
        ("AUTONOM", 60),
        ("AREA", 60),
        ("CITY", 60),
        ("CITY_1", 60),
        ("ACTDATE", 8),
        ("INDEXOLD", 6),
    ];

    private readonly string _dataDirectory = Path.Combine(
        AppContext.BaseDirectory,
        "test-data",
        Guid.NewGuid().ToString("N"));

    public PostalReferenceTests()
    {
        Directory.CreateDirectory(_dataDirectory);
    }

    [Fact]
    public void Dbf_parser_reads_cp866_fields_dates_and_skips_deleted_records()
    {
        var rows = new[]
        {
            Row(
                ("INDEX", "125009"),
                ("OPSNAME", "МОСКВА 9"),
                ("OPSTYPE", "О"),
                ("OPSSUBM", "125950"),
                ("REGION", "МОСКВА"),
                ("ACTDATE", "20020404")),
            Row(("INDEX", "125010"), ("OPSNAME", "УДАЛЁННАЯ ЗАПИСЬ")),
            Row(
                ("INDEX", "397150"),
                ("OPSNAME", "БОРИСОГЛЕБСК"),
                ("OPSTYPE", "О"),
                ("REGION", "ВОРОНЕЖСКАЯ ОБЛАСТЬ"),
                ("CITY", "БОРИСОГЛЕБСК"),
                ("CITY_1", "ГОРОДСКОЕ ПОСЕЛЕНИЕ"),
                ("ACTDATE", "20100101"),
                ("INDEXOLD", "397149")),
        };

        var offices = PostalDbfParser.Parse(BuildDbf(rows, deletedRowIndex: 1));

        Assert.Equal(2, offices.Count);
        var moscow = offices[0];
        Assert.Equal("125009", moscow.Index);
        Assert.Equal("МОСКВА 9", moscow.OpsName);
        Assert.Equal("О", moscow.OpsType);
        Assert.Equal("125950", moscow.OpsSubm);
        Assert.Equal("МОСКВА", moscow.Region);
        Assert.Equal("2002-04-04", moscow.ActDate);
        Assert.Null(moscow.Autonom);
        Assert.Null(moscow.Area);
        Assert.Null(moscow.City);
        Assert.Null(moscow.IndexOld);

        var borisoglebsk = offices[1];
        Assert.Equal("397150", borisoglebsk.Index);
        Assert.Equal("БОРИСОГЛЕБСК", borisoglebsk.OpsName);
        Assert.Equal("ВОРОНЕЖСКАЯ ОБЛАСТЬ", borisoglebsk.Region);
        Assert.Equal("БОРИСОГЛЕБСК", borisoglebsk.City);
        Assert.Equal("ГОРОДСКОЕ ПОСЕЛЕНИЕ", borisoglebsk.City1);
        Assert.Equal("2010-01-01", borisoglebsk.ActDate);
        Assert.Equal("397149", borisoglebsk.IndexOld);
    }

    [Theory]
    [MemberData(nameof(InvalidDbf))]
    public void Dbf_parser_rejects_invalid_data(byte[] data)
    {
        Assert.Throws<InvalidDataException>(() => PostalDbfParser.Parse(data));
    }

    public static IEnumerable<object[]> InvalidDbf()
    {
        yield return new object[] { Array.Empty<byte>() };
        yield return new object[] { new byte[32] };

        var withoutIndex = BuildDbf(
            [Row(("INDEX", "125009"))],
            schemaOverride: ["OPSNAME"]);
        yield return new object[] { withoutIndex };
    }

    [Fact]
    public async Task Refresh_imports_reference_and_lookup_returns_matching_postal_objects()
    {
        var importer = new StubPostalReferenceImporter
        {
            Handler = _ => Task.FromResult(Snapshot(
                ("125009", "МОСКВА 9", "О", "МОСКВА", "МОСКВА", null, "20020404", null),
                ("125009", "МОСКВА 9 (ДОПОЛНИТЕЛЬНЫЙ)", "О", "МОСКВА", "МОСКВА", null, "20100101", null),
                ("397150", "БОРИСОГЛЕБСК", "О", "ВОРОНЕЖСКАЯ ОБЛАСТЬ", "БОРИСОГЛЕБСК", null, "20100101", "397149"))),
        };
        using var service = CreateService(importer);

        var initial = await service.GetStatusAsync(CancellationToken.None);
        Assert.True(initial.Enabled);
        Assert.Equal(0, initial.RecordCount);
        Assert.Null(initial.LastRefreshSucceeded);

        var refreshed = await service.RefreshAsync(CancellationToken.None);

        Assert.Equal(3, refreshed.RecordCount);
        Assert.True(refreshed.LastRefreshSucceeded);
        Assert.NotNull(refreshed.LastRefreshAt);
        Assert.Equal("https://www.pochta.ru/assets/P_Indx_test.zip", refreshed.SourceUrl);

        var lookup = await service.LookupAsync("125009", CancellationToken.None);
        Assert.Equal("125009", lookup.Index);
        Assert.Equal(2, lookup.Offices.Count);
        Assert.Equal("МОСКВА 9", lookup.Offices[0].OpsName);
        Assert.Equal("МОСКВА 9 (ДОПОЛНИТЕЛЬНЫЙ)", lookup.Offices[1].OpsName);
        Assert.Equal("О", lookup.Offices[0].OpsType);
        Assert.Equal("МОСКВА", lookup.Offices[0].Region);
        Assert.Equal("2002-04-04", lookup.Offices[0].ActDate);
        Assert.NotNull(lookup.ReferenceUpdatedAt);
        Assert.Empty((await service.LookupAsync("000000", CancellationToken.None)).Offices);
    }

    [Fact]
    public async Task Refresh_replaces_previous_snapshot_and_failure_keeps_existing_data()
    {
        var importer = new StubPostalReferenceImporter
        {
            Handler = _ => Task.FromResult(Snapshot(
                ("125009", "МОСКВА 9", "О", "МОСКВА", "МОСКВА", null, "20020404", null))),
        };
        using var service = CreateService(importer);
        await service.RefreshAsync(CancellationToken.None);

        importer.Handler = _ => Task.FromResult(Snapshot(
            ("101000", "МОСКВА", "О", "МОСКВА", "МОСКВА", null, "20110121", null)));
        var replaced = await service.RefreshAsync(CancellationToken.None);

        Assert.Equal(1, replaced.RecordCount);
        Assert.Empty((await service.LookupAsync("125009", CancellationToken.None)).Offices);
        var successfulLookup = await service.LookupAsync("101000", CancellationToken.None);
        Assert.Equal("МОСКВА", successfulLookup.Offices[0].OpsName);
        Assert.NotNull(successfulLookup.ReferenceUpdatedAt);

        importer.Handler = _ => throw new InvalidOperationException("Сервер Почты России недоступен.");
        var failed = await service.RefreshAsync(CancellationToken.None);

        Assert.False(failed.LastRefreshSucceeded);
        Assert.Contains("Сервер Почты России недоступен", failed.LastRefreshError);
        Assert.Equal(1, failed.RecordCount);
        var lookupAfterFailure = await service.LookupAsync("101000", CancellationToken.None);
        Assert.Equal("МОСКВА", lookupAfterFailure.Offices[0].OpsName);
        Assert.Equal(successfulLookup.ReferenceUpdatedAt, lookupAfterFailure.ReferenceUpdatedAt);
        Assert.Equal(3, importer.Calls);
    }

    [Fact]
    public async Task Disabled_reference_does_not_download_but_reports_status()
    {
        var importer = new StubPostalReferenceImporter();
        using var service = CreateService(importer, enabled: false);

        var status = await service.RefreshAsync(CancellationToken.None);

        Assert.False(status.Enabled);
        Assert.Equal(0, status.RecordCount);
        Assert.Equal(0, importer.Calls);
    }

    [Fact]
    public async Task Reference_is_persisted_between_service_instances()
    {
        var importer = new StubPostalReferenceImporter
        {
            Handler = _ => Task.FromResult(Snapshot(
                ("125009", "МОСКВА 9", "О", "МОСКВА", "МОСКВА", null, "20020404", null))),
        };
        using (var first = CreateService(importer))
        {
            await first.RefreshAsync(CancellationToken.None);
        }

        using var second = CreateService(importer);
        var lookup = await second.LookupAsync("125009", CancellationToken.None);

        Assert.Single(lookup.Offices);
        Assert.Equal("МОСКВА 9", lookup.Offices[0].OpsName);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dataDirectory, recursive: true);
        }
        catch (IOException)
        {
            // SQLite мог ещё не освободить временный файл.
        }
        catch (UnauthorizedAccessException)
        {
            // Очистка временного каталога не должна влиять на результат тестов.
        }
    }

    private PostalReferenceService CreateService(
        StubPostalReferenceImporter importer,
        bool enabled = true)
    {
        var options = new PostalReferenceOptions
        {
            Enabled = enabled,
            DatabasePath = Path.Combine(_dataDirectory, "postal-reference.db"),
            SourcePageUrl = "https://info.pochta.ru/support/database/ops",
            RefreshIntervalMinutes = 0,
            RefreshOnStartup = false,
        };

        return new PostalReferenceService(
            importer,
            Options.Create(options),
            NullLogger<PostalReferenceService>.Instance,
            TimeProvider.System,
            new TestHostEnvironment(_dataDirectory));
    }

    private static PostalReferenceSnapshot Snapshot(
        params (string Index, string Name, string Type, string Region, string City, string? Area, string ActDate, string? IndexOld)[] rows) =>
        new(
            new Uri("https://www.pochta.ru/assets/P_Indx_test.zip"),
            rows.Select(row => new PostalOffice
            {
                Index = row.Index,
                OpsName = row.Name,
                OpsType = row.Type,
                Region = row.Region,
                City = row.City,
                Area = row.Area,
                ActDate = row.ActDate.Length == 8
                    ? $"{row.ActDate[..4]}-{row.ActDate[4..6]}-{row.ActDate[6..]}"
                    : row.ActDate,
                IndexOld = row.IndexOld,
            }).ToList());

    private static Dictionary<string, string> Row(params (string Name, string Value)[] values) =>
        values.ToDictionary(value => value.Name, value => value.Value, StringComparer.Ordinal);

    private static byte[] BuildDbf(
        IReadOnlyList<Dictionary<string, string>> rows,
        int deletedRowIndex = -1,
        string[]? schemaOverride = null)
    {
        var schema = schemaOverride is null
            ? DbfSchema
            : DbfSchema.Where(field => schemaOverride.Contains(field.Name, StringComparer.Ordinal)).ToArray();
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var cp866 = Encoding.GetEncoding(866);
        var headerLength = 32 + schema.Length * 32 + 1;
        var recordLength = 1 + schema.Sum(field => field.Length);
        var data = new byte[headerLength + rows.Count * recordLength];
        data[0] = 0x03;
        data[1] = 26;
        data[2] = 12;
        data[3] = 20;
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4), rows.Count);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(8), (ushort)headerLength);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(10), (ushort)recordLength);

        for (var fieldIndex = 0; fieldIndex < schema.Length; fieldIndex++)
        {
            var descriptor = data.AsSpan(32 + fieldIndex * 32, 32);
            Encoding.ASCII.GetBytes(schema[fieldIndex].Name, descriptor);
            descriptor[11] = (byte)'C';
            descriptor[16] = (byte)schema[fieldIndex].Length;
        }

        data[32 + schema.Length * 32] = 0x0D;
        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            var recordStart = headerLength + rowIndex * recordLength;
            data[recordStart] = (byte)(rowIndex == deletedRowIndex ? '*' : ' ');
            var fieldStart = recordStart + 1;
            foreach (var field in schema)
            {
                var value = rows[rowIndex].GetValueOrDefault(field.Name) ?? string.Empty;
                var bytes = cp866.GetBytes(value);
                var copy = Math.Min(bytes.Length, field.Length);
                bytes.AsSpan(0, copy).CopyTo(data.AsSpan(fieldStart, copy));
                data.AsSpan(fieldStart + copy, field.Length - copy).Fill((byte)' ');
                fieldStart += field.Length;
            }
        }

        return data;
    }

    private sealed class TestHostEnvironment(string rootPath) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";

        public string ApplicationName { get; set; } = "Brainstable.Addresses.Tests";

        public string ContentRootPath { get; set; } = rootPath;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
