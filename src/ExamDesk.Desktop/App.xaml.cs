using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using ExamDesk.Desktop.Services;
using ExamDesk.Desktop.ViewModels;
using Microsoft.Win32;

namespace ExamDesk.Desktop;

public partial class App : Application
{
    private static readonly string InstanceKey = "ExamDesk." + (Edition.IsFull ? "Full." : "") + Environment.UserName;
    private static Mutex? _mutex;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var joinArg = e.Args.FirstOrDefault(a => a.StartsWith("examdesk:", StringComparison.OrdinalIgnoreCase));

        // Single instance: a second launch (e.g. opening a QR link) hands its argument to the running app.
        _mutex = new Mutex(true, InstanceKey + ".Mutex", out var isFirst);
        if (!isFirst)
        {
            SendToPrimary(joinArg ?? "activate");
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        Controls.DatePickerHelper.Init();
        AppDomain.CurrentDomain.UnhandledException += (_, args) => Log.Error("Fatal error", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) => { Log.Error("Unobserved task error", args.Exception); args.SetObserved(); };

        AppServices.Settings = AppSettings.Load();
        Localizer.Instance.Load(AppPaths.LanguagesDir);
        var language = AppServices.Settings.Language ?? InstallerLanguage() ?? Localizer.Instance.DetectSystemLanguage();
        Localizer.Instance.SetLanguage(language);
        AppServices.Settings.Language = Localizer.Instance.CurrentCode;
        AppServices.Settings.Save();
        ThemeService.Apply(AppServices.Settings.Theme);
        Log.Info($"{Edition.ProductName} {typeof(App).Assembly.GetName().Version} starting, language={language}, mode={AppServices.Settings.Mode}");

        var main = new MainViewModel();
        var window = new MainWindow { DataContext = main };
        MainWindow = window;
        ApplyWindowLanguage();
        window.Show();

        try
        {
            // Database creation and bcrypt hashing are CPU-bound; keep them off the UI thread.
            AppServices.Backend = await Task.Run(AppServices.CreateBackendAsync);
        }
        catch (Exception ex)
        {
            Log.Error("Backend initialization failed", ex);
            Dialogs.Error(L.T("Startup.BackendFailed") + Environment.NewLine + ex.Message);
            if (Edition.IsFull) { AppServices.Settings.ServerUrl = "https://"; AppServices.Settings.ServerCertificatePin = null; }
            AppServices.Backend = await Task.Run(AppServices.CreateBackendAsync);
        }
        main.ShowLogin();
        if (AppServices.Repair is { } repair)
        {
            AppServices.Repair = null;
            Dialogs.Info(repair.RestoredFrom is null
                ? L.F("Startup.RepairedNew", repair.DamagedFile)
                : L.F("Startup.Repaired", repair.BackupTime?.ToString("g", Localizer.Instance.Culture) ?? "", repair.DamagedFile));
        }
        if (joinArg is not null) await main.HandleJoinUriAsync(joinArg);
        StartPipeServer();
    }

    /// <summary>The installer stores the language chosen during setup; used only on the very first start.</summary>
    private static string? InstallerLanguage()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\ExamDesk") ?? Registry.LocalMachine.OpenSubKey(@"Software\ExamDesk");
            return key?.GetValue("InstallLanguage") as string;
        }
        catch { return null; }
    }

    public static void ApplyLanguage(string code)
    {
        Localizer.Instance.SetLanguage(code);
        AppServices.Settings.Language = code;
        AppServices.Settings.Save();
        ApplyWindowLanguage();
    }

    private static void ApplyWindowLanguage()
    {
        var lang = XmlLanguage.GetLanguage(Localizer.Instance.Culture.IetfLanguageTag);
        foreach (Window w in Current.Windows) w.Language = lang;
    }

    public static void Restart()
    {
        _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        _mutex = null;
        Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false });
        Current.Shutdown();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("Unhandled UI error", e.Exception);
        Dialogs.Error(ErrorText.For(e.Exception));
        e.Handled = true;
    }

    private static void SendToPrimary(string message)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", InstanceKey + ".Pipe", PipeDirection.Out);
            client.Connect(2000);
            using var writer = new StreamWriter(client);
            writer.WriteLine(message);
        }
        catch (Exception ex) { Log.Error("Cannot reach running instance", ex); }
    }

    private void StartPipeServer()
    {
        Task.Run(async () =>
        {
            while (true)
            {
                try
                {
                    await using var server = new NamedPipeServerStream(InstanceKey + ".Pipe", PipeDirection.In, 1,
                        PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    await server.WaitForConnectionAsync();
                    using var reader = new StreamReader(server);
                    var line = (await reader.ReadLineAsync())?.Trim();
                    if (string.IsNullOrEmpty(line)) continue;
                    await Dispatcher.InvokeAsync(async () =>
                    {
                        if (MainWindow is { } w)
                        {
                            if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
                            w.Activate();
                        }
                        if (line.StartsWith("examdesk:", StringComparison.OrdinalIgnoreCase))
                            await AppServices.Main.HandleJoinUriAsync(line);
                    });
                }
                catch (Exception ex)
                {
                    Log.Error("Instance pipe error", ex);
                    await Task.Delay(1000);
                }
            }
        });
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Closing the pooled connections checkpoints the WAL journal into the database file.
        try { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); } catch { }
        try { _mutex?.ReleaseMutex(); } catch (ApplicationException) { }
        base.OnExit(e);
    }
}
