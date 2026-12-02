namespace LittleSips.Core;

public static class SummaryCalculator
{
    public static DashboardSummary Calculate(AppData data, DateTimeOffset now)
    {
        var activeFeeds = data.Feeds
            .Where(item => item.DeletedAt is null)
            .OrderByDescending(item => item.OccurredAt)
            .ToArray();
        var activeWeights = data.Weights
            .Where(item => item.DeletedAt is null)
            .OrderByDescending(item => item.OccurredAt)
            .ToArray();
        var start = now.AddHours(-24);
        var recentFeeds = activeFeeds
            .Where(item => item.OccurredAt >= start && item.OccurredAt <= now)
            .ToArray();
        var latestWeight = activeWeights.FirstOrDefault();

        return new(
            recentFeeds.Length,
            recentFeeds.Sum(item => item.Amount),
            latestWeight?.Kilograms,
            activeFeeds.FirstOrDefault()?.OccurredAt,
            latestWeight is null
                ? null
                : (int)Math.Round(latestWeight.Kilograms * 100m + 200m, MidpointRounding.AwayFromZero));
    }
}
