using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LittleSips.Core;
using LittleSips.Services;

namespace LittleSips.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private const string GuestNamespace = "guest";
    private readonly LocalDataStore _dataStore;
    private readonly Localizer _localizer;
    private readonly SupabaseGateway _gateway;
    private readonly AuthSessionStore _sessionStore;
    private readonly SyncService _syncService;
    private readonly ReportService _reportService;
    private readonly SemaphoreSlim _operationLock = new(1, 1);
    private AppData _data = AppData.Empty;
    private AuthSession? _session;
    private string _dataNamespace = GuestNamespace;
    private Guid? _editingFeedId;
    private Guid? _editingWeightId;

    [ObservableProperty] private string amountText = "";
    [ObservableProperty] private string comment = "";
    [ObservableProperty] private DateTime feedDate = DateTime.Today;
    [ObservableProperty] private TimeSpan feedTime = DateTime.Now.TimeOfDay;
    [ObservableProperty] private string weightText = "";
    [ObservableProperty] private DateTime weightDate = DateTime.Today;
    [ObservableProperty] private string email = "";
    [ObservableProperty] private string statusMessage = "";
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private int bottleCount;
    [ObservableProperty] private int totalAmount;
    [ObservableProperty] private string latestWeight = "—";
    [ObservableProperty] private string dailyGuide = "—";
    [ObservableProperty] private LanguageOption selectedLanguage;

    public MainViewModel(
        LocalDataStore dataStore,
        Localizer localizer,
        SupabaseGateway gateway,
        AuthSessionStore sessionStore,
        SyncService syncService,
        ReportService reportService)
    {
        _dataStore = dataStore;
        _localizer = localizer;
        _gateway = gateway;
        _sessionStore = sessionStore;
        _syncService = syncService;
        _reportService = reportService;
        selectedLanguage = localizer.Languages.Single(item => item.Code == localizer.CurrentCode);
        AppLinkHub.LinkReceived += OnAppLinkReceived;
        Connectivity.Current.ConnectivityChanged += OnConnectivityChanged;
        syncService.SessionRefreshed += (_, refreshedSession) => _session = refreshedSession;
    }

    public ObservableCollection<Feed> Feeds { get; } = [];
    public ObservableCollection<Weight> Weights { get; } = [];
    public IReadOnlyList<LanguageOption> Languages => _localizer.Languages;
    public bool IsCloudConfigured => _gateway.IsConfigured;
    public bool IsSignedIn => _session is not null;

    public string TitleText => _localizer["Title"];
    public string SubtitleText => _localizer["Subtitle"];
    public string FeedText => _localizer["Feed"];
    public string WeightTextLabel => _localizer["Weight"];
    public string AmountLabel => _localizer["Amount"];
    public string CommentLabel => _localizer["Comment"];
    public string SaveFeedText => _localizer["SaveFeed"];
    public string KilogramsLabel => _localizer["Kilograms"];
    public string SaveWeightText => _localizer["SaveWeight"];
    public string SummaryText => _localizer["Summary"];
    public string LatestWeightText => _localizer["LatestWeight"];
    public string DailyGuideText => _localizer["DailyGuide"];
    public string HistoryText => _localizer["History"];
    public string TrendsText => _localizer["Trends"];
    public string DataText => _localizer["Data"];
    public string CloudText => _localizer["Cloud"];
    public string ExportText => _localizer["Export"];
    public string ImportText => _localizer["Import"];
    public string ReportText => _localizer["Report"];
    public string EmailLabel => _localizer["Email"];
    public string MagicLinkText => _localizer["MagicLink"];
    public string SyncText => _localizer["Sync"];
    public string SignOutText => _localizer["SignOut"];
    public string DeleteCloudText => _localizer["DeleteCloud"];
    public string DeleteText => _localizer["Delete"];
    public string EditText => _localizer["Edit"];
    public string NoFeedsText => _localizer["NoFeeds"];
    public string NoWeightsText => _localizer["NoWeights"];
    public bool HasNoFeeds => Feeds.Count == 0;
    public bool HasNoWeights => Weights.Count == 0;
    public string SummaryLine => $"{BottleCount} {_localizer[BottleCount == 1 ? "Bottle" : "Bottles"]} · {TotalAmount} ml {_localizer["Total"]}";

    partial void OnSelectedLanguageChanged(LanguageOption value)
    {
        _localizer.SetLanguage(value.Code);
        OnPropertyChanged(string.Empty);
        RefreshSummary();
    }

    [RelayCommand]
    private async Task InitializeAsync()
    {
        await RunBusyAsync(async () =>
        {
            _session = await _sessionStore.GetAsync();
            _dataNamespace = _session is null ? GuestNamespace : $"user-{_session.UserId:D}";
            _data = await _dataStore.LoadAsync(_dataNamespace);
            RefreshCollections();
            OnPropertyChanged(nameof(IsSignedIn));
            var pendingLink = AppLinkHub.ConsumePending();
            if (pendingLink is not null)
            {
                OnAppLinkReceived(this, pendingLink);
            }
        });
    }

    [RelayCommand]
    private async Task AddFeedAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (!int.TryParse(AmountText, NumberStyles.Integer, CultureInfo.CurrentCulture, out var amount)
            || amount is <= 0 or > 2000
            || Comment.Length > 160)
        {
            StatusMessage = "Enter an amount from 1 to 2000 ml and a comment under 160 characters.";
            return;
        }

        await RunBusyAsync(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var occurredAt = ToDateTimeOffset(FeedDate, FeedTime);
            var feed = new Feed(_editingFeedId ?? Guid.NewGuid(), amount, occurredAt, Comment.Trim(), now);
            _data = _data with
            {
                Feeds = _editingFeedId is null
                    ? _data.Feeds.Append(feed).ToArray()
                    : _data.Feeds.Select(item => item.Id == _editingFeedId ? feed : item).ToArray(),
            };
            await SaveAndRefreshAsync();
            AmountText = "";
            Comment = "";
            FeedDate = DateTime.Today;
            FeedTime = DateTime.Now.TimeOfDay;
            _editingFeedId = null;
            StatusMessage = "Bottle saved on this device.";
        });
    }

    [RelayCommand]
    private async Task AddWeightAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (!decimal.TryParse(WeightText, NumberStyles.Number, CultureInfo.CurrentCulture, out var kilograms)
            || kilograms is <= 0 or > 50)
        {
            StatusMessage = "Enter a weight from 0 to 50 kg.";
            return;
        }

        await RunBusyAsync(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            var weight = new Weight(
                _editingWeightId ?? Guid.NewGuid(),
                kilograms,
                ToDateTimeOffset(WeightDate, DateTime.Now.TimeOfDay),
                now);
            _data = _data with
            {
                Weights = _editingWeightId is null
                    ? _data.Weights.Append(weight).ToArray()
                    : _data.Weights.Select(item => item.Id == _editingWeightId ? weight : item).ToArray(),
            };
            await SaveAndRefreshAsync();
            WeightText = "";
            _editingWeightId = null;
            StatusMessage = "Weight saved on this device.";
        });
    }

    [RelayCommand]
    private void EditFeed(Feed feed)
    {
        _editingFeedId = feed.Id;
        AmountText = feed.Amount.ToString(CultureInfo.CurrentCulture);
        Comment = feed.Comment;
        FeedDate = feed.OccurredAt.LocalDateTime.Date;
        FeedTime = feed.OccurredAt.LocalDateTime.TimeOfDay;
        StatusMessage = "Update the bottle details, then save.";
    }

    [RelayCommand]
    private void EditWeight(Weight weight)
    {
        _editingWeightId = weight.Id;
        WeightText = weight.Kilograms.ToString(CultureInfo.CurrentCulture);
        WeightDate = weight.OccurredAt.LocalDateTime.Date;
        StatusMessage = "Update the weight, then save.";
    }

    [RelayCommand]
    private async Task DeleteFeedAsync(Feed feed)
    {
        if (IsBusy)
        {
            return;
        }

        await RunBusyAsync(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            _data = _data with
            {
                Feeds = _data.Feeds.Select(item => item.Id == feed.Id
                    ? item with { DeletedAt = now, UpdatedAt = now }
                    : item).ToArray(),
            };
            await SaveAndRefreshAsync();
        });
    }

    [RelayCommand]
    private async Task DeleteWeightAsync(Weight weight)
    {
        if (IsBusy)
        {
            return;
        }

        await RunBusyAsync(async () =>
        {
            var now = DateTimeOffset.UtcNow;
            _data = _data with
            {
                Weights = _data.Weights.Select(item => item.Id == weight.Id
                    ? item with { DeletedAt = now, UpdatedAt = now }
                    : item).ToArray(),
            };
            await SaveAndRefreshAsync();
        });
    }

    [RelayCommand]
    private async Task ExportAsync()
    {
        var path = Path.Combine(FileSystem.CacheDirectory, $"little-sips-{DateTime.Now:yyyy-MM-dd-HH-mm}.json");
        await File.WriteAllTextAsync(path, AppDataJson.Serialize(_data));
        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = ExportText,
            File = new ShareFile(path, "application/json"),
        });
    }

    [RelayCommand]
    private async Task ImportAsync()
    {
        if (IsBusy)
        {
            return;
        }

        var result = await FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = ImportText,
            FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
            {
                [DevicePlatform.Android] = ["application/json", "text/json"],
            }),
        });
        if (result is null)
        {
            return;
        }

        await using var stream = await result.OpenReadAsync();
        using var reader = new StreamReader(stream);
        var imported = AppDataJson.Deserialize(await reader.ReadToEndAsync());
        await RunBusyAsync(async () =>
        {
            _data = DataMerger.Merge(_data, imported);
            await SaveAndRefreshAsync();
            StatusMessage = "Data imported and merged.";
        });
    }

    public Task ShareReportAsync(ReportOptions options) => _reportService.ShareAsync(_data, _localizer, options);

    [RelayCommand]
    private async Task SendMagicLinkAsync()
    {
        if (string.IsNullOrWhiteSpace(Email))
        {
            StatusMessage = "Enter your email address.";
            return;
        }

        await RunBusyAsync(async () =>
        {
            await _gateway.SendMagicLinkAsync(Email.Trim());
            StatusMessage = "Check your email for the Little Sips sign-in link.";
        });
    }

    [RelayCommand]
    private async Task SyncAsync()
    {
        if (_session is null)
        {
            StatusMessage = "Sign in before syncing.";
            return;
        }

        await RunBusyAsync(async () =>
        {
            var result = await _syncService.SyncAsync(_data, _session);
            _data = result.Data;
            _session = result.Session;
            RefreshCollections();
            StatusMessage = "Cloud sync complete.";
        });
    }

    [RelayCommand]
    private async Task SignOutAsync()
    {
        await RunBusyAsync(async () =>
        {
            _sessionStore.Clear();
            _session = null;
            _dataNamespace = GuestNamespace;
            _data = await _dataStore.LoadAsync(_dataNamespace);
            RefreshCollections();
            OnPropertyChanged(nameof(IsSignedIn));
            StatusMessage = "Signed out. Account data remains safely stored in its local namespace.";
        });
    }

    [RelayCommand]
    private async Task DeleteCloudDataAsync()
    {
        if (_session is null)
        {
            return;
        }

        await RunBusyAsync(async () =>
        {
            await _gateway.DeleteCloudDataAsync(_session);
            _sessionStore.Clear();
            _session = null;
            _dataNamespace = GuestNamespace;
            _data = await _dataStore.LoadAsync(_dataNamespace);
            RefreshCollections();
            OnPropertyChanged(nameof(IsSignedIn));
            StatusMessage = "Cloud data deleted. Local account records remain on this device.";
        });
    }

    public async Task MergeGuestDataAsync(bool merge)
    {
        if (_session is null)
        {
            return;
        }

        if (merge)
        {
            await RunBusyAsync(async () =>
            {
                var guestData = await _dataStore.LoadAsync(GuestNamespace);
                _data = DataMerger.Merge(_data, guestData);
                await _dataStore.SaveAsync(_dataNamespace, _data);
                await _dataStore.ClearAsync(GuestNamespace);
                RefreshCollections();
            });
        }

        await SyncAsync();
    }

    public event EventHandler? GuestMergeRequested;

    private async void OnAppLinkReceived(object? sender, Uri callback)
    {
        var shouldSync = false;
        await RunBusyAsync(async () =>
        {
            var guestData = await _dataStore.LoadAsync(GuestNamespace);
            _session = await _gateway.CompleteMagicLinkAsync(callback);
            await _sessionStore.SetAsync(_session);
            _dataNamespace = $"user-{_session.UserId:D}";
            _data = await _dataStore.LoadAsync(_dataNamespace);
            RefreshCollections();
            OnPropertyChanged(nameof(IsSignedIn));
            StatusMessage = "Signed in.";
            if (guestData.Feeds.Count > 0 || guestData.Weights.Count > 0)
            {
                GuestMergeRequested?.Invoke(this, EventArgs.Empty);
            }
            else
            {
                shouldSync = true;
            }
        });
        if (shouldSync)
        {
            await SyncAsync();
        }
    }

    private async void OnConnectivityChanged(object? sender, ConnectivityChangedEventArgs args)
    {
        if (args.NetworkAccess == NetworkAccess.Internet
            && _session is not null
            && await _dataStore.IsDirtyAsync(_dataNamespace))
        {
            await SyncAsync();
        }
    }

    private async Task SaveAndRefreshAsync()
    {
        await _dataStore.SaveAsync(_dataNamespace, _data);
        RefreshCollections();
    }

    private void RefreshCollections()
    {
        Replace(Feeds, _data.Feeds
            .Where(item => item.DeletedAt is null)
            .OrderByDescending(item => item.OccurredAt));
        Replace(Weights, _data.Weights
            .Where(item => item.DeletedAt is null)
            .OrderByDescending(item => item.OccurredAt));
        OnPropertyChanged(nameof(HasNoFeeds));
        OnPropertyChanged(nameof(HasNoWeights));
        RefreshSummary();
    }

    private void RefreshSummary()
    {
        var summary = SummaryCalculator.Calculate(_data, DateTimeOffset.UtcNow);
        BottleCount = summary.BottleCount;
        TotalAmount = summary.TotalAmount;
        LatestWeight = summary.LatestWeight is null ? "—" : $"{summary.LatestWeight:0.###} kg";
        DailyGuide = summary.DailyGuideAmount is null ? "—" : $"{summary.DailyGuideAmount} ml";
        OnPropertyChanged(nameof(SummaryLine));
    }

    private async Task RunBusyAsync(Func<Task> action)
    {
        await _operationLock.WaitAsync();
        try
        {
            IsBusy = true;
            await action();
        }
        catch (Exception exception)
        {
            StatusMessage = exception.Message;
        }
        finally
        {
            IsBusy = false;
            _operationLock.Release();
        }
    }

    private static DateTimeOffset ToDateTimeOffset(DateTime date, TimeSpan time)
    {
        var local = DateTime.SpecifyKind(date.Date + time, DateTimeKind.Local);
        return new(local);
    }

    private static void Replace<T>(ObservableCollection<T> collection, IEnumerable<T> values)
    {
        collection.Clear();
        foreach (var value in values)
        {
            collection.Add(value);
        }
    }
}
