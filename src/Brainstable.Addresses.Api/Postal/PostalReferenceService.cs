using System.Globalization;
using Brainstable.Addresses.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Brainstable.Addresses.Postal;

/// <summary>SQLite-хранилище справочника Почты России и его обновление.</summary>
internal sealed class PostalReferenceService : IPostalReferenceService, IDisposable
{
    private readonly IPostalReferenceImporter _importer;
    private readonly PostalReferenceOptions _options;
    private readonly ILogger<PostalReferenceService> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly string _databasePath;
    private readonly string _connectionString;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _initialized;

    public PostalReferenceService(
        IPostalReferenceImporter importer,
        IOptions<PostalReferenceOptions> options,
        ILogger<PostalReferenceService> logger,
        TimeProvider timeProvider,
        IHostEnvironment environment)
    {
        _importer = importer;
        _options = options.Value;
        _logger = logger;
        _timeProvider = timeProvider;
        _databasePath = Path.IsPathRooted(_options.DatabasePath)
            ? _options.DatabasePath
            : Path.Combine(environment.ContentRootPath, _options.DatabasePath);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
        }.ToString();
    }

    public async Task<PostalCodeLookupResponse> LookupAsync(
        string index,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await EnsureInitializedAsync(cancellationToken);
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT postal_index, ops_name, ops_type, ops_subm, region, autonom, area,
                       city, city1, act_date, index_old
                FROM postal_offices
                WHERE postal_index = $index
                ORDER BY id;
                """;
            command.Parameters.AddWithValue("$index", index);

            var offices = new List<PostalOffice>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                offices.Add(new PostalOffice
                {
                    Index = reader.GetString(0),
                    OpsName = NullIfDbNull(reader, 1),
                    OpsType = NullIfDbNull(reader, 2),
                    OpsSubm = NullIfDbNull(reader, 3),
                    Region = NullIfDbNull(reader, 4),
                    Autonom = NullIfDbNull(reader, 5),
                    Area = NullIfDbNull(reader, 6),
                    City = NullIfDbNull(reader, 7),
                    City1 = NullIfDbNull(reader, 8),
                    ActDate = NullIfDbNull(reader, 9),
                    IndexOld = NullIfDbNull(reader, 10),
                });
            }

            var meta = await ReadMetaAsync(connection, cancellationToken);
            var referenceUpdatedAt = ParseTimestamp(meta.GetValueOrDefault("last_success_at"));
            if (referenceUpdatedAt is null &&
                string.Equals(
                    meta.GetValueOrDefault("last_refresh_succeeded"),
                    "true",
                    StringComparison.Ordinal))
            {
                referenceUpdatedAt = ParseTimestamp(meta.GetValueOrDefault("last_refresh_at"));
            }

            return new PostalCodeLookupResponse
            {
                Index = index,
                Offices = offices,
                ReferenceUpdatedAt = referenceUpdatedAt,
            };
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<PostalReferenceStatusResponse> GetStatusAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await EnsureInitializedAsync(cancellationToken);
            return await ReadStatusAsync(cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<PostalReferenceStatusResponse> RefreshAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await EnsureInitializedAsync(cancellationToken);
            if (!_options.Enabled)
            {
                return await ReadStatusAsync(cancellationToken);
            }

            var refreshedAt = _timeProvider.GetUtcNow();
            try
            {
                var snapshot = await _importer.DownloadAsync(cancellationToken);
                await using var connection = new SqliteConnection(_connectionString);
                await connection.OpenAsync(cancellationToken);
                using var transaction = connection.BeginTransaction();
                await using (var delete = connection.CreateCommand())
                {
                    delete.Transaction = transaction;
                    delete.CommandText = "DELETE FROM postal_offices;";
                    await delete.ExecuteNonQueryAsync(cancellationToken);
                }

                await InsertAllAsync(connection, transaction, snapshot.Offices, cancellationToken);
                await SetMetaAsync(
                    connection,
                    transaction,
                    "last_refresh_at",
                    refreshedAt.ToString("O", CultureInfo.InvariantCulture),
                    cancellationToken);
                await SetMetaAsync(connection, transaction, "last_refresh_succeeded", "true", cancellationToken);
                await SetMetaAsync(
                    connection,
                    transaction,
                    "last_success_at",
                    refreshedAt.ToString("O", CultureInfo.InvariantCulture),
                    cancellationToken);
                await SetMetaAsync(connection, transaction, "last_refresh_error", string.Empty, cancellationToken);
                await SetMetaAsync(
                    connection,
                    transaction,
                    "record_count",
                    snapshot.Offices.Count.ToString(CultureInfo.InvariantCulture),
                    cancellationToken);
                await SetMetaAsync(
                    connection,
                    transaction,
                    "source_url",
                    snapshot.SourceUrl.ToString(),
                    cancellationToken);
                transaction.Commit();

                return new PostalReferenceStatusResponse
                {
                    Enabled = true,
                    RecordCount = snapshot.Offices.Count,
                    LastRefreshAt = refreshedAt,
                    LastRefreshSucceeded = true,
                    LastRefreshError = null,
                    SourceUrl = snapshot.SourceUrl.ToString(),
                    RefreshIntervalMinutes = _options.RefreshIntervalMinutes,
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Не удалось обновить справочник Почты России.");
                await WriteFailureAsync(refreshedAt, exception.Message, cancellationToken);
                return await ReadStatusAsync(cancellationToken);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task WriteFailureAsync(
        DateTimeOffset refreshedAt,
        string error,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        using var transaction = connection.BeginTransaction();
        await SetMetaAsync(
            connection,
            transaction,
            "last_refresh_at",
            refreshedAt.ToString("O", CultureInfo.InvariantCulture),
            cancellationToken);
        await SetMetaAsync(connection, transaction, "last_refresh_succeeded", "false", cancellationToken);
        await SetMetaAsync(connection, transaction, "last_refresh_error", error, cancellationToken);
        transaction.Commit();
    }

    private async Task<PostalReferenceStatusResponse> ReadStatusAsync(CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        var meta = await ReadMetaAsync(connection, cancellationToken);
        int recordCount;
        await using (var countCommand = connection.CreateCommand())
        {
            countCommand.CommandText = "SELECT COUNT(*) FROM postal_offices;";
            recordCount = Convert.ToInt32(
                await countCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
        }

        bool? succeeded = null;
        if (meta.TryGetValue("last_refresh_succeeded", out var succeededValue) &&
            bool.TryParse(succeededValue, out var parsedSucceeded))
        {
            succeeded = parsedSucceeded;
        }

        return new PostalReferenceStatusResponse
        {
            Enabled = _options.Enabled,
            RecordCount = recordCount,
            LastRefreshAt = ParseTimestamp(meta.GetValueOrDefault("last_refresh_at")),
            LastRefreshSucceeded = succeeded,
            LastRefreshError = NullIfEmpty(meta.GetValueOrDefault("last_refresh_error")),
            SourceUrl = NullIfEmpty(meta.GetValueOrDefault("source_url")),
            RefreshIntervalMinutes = _options.RefreshIntervalMinutes,
        };
    }

    private static async Task<Dictionary<string, string>> ReadMetaAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        var meta = new Dictionary<string, string>(StringComparer.Ordinal);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT key, value FROM postal_meta;";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            meta[reader.GetString(0)] = reader.GetString(1);
        }

        return meta;
    }

    private static async Task InsertAllAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        IReadOnlyList<PostalOffice> offices,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO postal_offices (
                postal_index, ops_name, ops_type, ops_subm, region, autonom, area,
                city, city1, act_date, index_old
            )
            VALUES (
                $index, $opsName, $opsType, $opsSubm, $region, $autonom, $area,
                $city, $city1, $actDate, $indexOld
            );
            """;
        var indexParameter = command.Parameters.Add("$index", SqliteType.Text);
        var opsNameParameter = command.Parameters.Add("$opsName", SqliteType.Text);
        var opsTypeParameter = command.Parameters.Add("$opsType", SqliteType.Text);
        var opsSubmParameter = command.Parameters.Add("$opsSubm", SqliteType.Text);
        var regionParameter = command.Parameters.Add("$region", SqliteType.Text);
        var autonomParameter = command.Parameters.Add("$autonom", SqliteType.Text);
        var areaParameter = command.Parameters.Add("$area", SqliteType.Text);
        var cityParameter = command.Parameters.Add("$city", SqliteType.Text);
        var city1Parameter = command.Parameters.Add("$city1", SqliteType.Text);
        var actDateParameter = command.Parameters.Add("$actDate", SqliteType.Text);
        var indexOldParameter = command.Parameters.Add("$indexOld", SqliteType.Text);

        foreach (var office in offices)
        {
            indexParameter.Value = office.Index;
            opsNameParameter.Value = DbValue(office.OpsName);
            opsTypeParameter.Value = DbValue(office.OpsType);
            opsSubmParameter.Value = DbValue(office.OpsSubm);
            regionParameter.Value = DbValue(office.Region);
            autonomParameter.Value = DbValue(office.Autonom);
            areaParameter.Value = DbValue(office.Area);
            cityParameter.Value = DbValue(office.City);
            city1Parameter.Value = DbValue(office.City1);
            actDateParameter.Value = DbValue(office.ActDate);
            indexOldParameter.Value = DbValue(office.IndexOld);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static async Task SetMetaAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string key,
        string value,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO postal_meta (key, value)
            VALUES ($key, $value)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value;
            """;
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$value", value);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        if (_initialized)
        {
            return;
        }

        var directory = Path.GetDirectoryName(_databasePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            PRAGMA journal_mode = WAL;
            PRAGMA busy_timeout = 5000;
            CREATE TABLE IF NOT EXISTS postal_offices (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                postal_index TEXT NOT NULL,
                ops_name TEXT NULL,
                ops_type TEXT NULL,
                ops_subm TEXT NULL,
                region TEXT NULL,
                autonom TEXT NULL,
                area TEXT NULL,
                city TEXT NULL,
                city1 TEXT NULL,
                act_date TEXT NULL,
                index_old TEXT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_postal_offices_index ON postal_offices(postal_index);
            CREATE TABLE IF NOT EXISTS postal_meta (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
        _initialized = true;
    }

    private static string? NullIfDbNull(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static object DbValue(string? value) => (object?)value ?? DBNull.Value;

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;

    private static DateTimeOffset? ParseTimestamp(string? value) =>
        DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out var timestamp)
            ? timestamp
            : null;

    public void Dispose() => _gate.Dispose();
}
