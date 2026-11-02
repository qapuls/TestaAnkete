using Microsoft.Extensions.Logging;
using StudentTesting.Client.Services;
#if ANDROID
using ZXing.Net.Maui.Controls;
#endif

namespace StudentTesting.Client;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            try { File.WriteAllText(Path.Combine(FileSystem.AppDataDirectory, "startup-error.txt"), args.ExceptionObject.ToString()); }
            catch { /* Preserve the original exception if diagnostics cannot be written. */ }
        };
		SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_e_sqlite3());
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
#if ANDROID
			.UseBarcodeReader()
#endif
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

		builder.Services.AddSingleton<ApiClient>();
		builder.Services.AddSingleton<EntraSignInService>();
		builder.Services.AddSingleton(_ => new DemoWorkspaceStore(Path.Combine(FileSystem.AppDataDirectory, "examiq-demo.db")));
		builder.Services.AddSingleton<DemoWorkspace>();
		builder.Services.AddTransient<MainPage>();

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
