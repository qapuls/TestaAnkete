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

    /// <summary>SHA-256 fingerprint of the school server's own certificate (server reached by IP, e.g. over ZeroTier).</summary>
    public static string? ServerPin
    {
        get => Preferences.Get("server.pin", (string?)null);
        set { if (value is null) Preferences.Remove("server.pin"); else Preferences.Set("server.pin", value); }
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
        // One shared task: the login screen starts it early (the demo database is created in the background
        // while the user types), the sign-in button simply awaits the same task.
        var task = _connecting ??= CreateAsync();
        try
        {
            var result = await task;
            // Connection settings changed while this was starting: use the new settings instead.
            if (!ReferenceEquals(_connecting, task)) return await ConnectAsync();
            Backend = result;
            return result;
        }
        catch
        {
            if (ReferenceEquals(_connecting, task)) _connecting = null; // allow a retry
            throw;
        }
    }

    private static Task<IExamBackend>? _connecting;

    private static async Task<IExamBackend> CreateAsync()
    {
        if (UseServer && Uri.TryCreate(ServerUrl, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
            return new RemoteBackend(ServerUrl, null, ServerPin);
        return await Task.Run(() => LocalBackend.CreateAsync(DemoDatabase));
    }

    /// <summary>Starts connecting in the background; errors are reported later by <see cref="ConnectAsync"/>.</summary>
    public static void Prewarm() => _ = ConnectAsync().ContinueWith(t => _ = t.Exception, TaskScheduler.Default);

    /// <summary>Forget the current backend (after changing the connection settings).</summary>
    public static void Reset()
    {
        (Backend as IDisposable)?.Dispose();
        Backend = null;
        _connecting = null;
    }

    public static IExamBackend Api => Backend ?? throw new InvalidOperationException("Not connected");
}
