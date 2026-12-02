using System.Text.Json;
using LittleSips.Core;

namespace LittleSips.Core.Tests;

public sealed class CoreBehaviorTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 31, 21, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Merge_UsesNewestRecordAndKeepsTombstones()
    {
        var id = Guid.NewGuid();
        var local = new AppData(
            [new(id, 90, Now.AddHours(-2), "", Now.AddMinutes(-2))],
            []);
        var remote = new AppData(
            [new(id, 100, Now.AddHours(-2), "", Now.AddMinutes(-1), Now.AddMinutes(-1))],
            []);

        var result = DataMerger.Merge(local, remote);

        Assert.Equal(100, result.Feeds.Single().Amount);
        Assert.NotNull(result.Feeds.Single().DeletedAt);
    }

    [Fact]
    public void Summary_OnlyCountsActiveFeedsFromLast24Hours()
    {
        var data = new AppData(
            [
                Feed(120, Now.AddHours(-2)),
                Feed(80, Now.AddHours(-25)),
                Feed(60, Now.AddHours(-1)) with { DeletedAt = Now },
            ],
            [Weight(4.25m, Now.AddDays(-1))]);

        var result = SummaryCalculator.Calculate(data, Now);

        Assert.Equal(1, result.BottleCount);
        Assert.Equal(120, result.TotalAmount);
        Assert.Equal(4.25m, result.LatestWeight);
        Assert.Equal(625, result.DailyGuideAmount);
    }

    [Fact]
    public void Report_CustomRangeIsInclusiveOfEndDate()
    {
        var options = new ReportOptions(
            ReportRange.Custom,
            new(2026, 8, 30),
            new(2026, 8, 31),
            true,
            true,
            true);
        var data = new AppData(
            [Feed(100, new(2026, 8, 31, 23, 59, 0, TimeSpan.Zero))],
            []);

        var result = ReportCalculator.Create(data, options, Now, TimeZoneInfo.Utc);

        Assert.Single(result.Feeds);
    }

    [Fact]
    public void Report_RejectsInvalidSelectionAndDateOrder()
    {
        var options = new ReportOptions(
            ReportRange.Custom,
            new(2026, 9, 1),
            new(2026, 8, 31),
            false,
            false,
            true);

        var errors = ReportCalculator.Validate(options);

        Assert.Equal(["categories", "dateOrder"], errors);
    }

    [Fact]
    public void Json_RoundTripsWebCompatibleShape()
    {
        var data = new AppData([Feed(110, Now)], [Weight(3.75m, Now)]);

        var json = AppDataJson.Serialize(data);
        var result = AppDataJson.Deserialize(json);

        Assert.Contains("\"occurredAt\"", json);
        Assert.Equal(data.Feeds, result.Feeds);
        Assert.Equal(data.Weights, result.Weights);
    }

    [Fact]
    public void Json_RejectsOutOfRangeValues()
    {
        var invalid = AppDataJson.Serialize(new([Feed(2001, Now)], []));

        Assert.Throws<JsonException>(() => AppDataJson.Deserialize(invalid));
    }

    [Fact]
    public void Json_BackfillsLegacyUpdatedAt()
    {
        var id = Guid.NewGuid();
        var json = $$"""
            {
              "feeds": [{
                "id": "{{id}}",
                "amount": 90,
                "occurredAt": "2026-08-31T20:00:00Z",
                "comment": ""
              }],
              "weights": []
            }
            """;

        var result = AppDataJson.Deserialize(json);

        Assert.Equal(result.Feeds.Single().OccurredAt, result.Feeds.Single().UpdatedAt);
    }

    private static Feed Feed(int amount, DateTimeOffset at) =>
        new(Guid.NewGuid(), amount, at, "", at);

    private static Weight Weight(decimal kilograms, DateTimeOffset at) =>
        new(Guid.NewGuid(), kilograms, at, at);
}
