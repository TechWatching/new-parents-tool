using LittleSips.Core;
using SQLite;

namespace LittleSips.Services;

public sealed class LocalDataStore
{
    private readonly SQLiteAsyncConnection _database;
    private readonly SemaphoreSlim _initializationLock = new(1, 1);
    private bool _initialized;

    public LocalDataStore()
    {
        var path = Path.Combine(FileSystem.AppDataDirectory, "little-sips.db3");
        _database = new(path, SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.SharedCache);
    }

    public async Task<AppData> LoadAsync(string dataNamespace)
    {
        await InitializeAsync();
        var feeds = await _database.Table<FeedEntity>()
            .Where(item => item.DataNamespace == dataNamespace)
            .ToListAsync();
        var weights = await _database.Table<WeightEntity>()
            .Where(item => item.DataNamespace == dataNamespace)
            .ToListAsync();

        return new(
            feeds.Select(item => item.ToModel()).ToArray(),
            weights.Select(item => item.ToModel()).ToArray());
    }

    public async Task SaveAsync(string dataNamespace, AppData data, bool markDirty = true)
    {
        await InitializeAsync();
        await _database.RunInTransactionAsync(connection =>
        {
            connection.Execute("DELETE FROM feeds WHERE data_namespace = ?", dataNamespace);
            connection.Execute("DELETE FROM weights WHERE data_namespace = ?", dataNamespace);
            connection.InsertAll(data.Feeds.Select(item => FeedEntity.From(dataNamespace, item)));
            connection.InsertAll(data.Weights.Select(item => WeightEntity.From(dataNamespace, item)));
            connection.InsertOrReplace(new SyncStateEntity
            {
                DataNamespace = dataNamespace,
                IsDirty = markDirty,
            });
        });
    }

    public async Task<bool> IsDirtyAsync(string dataNamespace)
    {
        await InitializeAsync();
        var state = await _database.FindAsync<SyncStateEntity>(dataNamespace);
        return state?.IsDirty ?? false;
    }

    public async Task MarkCleanAsync(string dataNamespace)
    {
        await InitializeAsync();
        await _database.InsertOrReplaceAsync(new SyncStateEntity
        {
            DataNamespace = dataNamespace,
            IsDirty = false,
        });
    }

    public async Task ClearAsync(string dataNamespace)
    {
        await InitializeAsync();
        await _database.RunInTransactionAsync(connection =>
        {
            connection.Execute("DELETE FROM feeds WHERE data_namespace = ?", dataNamespace);
            connection.Execute("DELETE FROM weights WHERE data_namespace = ?", dataNamespace);
            connection.Delete<SyncStateEntity>(dataNamespace);
        });
    }

    private async Task InitializeAsync()
    {
        if (_initialized)
        {
            return;
        }

        await _initializationLock.WaitAsync();
        try
        {
            if (_initialized)
            {
                return;
            }

            await _database.CreateTableAsync<FeedEntity>();
            await _database.CreateTableAsync<WeightEntity>();
            await _database.CreateTableAsync<SyncStateEntity>();
            _initialized = true;
        }
        finally
        {
            _initializationLock.Release();
        }
    }

    [Table("feeds")]
    private sealed class FeedEntity
    {
        [PrimaryKey, Column("key")]
        public string Key { get; set; } = "";

        [Indexed, Column("data_namespace")]
        public string DataNamespace { get; set; } = "";

        [Column("id")]
        public string Id { get; set; } = "";

        [Column("amount")]
        public int Amount { get; set; }

        [Column("occurred_at")]
        public long OccurredAt { get; set; }

        [Column("comment")]
        public string Comment { get; set; } = "";

        [Column("updated_at")]
        public long UpdatedAt { get; set; }

        [Column("deleted_at")]
        public long? DeletedAt { get; set; }

        public Feed ToModel() =>
            new(
                Guid.Parse(Id),
                Amount,
                DateTimeOffset.FromUnixTimeMilliseconds(OccurredAt),
                Comment,
                DateTimeOffset.FromUnixTimeMilliseconds(UpdatedAt),
                DeletedAt is null ? null : DateTimeOffset.FromUnixTimeMilliseconds(DeletedAt.Value));

        public static FeedEntity From(string dataNamespace, Feed feed) =>
            new()
            {
                Key = $"{dataNamespace}:{feed.Id:D}",
                DataNamespace = dataNamespace,
                Id = feed.Id.ToString("D"),
                Amount = feed.Amount,
                OccurredAt = feed.OccurredAt.ToUnixTimeMilliseconds(),
                Comment = feed.Comment,
                UpdatedAt = feed.UpdatedAt.ToUnixTimeMilliseconds(),
                DeletedAt = feed.DeletedAt?.ToUnixTimeMilliseconds(),
            };
    }

    [Table("weights")]
    private sealed class WeightEntity
    {
        [PrimaryKey, Column("key")]
        public string Key { get; set; } = "";

        [Indexed, Column("data_namespace")]
        public string DataNamespace { get; set; } = "";

        [Column("id")]
        public string Id { get; set; } = "";

        [Column("kilograms")]
        public decimal Kilograms { get; set; }

        [Column("occurred_at")]
        public long OccurredAt { get; set; }

        [Column("updated_at")]
        public long UpdatedAt { get; set; }

        [Column("deleted_at")]
        public long? DeletedAt { get; set; }

        public Weight ToModel() =>
            new(
                Guid.Parse(Id),
                Kilograms,
                DateTimeOffset.FromUnixTimeMilliseconds(OccurredAt),
                DateTimeOffset.FromUnixTimeMilliseconds(UpdatedAt),
                DeletedAt is null ? null : DateTimeOffset.FromUnixTimeMilliseconds(DeletedAt.Value));

        public static WeightEntity From(string dataNamespace, Weight weight) =>
            new()
            {
                Key = $"{dataNamespace}:{weight.Id:D}",
                DataNamespace = dataNamespace,
                Id = weight.Id.ToString("D"),
                Kilograms = weight.Kilograms,
                OccurredAt = weight.OccurredAt.ToUnixTimeMilliseconds(),
                UpdatedAt = weight.UpdatedAt.ToUnixTimeMilliseconds(),
                DeletedAt = weight.DeletedAt?.ToUnixTimeMilliseconds(),
            };
    }

    [Table("sync_state")]
    private sealed class SyncStateEntity
    {
        [PrimaryKey, Column("data_namespace")]
        public string DataNamespace { get; set; } = "";

        [Column("is_dirty")]
        public bool IsDirty { get; set; }
    }
}
