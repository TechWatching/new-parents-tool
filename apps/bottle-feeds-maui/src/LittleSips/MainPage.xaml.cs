using LittleSips.ViewModels;
using LittleSips.Core;

namespace LittleSips;

public partial class MainPage : ContentPage
{
    private readonly MainViewModel _viewModel;
    private bool _initialized;

    public MainPage(MainViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        TrendChart.Drawable = new TrendChartDrawable(viewModel.Feeds, viewModel.Weights);
        viewModel.Feeds.CollectionChanged += (_, _) => TrendChart.Invalidate();
        viewModel.Weights.CollectionChanged += (_, _) => TrendChart.Invalidate();
        viewModel.GuestMergeRequested += OnGuestMergeRequested;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        await _viewModel.InitializeCommand.ExecuteAsync(null);
    }

    private async void OnGuestMergeRequested(object? sender, EventArgs e)
    {
        var merge = await DisplayAlertAsync(
            "Keep your guest records?",
            "Merge records stored on this device into your signed-in account?",
            "Merge",
            "Keep separate");
        await _viewModel.MergeGuestDataAsync(merge);
    }

    private async void OnShareReportClicked(object? sender, EventArgs e)
    {
        var rangeChoice = await DisplayActionSheetAsync(
            "Report range",
            "Cancel",
            null,
            "Last 24 hours",
            "Last 7 days",
            "All data",
            "Custom dates");
        if (rangeChoice is null or "Cancel")
        {
            return;
        }

        var range = rangeChoice switch
        {
            "Last 24 hours" => ReportRange.Last24Hours,
            "Last 7 days" => ReportRange.Last7Days,
            "All data" => ReportRange.All,
            _ => ReportRange.Custom,
        };
        DateOnly? startDate = null;
        DateOnly? endDate = null;
        if (range == ReportRange.Custom)
        {
            var start = await DisplayPromptAsync("Start date", "Use YYYY-MM-DD", initialValue: DateTime.Today.AddDays(-7).ToString("yyyy-MM-dd"));
            var end = await DisplayPromptAsync("End date", "Use YYYY-MM-DD", initialValue: DateTime.Today.ToString("yyyy-MM-dd"));
            if (!DateOnly.TryParse(start, out var parsedStart) || !DateOnly.TryParse(end, out var parsedEnd))
            {
                await DisplayAlertAsync("Invalid dates", "Enter dates as YYYY-MM-DD.", "OK");
                return;
            }

            startDate = parsedStart;
            endDate = parsedEnd;
        }

        var category = await DisplayActionSheetAsync(
            "Include",
            "Cancel",
            null,
            "Feeds and weights",
            "Feeds only",
            "Weights only");
        if (category is null or "Cancel")
        {
            return;
        }

        var includeComments = await DisplayAlertAsync(
            "Comments",
            "Include bottle comments in the report?",
            "Include",
            "Exclude");
        var options = new ReportOptions(
            range,
            startDate,
            endDate,
            category is not "Weights only",
            category is not "Feeds only",
            includeComments);
        var errors = ReportCalculator.Validate(options);
        if (errors.Count > 0)
        {
            await DisplayAlertAsync("Invalid report", "Check the selected dates and categories.", "OK");
            return;
        }

        await _viewModel.ShareReportAsync(options);
    }
}
