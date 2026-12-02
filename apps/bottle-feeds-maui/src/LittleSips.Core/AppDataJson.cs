using System.Text.Json;

namespace LittleSips.Core;

public static class AppDataJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };

    public static string Serialize(AppData data) => JsonSerializer.Serialize(data, Options);

    public static AppData Deserialize(string json)
    {
        var data = JsonSerializer.Deserialize<AppData>(json, Options)
            ?? throw new JsonException("The file does not contain Little Sips data.");
        Validate(data);
        return new(
            data.Feeds.Select(item => item.UpdatedAt == default
                ? item with { UpdatedAt = item.OccurredAt }
                : item).ToArray(),
            data.Weights.Select(item => item.UpdatedAt == default
                ? item with { UpdatedAt = item.OccurredAt }
                : item).ToArray());
    }

    private static void Validate(AppData data)
    {
        if (data.Feeds.Any(item =>
                item.Id == Guid.Empty
                || item.Amount is <= 0 or > 2000
                || item.Comment.Length > 160)
            || data.Weights.Any(item =>
                item.Id == Guid.Empty
                || item.Kilograms is <= 0 or > 50))
        {
            throw new JsonException("The file contains invalid Little Sips records.");
        }
    }
}
