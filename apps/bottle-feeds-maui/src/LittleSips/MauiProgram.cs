using Microsoft.Extensions.Logging;
using LittleSips.Services;
using LittleSips.ViewModels;

namespace LittleSips;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

		var supabaseOptions = SupabaseOptions.Load();
		builder.Services.AddSingleton(supabaseOptions);
		builder.Services.AddSingleton(new HttpClient
		{
			Timeout = TimeSpan.FromSeconds(30),
		});
		builder.Services.AddSingleton<LocalDataStore>();
		builder.Services.AddSingleton<Localizer>();
		builder.Services.AddSingleton<AuthSessionStore>();
		builder.Services.AddSingleton<SupabaseGateway>();
		builder.Services.AddSingleton<SyncService>();
		builder.Services.AddSingleton<ReportService>();
		builder.Services.AddSingleton<MainViewModel>();
		builder.Services.AddSingleton<MainPage>();

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
