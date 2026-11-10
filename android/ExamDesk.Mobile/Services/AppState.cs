using ExamDesk.Client;
using ExamDesk.Core.Contracts;

namespace ExamDesk.Mobile.Services;

/// <summary>
/// Connection and preferences. Demo mode keeps its own database on the phone (works offline);
/// server mode talks to the same central ExamDesk server as the desktop app (HTTPS REST).
/// </summary>
public static class AppState
{
    public static IExamBackend? Backend { get; private set; }

    public static bool UseServer
    {
        get => Preferences.Get("server.use", false);
        set => Preferences.Set("server.use", value);
    }

    public static string ServerUrl
    {
        get => Preferences.Get("server.url", "https://");
        set => Preferences.Set("server.url", value);
    }

    public static string LastUsername
    {
        get => Preferences.Get("login.last", "");
        set => Preferences.Set("login.last", value);
    }

    /// <summary>"system", "light" or "dark".</summary>
    public static string Theme
    {
        get => Preferences.Get("theme", "system");
        set { Preferences.Set("theme", value); ApplyTheme(); }
    }

    public static void ApplyTheme()
    {
        if (Application.Current is null) return;
        Application.Current.UserAppTheme = Theme switch { "light" => AppTheme.Light, "dark" => AppTheme.Dark, _ => AppTheme.Unspecified };
    }

    public static string DemoDatabase => Path.Combine(FileSystem.AppDataDirectory, "examdesk-demo.db");

    public static async Task<IExamBackend> ConnectAsync()
    {
        if (Backend is not null) return Backend;
        if (UseServer && Uri.TryCreate(ServerUrl, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
            Backend = new RemoteBackend(ServerUrl);
        else
            Backend = await Task.Run(() => LocalBackend.CreateAsync(DemoDatabase));
        return Backend;
    }

    /// <summary>Forget the current backend (after changing the connection settings).</summary>
    public static void Reset()
    {
        (Backend as IDisposable)?.Dispose();
        Backend = null;
    }

    public static IExamBackend Api => Backend ?? throw new InvalidOperationException("Not connected");
}
