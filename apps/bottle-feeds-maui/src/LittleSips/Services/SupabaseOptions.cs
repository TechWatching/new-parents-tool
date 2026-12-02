using System.Text.Json;

namespace LittleSips.Services;

public sealed record SupabaseOptions(string Url, string PublishableKey)
{
    public bool IsConfigured =>
        Uri.TryCreate(Url, UriKind.Absolute, out _)
        && !string.IsNullOrWhiteSpace(PublishableKey);

    public static SupabaseOptions Load()
    {
        foreach (var filename in new[] { "appsettings.local.json", "supabase.json" })
        {
            try
            {
                using var stream = Android.App.Application.Context.Assets?.Open(filename);
                if (stream is null)
                {
                    continue;
                }

                return JsonSerializer.Deserialize<SupabaseOptions>(
                    stream,
                    new JsonSerializerOptions(JsonSerializerDefaults.Web))
                    ?? new("", "");
            }
            catch (IOException)
            {
            }
            catch (Java.IO.FileNotFoundException)
            {
            }
        }

        return new("", "");
    }
}
