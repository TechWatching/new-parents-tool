using Android.Graphics;
using Android.Graphics.Pdf;
using System.Globalization;
using LittleSips.Core;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Paint = Android.Graphics.Paint;

namespace LittleSips.Services;

public sealed class ReportService
{
    public async Task ShareAsync(AppData data, Localizer localizer, ReportOptions options)
    {
        var now = DateTimeOffset.Now;
        var snapshot = ReportCalculator.Create(data, options, now, TimeZoneInfo.Local);
        var filename = $"little-sips-report-{now:yyyy-MM-dd-HH-mm}.pdf";
        var path = System.IO.Path.Combine(FileSystem.CacheDirectory, filename);
        GeneratePdf(snapshot, path, localizer);

        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = localizer["Report"],
            File = new ShareFile(path, "application/pdf"),
        });
    }

    private static void GeneratePdf(ReportSnapshot snapshot, string path, Localizer localizer)
    {
        using var document = new PdfDocument();
        using var paint = new Paint { AntiAlias = true, Color = Android.Graphics.Color.Rgb(36, 51, 47) };
        var pageNumber = 1;
        var page = StartPage(document, pageNumber);
        var canvas = page.Canvas ?? throw new InvalidOperationException("Android could not create a PDF canvas.");
        var y = 64f;

        DrawWrappedLine(canvas, paint, localizer["Title"], 22, ref y, 515);
        DrawWrappedLine(canvas, paint, $"{localizer["Summary"]}: {snapshot.FeedSummary.Count} {localizer["Bottles"]}, {snapshot.FeedSummary.TotalAmount} ml", 13, ref y, 515);
        if (snapshot.LatestWeight is not null)
        {
            DrawWrappedLine(canvas, paint, $"{localizer["LatestWeight"]}: {snapshot.LatestWeight.Kilograms:0.###} kg", 13, ref y, 515);
        }

        y += 16;
        DrawWrappedLine(canvas, paint, localizer["History"], 18, ref y, 515);
        foreach (var feed in snapshot.Feeds)
        {
            if (y > 730)
            {
                document.FinishPage(page);
                page = StartPage(document, ++pageNumber);
                canvas = page.Canvas ?? throw new InvalidOperationException("Android could not create a PDF canvas.");
                y = 64;
            }

            var comment = snapshot.Options.IncludeComments && !string.IsNullOrWhiteSpace(feed.Comment)
                ? $" - {feed.Comment}"
                : "";
            DrawWrappedLine(canvas, paint, $"{feed.OccurredAt.ToLocalTime():g}  {feed.Amount} ml{comment}", 11, ref y, 515);
        }

        foreach (var weight in snapshot.Weights)
        {
            if (y > 780)
            {
                document.FinishPage(page);
                page = StartPage(document, ++pageNumber);
                canvas = page.Canvas ?? throw new InvalidOperationException("Android could not create a PDF canvas.");
                y = 64;
            }

            DrawWrappedLine(canvas, paint, $"{weight.OccurredAt.ToLocalTime():g}  {weight.Kilograms:0.###} kg", 11, ref y, 515);
        }

        y += 12;
        if (y > 780)
        {
            document.FinishPage(page);
            page = StartPage(document, ++pageNumber);
            canvas = page.Canvas ?? throw new InvalidOperationException("Android could not create a PDF canvas.");
            y = 64;
        }

        DrawWrappedLine(canvas, paint, "For information only; not medical advice.", 9, ref y, 515);
        document.FinishPage(page);

        using var stream = File.Create(path);
        document.WriteTo(stream);
    }

    private static PdfDocument.Page StartPage(PdfDocument document, int pageNumber)
    {
        var info = new PdfDocument.PageInfo.Builder(595, 842, pageNumber).Create();
        return document.StartPage(info)
            ?? throw new InvalidOperationException("Android could not create a PDF page.");
    }

    private static void DrawWrappedLine(
        Canvas canvas,
        Paint paint,
        string text,
        float size,
        ref float y,
        float maxWidth)
    {
        paint.TextSize = size;
        var line = "";
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (paint.MeasureText(word) > maxWidth)
            {
                if (!string.IsNullOrEmpty(line))
                {
                    canvas.DrawText(line, 40, y, paint);
                    y += size + 7;
                    line = "";
                }

                foreach (var chunk in SplitOversizedWord(word, paint, maxWidth))
                {
                    canvas.DrawText(chunk, 40, y, paint);
                    y += size + 7;
                }

                continue;
            }

            var candidate = string.IsNullOrEmpty(line) ? word : $"{line} {word}";
            if (paint.MeasureText(candidate) <= maxWidth)
            {
                line = candidate;
                continue;
            }

            canvas.DrawText(line, 40, y, paint);
            y += size + 7;
            line = word;
        }

        if (!string.IsNullOrEmpty(line))
        {
            canvas.DrawText(line, 40, y, paint);
            y += size + 10;
        }
    }

    private static IEnumerable<string> SplitOversizedWord(string word, Paint paint, float maxWidth)
    {
        var current = "";
        var enumerator = StringInfo.GetTextElementEnumerator(word);
        while (enumerator.MoveNext())
        {
            var element = enumerator.GetTextElement();
            var candidate = current + element;
            if (!string.IsNullOrEmpty(current) && paint.MeasureText(candidate) > maxWidth)
            {
                yield return current;
                current = element;
            }
            else
            {
                current = candidate;
            }
        }

        if (!string.IsNullOrEmpty(current))
        {
            yield return current;
        }
    }
}
