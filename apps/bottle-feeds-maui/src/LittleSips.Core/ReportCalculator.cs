namespace LittleSips.Core;

public static class ReportCalculator
{
    public static IReadOnlyList<string> Validate(ReportOptions options)
    {
        var errors = new List<string>();
        if (!options.IncludeFeeds && !options.IncludeWeights)
        {
            errors.Add("categories");
        }

        if (options.Range != ReportRange.Custom)
        {
            return errors;
        }

        if (options.StartDate is null)
        {
            errors.Add("startDate");
        }

        if (options.EndDate is null)
        {
            errors.Add("endDate");
        }

        if (options.StartDate > options.EndDate)
        {
            errors.Add("dateOrder");
        }

        return errors;
    }

    public static ReportSnapshot Create(
        AppData data,
        ReportOptions options,
        DateTimeOffset generatedAt,
        TimeZoneInfo timeZone)
    {
        var (startAt, endAt) = ResolvePeriod(options, generatedAt, timeZone);
        var feeds = options.IncludeFeeds
            ? data.Feeds
                .Where(item => item.DeletedAt is null && IsWithin(item.OccurredAt, startAt, endAt))
                .OrderByDescending(item => item.OccurredAt)
                .ToArray()
            : [];
        var weights = options.IncludeWeights
            ? data.Weights
                .Where(item => item.DeletedAt is null && IsWithin(item.OccurredAt, startAt, endAt))
                .OrderByDescending(item => item.OccurredAt)
                .ToArray()
            : [];
        var total = feeds.Sum(item => item.Amount);

        return new(
            options,
            generatedAt,
            startAt,
            endAt,
            feeds,
            weights,
            new(feeds.Length, total, feeds.Length == 0 ? null : (decimal)total / feeds.Length),
            weights.FirstOrDefault());
    }

    private static (DateTimeOffset? StartAt, DateTimeOffset? EndAt) ResolvePeriod(
        ReportOptions options,
        DateTimeOffset generatedAt,
        TimeZoneInfo timeZone) =>
        options.Range switch
        {
            ReportRange.Last24Hours => (generatedAt.AddHours(-24), generatedAt),
            ReportRange.Last7Days => (generatedAt.AddDays(-7), generatedAt),
            ReportRange.All => (null, null),
            ReportRange.Custom => ResolveCustom(options, timeZone),
            _ => throw new ArgumentOutOfRangeException(nameof(options)),
        };

    private static (DateTimeOffset? StartAt, DateTimeOffset? EndAt) ResolveCustom(
        ReportOptions options,
        TimeZoneInfo timeZone)
    {
        if (options.StartDate is null || options.EndDate is null)
        {
            return (null, null);
        }

        var start = AtStartOfDay(options.StartDate.Value, timeZone);
        var endExclusive = AtStartOfDay(options.EndDate.Value.AddDays(1), timeZone);
        return (start, endExclusive.AddTicks(-1));
    }

    private static DateTimeOffset AtStartOfDay(DateOnly date, TimeZoneInfo timeZone)
    {
        var local = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new(local, timeZone.GetUtcOffset(local));
    }

    private static bool IsWithin(
        DateTimeOffset occurredAt,
        DateTimeOffset? startAt,
        DateTimeOffset? endAt) =>
        (startAt is null || occurredAt >= startAt)
        && (endAt is null || occurredAt <= endAt);
}
