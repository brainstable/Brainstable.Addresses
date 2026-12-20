using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Brainstable.Addresses.Contracts;
using Brainstable.Addresses.Errors;
using Brainstable.Addresses.Fias;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Brainstable.Addresses.GarIndex;

/// <summary>
/// Локальный SQLite-индекс объектов ГАР, которые встречались в запросах.
/// Хранит снимок объекта и журнал изменений, обнаруженных при повторной проверке
/// через официальный API. Не является полной офлайн-копией ГАР.
/// </summary>
internal sealed class GarLocalIndex : IGarLocalIndex, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private static readonly string[] UpstreamFailureCodes =
    [
        "FIAS_BUSY",
        "FIAS_UNAVAILABLE",
        "FIAS_TIMEOUT",
    ];

    private readonly IFiasClient _fiasClient;
    private readonly GarIndexOptions _options;
    private readonly ILogger<GarLocalIndex> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly string _databasePath;
    private readonly string _connectionString;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _initialized;

    public GarLocalIndex(
        IFiasClient fiasClient,
        IOptions<GarIndexOptions> options,
        ILogger<GarLocalIndex> logger,
        TimeProvider timeProvider,
        IHostEnvironment environment)
    {
        _fiasClient = fiasClient;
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

    public Task UpsertAsync(
        GarAddressObject garObject,
        string source,
        CancellationToken cancellationToken) =>
        UpsertManyAsync([garObject], source, cancellationToken);

    public async Task UpsertManyAsync(
        IEnumerable<GarAddressObject> garObjects,
        string source,
        CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            return;
        }

        var items = garObjects
            .Where(item => item.ObjectGuid != Guid.Empty)
            .GroupBy(item => item.ObjectGuid)
            .Select(group => group.Last())
            .ToArray();
        if (items.Length == 0)
        {
            return;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            await EnsureInitializedAsync(cancellationToken);
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            using var transaction = connection.BeginTransaction();
            var now = _timeProvider.GetUtcNow();

            foreach (var item in items)
            {
                await UpsertCoreAsync(connection, transaction, item, source, now, cancellationToken);
            }

            transaction.Commit();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<GarAddressObject?> GetObjectAsync(
        Guid objectGuid,
        CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            return null;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            await EnsureInitializedAsync(cancellationToken);
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT payload_json FROM gar_objects WHERE object_guid = $guid;";
            command.Parameters.AddWithValue("$guid", objectGuid.ToString("D"));
            var payload = await command.ExecuteScalarAsync(cancellationToken) as string;
            return payload is null
                ? null
                : JsonSerializer.Deserialize<GarAddressObject>(payload, JsonOptions);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<GarIndexChangesResponse> GetChangesAsync(
        int limit,
        CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            return new GarIndexChangesResponse();
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            await EnsureInitializedAsync(cancellationToken);
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT id, object_guid, object_id, full_name, changed_at, change_type,
                       changed_fields, is_active, source
                FROM gar_changes
                ORDER BY id DESC
                LIMIT $limit;
                """;
            command.Parameters.AddWithValue("$limit", limit);

            var items = new List<GarIndexChange>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var changedFieldsJson = reader.GetString(6);
                items.Add(new GarIndexChange
                {
                    Id = reader.GetInt64(0),
                    ObjectGuid = Guid.Parse(reader.GetString(1)),
                    ObjectId = reader.GetInt64(2),
                    FullName = reader.IsDBNull(3) ? null : reader.GetString(3),
                    ChangedAt = DateTimeOffset.Parse(
                        reader.GetString(4),
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind),
                    ChangeType = Enum.TryParse<GarIndexChangeType>(
                        reader.GetString(5),
                        ignoreCase: true,
                        out var changeType)
                        ? changeType
                        : GarIndexChangeType.Updated,
                    ChangedFields = JsonSerializer.Deserialize<string[]>(changedFieldsJson, JsonOptions) ?? [],
                    IsActive = reader.GetBoolean(7),
                    Source = reader.GetString(8),
                });
            }

            return new GarIndexChangesResponse { Items = items };
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<GarIndexStatusResponse> GetStatusAsync(CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            return new GarIndexStatusResponse
            {
                Enabled = false,
                IndexedObjects = 0,
                ChangeCount = 0,
                RefreshIntervalMinutes = _options.RefreshIntervalMinutes,
            };
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            await EnsureInitializedAsync(cancellationToken);
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            int indexedObjects;
            int changeCount;
            await using (var countCommand = connection.CreateCommand())
            {
                countCommand.CommandText = """
                    SELECT (SELECT COUNT(*) FROM gar_objects),
                           (SELECT COUNT(*) FROM gar_changes);
                    """;
                await using var reader = await countCommand.ExecuteReaderAsync(cancellationToken);
                await reader.ReadAsync(cancellationToken);
                indexedObjects = reader.GetInt32(0);
                changeCount = reader.GetInt32(1);
            }

            var meta = new Dictionary<string, string>(StringComparer.Ordinal);
            await using (var metaCommand = connection.CreateCommand())
            {
                metaCommand.CommandText = "SELECT key, value FROM gar_index_meta;";
                await using var reader = await metaCommand.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    meta[reader.GetString(0)] = reader.GetString(1);
                }
            }

            DateTimeOffset? lastRefreshAt = null;
            if (meta.TryGetValue("last_refresh_at", out var lastRefreshValue) &&
                DateTimeOffset.TryParse(
                    lastRefreshValue,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out var parsedRefreshAt))
            {
                lastRefreshAt = parsedRefreshAt;
            }

            bool? lastRefreshSucceeded = null;
            if (meta.TryGetValue("last_refresh_succeeded", out var succeededValue) &&
                bool.TryParse(succeededValue, out var parsedSucceeded))
            {
                lastRefreshSucceeded = parsedSucceeded;
            }

            var lastRefreshError = meta.TryGetValue("last_refresh_error", out var errorValue) &&
                                   !string.IsNullOrWhiteSpace(errorValue)
                ? errorValue
                : null;

            return new GarIndexStatusResponse
            {
                Enabled = true,
                IndexedObjects = indexedObjects,
                ChangeCount = changeCount,
                LastRefreshAt = lastRefreshAt,
                LastRefreshSucceeded = lastRefreshSucceeded,
                LastRefreshError = lastRefreshError,
                RefreshIntervalMinutes = _options.RefreshIntervalMinutes,
            };
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<GarIndexRefreshResponse> RefreshAsync(CancellationToken cancellationToken)
    {
        var refreshedAt = _timeProvider.GetUtcNow();
        if (!_options.Enabled)
        {
            return new GarIndexRefreshResponse
            {
                RefreshedAt = refreshedAt,
                Checked = 0,
                Updated = 0,
                Archived = 0,
                Reactivated = 0,
                Unchanged = 0,
                Failed = 0,
            };
        }

        var guids = await GetGuidsForRefreshAsync(cancellationToken);
        var refreshedObjects = new List<GarAddressObject>();
        var failed = 0;
        string? lastError = null;

        foreach (var guid in guids)
        {
            try
            {
                var items = await _fiasClient.GetAddressItemsByGuidAsync(guid, cancellationToken);
                var item = items.FirstOrDefault(candidate => candidate.ObjectGuid == guid);
                var mapped = item is null ? null : FiasObjectMapper.MapOrNull(item);
                if (mapped is null)
                {
                    failed++;
                    lastError = $"API ФИАС не вернул объект {guid:D}.";
                    continue;
                }

                refreshedObjects.Add(mapped);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (ApiException exception)
            {
                failed++;
                lastError = exception.Message;
                _logger.LogWarning(exception, "Не удалось обновить объект ГАР {ObjectGuid}.", guid);
                if (UpstreamFailureCodes.Contains(exception.Code, StringComparer.Ordinal))
                {
                    break;
                }
            }
        }

        var refreshedAtAfterCalls = _timeProvider.GetUtcNow();
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await EnsureInitializedAsync(cancellationToken);
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            using var transaction = connection.BeginTransaction();
            var stats = new UpsertStatistics();

            foreach (var garObject in refreshedObjects)
            {
                var outcome = await UpsertCoreAsync(
                    connection,
                    transaction,
                    garObject,
                    "refresh",
                    refreshedAtAfterCalls,
                    cancellationToken);
                stats.Add(outcome);
            }

            await SetMetaAsync(
                connection,
                transaction,
                "last_refresh_at",
                refreshedAtAfterCalls.ToString("O", CultureInfo.InvariantCulture),
                cancellationToken);
            await SetMetaAsync(
                connection,
                transaction,
                "last_refresh_succeeded",
                (failed == 0).ToString(CultureInfo.InvariantCulture),
                cancellationToken);
            await SetMetaAsync(
                connection,
                transaction,
                "last_refresh_error",
                lastError ?? string.Empty,
                cancellationToken);
            transaction.Commit();

            return new GarIndexRefreshResponse
            {
                RefreshedAt = refreshedAtAfterCalls,
                Checked = guids.Count,
                Updated = stats.Updated,
                Archived = stats.Archived,
                Reactivated = stats.Reactivated,
                Unchanged = stats.Unchanged,
                Failed = failed,
                Error = lastError,
            };
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<List<Guid>> GetGuidsForRefreshAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await EnsureInitializedAsync(cancellationToken);
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT object_guid
                FROM gar_objects
                ORDER BY last_synced_at ASC, object_guid ASC
                LIMIT $limit;
                """;
            command.Parameters.AddWithValue("$limit", _options.MaxObjectsPerRefresh);

            var guids = new List<Guid>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                guids.Add(Guid.Parse(reader.GetString(0)));
            }

            return guids;
        }
        finally
        {
            _gate.Release();
        }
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
            CREATE TABLE IF NOT EXISTS gar_objects (
                object_guid TEXT PRIMARY KEY,
                object_id INTEGER NOT NULL,
                full_name TEXT NULL,
                payload_json TEXT NOT NULL,
                is_active INTEGER NOT NULL,
                first_seen_at TEXT NOT NULL,
                last_seen_at TEXT NOT NULL,
                last_synced_at TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS gar_changes (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                object_guid TEXT NOT NULL,
                object_id INTEGER NOT NULL,
                full_name TEXT NULL,
                changed_at TEXT NOT NULL,
                change_type TEXT NOT NULL,
                changed_fields TEXT NOT NULL,
                previous_payload_json TEXT NULL,
                current_payload_json TEXT NOT NULL,
                is_active INTEGER NOT NULL,
                source TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_gar_changes_object_guid ON gar_changes(object_guid);
            CREATE TABLE IF NOT EXISTS gar_index_meta (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
        _initialized = true;
    }

    private async Task<UpsertOutcome> UpsertCoreAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        GarAddressObject garObject,
        string source,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Serialize(garObject, JsonOptions);
        var timestamp = now.ToString("O", CultureInfo.InvariantCulture);
        string? previousPayload = null;
        var previousIsActive = false;

        await using (var select = connection.CreateCommand())
        {
            select.Transaction = transaction;
            select.CommandText = "SELECT payload_json, is_active FROM gar_objects WHERE object_guid = $guid;";
            select.Parameters.AddWithValue("$guid", garObject.ObjectGuid.ToString("D"));
            await using var reader = await select.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                previousPayload = reader.GetString(0);
                previousIsActive = reader.GetBoolean(1);
            }
        }

        if (previousPayload is null)
        {
            await WriteObjectAsync(connection, transaction, garObject, payload, timestamp, cancellationToken);
            await InsertChangeAsync(
                connection,
                transaction,
                garObject,
                timestamp,
                GarIndexChangeType.Discovered,
                ["object"],
                null,
                payload,
                source,
                cancellationToken);
            return UpsertOutcome.Discovered;
        }

        if (string.Equals(previousPayload, payload, StringComparison.Ordinal))
        {
            await TouchObjectAsync(connection, transaction, garObject.ObjectGuid, timestamp, cancellationToken);
            return UpsertOutcome.Unchanged;
        }

        var changeType = previousIsActive == garObject.IsActive
            ? GarIndexChangeType.Updated
            : previousIsActive
                ? GarIndexChangeType.Archived
                : GarIndexChangeType.Reactivated;
        var changedFields = FindChangedFields(previousPayload, payload);

        await WriteObjectAsync(connection, transaction, garObject, payload, timestamp, cancellationToken);
        await InsertChangeAsync(
            connection,
            transaction,
            garObject,
            timestamp,
            changeType,
            changedFields,
            previousPayload,
            payload,
            source,
            cancellationToken);

        return changeType switch
        {
            GarIndexChangeType.Archived => UpsertOutcome.Archived,
            GarIndexChangeType.Reactivated => UpsertOutcome.Reactivated,
            _ => UpsertOutcome.Updated,
        };
    }

    private static async Task WriteObjectAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        GarAddressObject garObject,
        string payload,
        string timestamp,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO gar_objects (
                object_guid, object_id, full_name, payload_json, is_active,
                first_seen_at, last_seen_at, last_synced_at
            )
            VALUES ($guid, $objectId, $fullName, $payload, $isActive, $now, $now, $now)
            ON CONFLICT(object_guid) DO UPDATE SET
                object_id = excluded.object_id,
                full_name = excluded.full_name,
                payload_json = excluded.payload_json,
                is_active = excluded.is_active,
                last_seen_at = excluded.last_seen_at,
                last_synced_at = excluded.last_synced_at;
            """;
        command.Parameters.AddWithValue("$guid", garObject.ObjectGuid.ToString("D"));
        command.Parameters.AddWithValue("$objectId", garObject.ObjectId);
        command.Parameters.AddWithValue("$fullName", (object?)garObject.FullName ?? DBNull.Value);
        command.Parameters.AddWithValue("$payload", payload);
        command.Parameters.AddWithValue("$isActive", garObject.IsActive);
        command.Parameters.AddWithValue("$now", timestamp);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task TouchObjectAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Guid objectGuid,
        string timestamp,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE gar_objects
            SET last_seen_at = $now, last_synced_at = $now
            WHERE object_guid = $guid;
            """;
        command.Parameters.AddWithValue("$now", timestamp);
        command.Parameters.AddWithValue("$guid", objectGuid.ToString("D"));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task InsertChangeAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        GarAddressObject garObject,
        string timestamp,
        GarIndexChangeType changeType,
        IReadOnlyList<string> changedFields,
        string? previousPayload,
        string currentPayload,
        string source,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO gar_changes (
                object_guid, object_id, full_name, changed_at, change_type,
                changed_fields, previous_payload_json, current_payload_json, is_active, source
            )
            VALUES (
                $guid, $objectId, $fullName, $changedAt, $changeType,
                $changedFields, $previousPayload, $currentPayload, $isActive, $source
            );
            """;
        command.Parameters.AddWithValue("$guid", garObject.ObjectGuid.ToString("D"));
        command.Parameters.AddWithValue("$objectId", garObject.ObjectId);
        command.Parameters.AddWithValue("$fullName", (object?)garObject.FullName ?? DBNull.Value);
        command.Parameters.AddWithValue("$changedAt", timestamp);
        command.Parameters.AddWithValue("$changeType", changeType.ToString());
        command.Parameters.AddWithValue("$changedFields", JsonSerializer.Serialize(changedFields, JsonOptions));
        command.Parameters.AddWithValue("$previousPayload", (object?)previousPayload ?? DBNull.Value);
        command.Parameters.AddWithValue("$currentPayload", currentPayload);
        command.Parameters.AddWithValue("$isActive", garObject.IsActive);
        command.Parameters.AddWithValue("$source", source);
        await command.ExecuteNonQueryAsync(cancellationToken);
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
            INSERT INTO gar_index_meta (key, value)
            VALUES ($key, $value)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value;
            """;
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$value", value);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string[] FindChangedFields(string previousPayload, string currentPayload)
    {
        using var previous = JsonDocument.Parse(previousPayload);
        using var current = JsonDocument.Parse(currentPayload);
        var names = previous.RootElement.EnumerateObject().Select(property => property.Name)
            .Union(current.RootElement.EnumerateObject().Select(property => property.Name), StringComparer.Ordinal);
        var changed = new List<string>();

        foreach (var name in names)
        {
            var hadPrevious = previous.RootElement.TryGetProperty(name, out var previousValue);
            var hasCurrent = current.RootElement.TryGetProperty(name, out var currentValue);
            if (!hadPrevious || !hasCurrent ||
                !string.Equals(previousValue.GetRawText(), currentValue.GetRawText(), StringComparison.Ordinal))
            {
                changed.Add(name);
            }
        }

        return changed.Count == 0 ? ["object"] : [.. changed];
    }

    public void Dispose() => _gate.Dispose();

    private enum UpsertOutcome
    {
        Discovered,
        Updated,
        Archived,
        Reactivated,
        Unchanged,
    }

    private sealed class UpsertStatistics
    {
        public int Updated { get; private set; }

        public int Archived { get; private set; }

        public int Reactivated { get; private set; }

        public int Unchanged { get; private set; }

        public void Add(UpsertOutcome outcome)
        {
            switch (outcome)
            {
                case UpsertOutcome.Updated:
                    Updated++;
                    break;
                case UpsertOutcome.Archived:
                    Archived++;
                    break;
                case UpsertOutcome.Reactivated:
                    Reactivated++;
                    break;
                case UpsertOutcome.Unchanged:
                    Unchanged++;
                    break;
            }
        }
    }
}
