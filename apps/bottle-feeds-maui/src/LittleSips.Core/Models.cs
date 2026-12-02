namespace LittleSips.Core;

public sealed record Feed(
    Guid Id,
    int Amount,
    DateTimeOffset OccurredAt,
    string Comment,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? DeletedAt = null);

public sealed record Weight(
    Guid Id,
    decimal Kilograms,
    DateTimeOffset OccurredAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? DeletedAt = null);

public sealed record AppData(IReadOnlyList<Feed> Feeds, IReadOnlyList<Weight> Weights)
{
    public static AppData Empty { get; } = new([], []);
}

public sealed record DashboardSummary(
    int BottleCount,
    int TotalAmount,
    decimal? LatestWeight,
    DateTimeOffset? LatestFeedAt,
    int? DailyGuideAmount);

public enum ReportRange
{
    Last24Hours,
    Last7Days,
    All,
    Custom,
}

public sealed record ReportOptions(
    ReportRange Range,
    DateOnly? StartDate,
    DateOnly? EndDate,
    bool IncludeFeeds,
    bool IncludeWeights,
    bool IncludeComments);

public sealed record FeedSummary(int Count, int TotalAmount, decimal? AverageAmount);

public sealed record ReportSnapshot(
    ReportOptions Options,
    DateTimeOffset GeneratedAt,
    DateTimeOffset? StartAt,
    DateTimeOffset? EndAt,
    IReadOnlyList<Feed> Feeds,
    IReadOnlyList<Weight> Weights,
    FeedSummary FeedSummary,
    Weight? LatestWeight);
