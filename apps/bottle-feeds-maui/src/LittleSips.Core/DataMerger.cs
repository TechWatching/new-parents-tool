namespace LittleSips.Core;

public static class DataMerger
{
    public static AppData Merge(AppData local, AppData remote) =>
        new(
            MergeRecords(local.Feeds, remote.Feeds, item => item.Id, item => item.UpdatedAt),
            MergeRecords(local.Weights, remote.Weights, item => item.Id, item => item.UpdatedAt));

    private static IReadOnlyList<T> MergeRecords<T>(
        IEnumerable<T> local,
        IEnumerable<T> remote,
        Func<T, Guid> idSelector,
        Func<T, DateTimeOffset> updatedAtSelector)
    {
        var records = local.ToDictionary(idSelector);
        foreach (var item in remote)
        {
            var id = idSelector(item);
            if (!records.TryGetValue(id, out var existing)
                || updatedAtSelector(item) >= updatedAtSelector(existing))
            {
                records[id] = item;
            }
        }

        return records.Values.ToArray();
    }
}
