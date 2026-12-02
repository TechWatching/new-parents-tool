using System.Collections.ObjectModel;
using LittleSips.Core;
using Microsoft.Maui.Graphics;

namespace LittleSips;

public sealed class TrendChartDrawable(
    ObservableCollection<Feed> feeds,
    ObservableCollection<Weight> weights) : IDrawable
{
    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        canvas.FontColor = Color.FromArgb("#65736F");
        canvas.FontSize = 11;
        canvas.DrawString("Rolling 7-day bottle totals", 8, 0, dirtyRect.Width - 16, 24, HorizontalAlignment.Left, VerticalAlignment.Center);

        var now = DateTimeOffset.Now;
        var totals = Enumerable.Range(0, 7)
            .Select(offset =>
            {
                var date = DateOnly.FromDateTime(now.AddDays(offset - 6).Date);
                return feeds
                    .Where(item => DateOnly.FromDateTime(item.OccurredAt.LocalDateTime) == date)
                    .Sum(item => item.Amount);
            })
            .ToArray();
        var max = Math.Max(totals.DefaultIfEmpty().Max(), 1);
        var plot = new RectF(8, 30, dirtyRect.Width - 16, 112);
        var slot = plot.Width / 7;

        canvas.StrokeColor = Color.FromArgb("#E2E8E4");
        canvas.DrawLine(plot.Left, plot.Bottom, plot.Right, plot.Bottom);
        canvas.FillColor = Color.FromArgb("#EC796C");
        for (var index = 0; index < totals.Length; index++)
        {
            var height = totals[index] / (float)max * (plot.Height - 10);
            canvas.FillRoundedRectangle(
                plot.Left + index * slot + slot * 0.2f,
                plot.Bottom - height,
                slot * 0.6f,
                height,
                5);
            canvas.DrawString(
                now.AddDays(index - 6).ToString("ddd"),
                plot.Left + index * slot,
                plot.Bottom + 6,
                slot,
                24,
                HorizontalAlignment.Center,
                VerticalAlignment.Top);
        }

        var latestWeight = weights.OrderByDescending(item => item.OccurredAt).FirstOrDefault();
        canvas.FontColor = Color.FromArgb("#5A9C87");
        canvas.FontSize = 12;
        canvas.DrawString(
            latestWeight is null ? "Add a weight to see growth context." : $"Latest weight: {latestWeight.Kilograms:0.###} kg",
            8,
            dirtyRect.Height - 26,
            dirtyRect.Width - 16,
            24,
            HorizontalAlignment.Left,
            VerticalAlignment.Center);
    }
}
