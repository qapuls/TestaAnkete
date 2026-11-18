using System.IO;
using System.Text.Json;
using System.Windows;
using ExamDesk.Client;
using ExamDesk.Core.Contracts;
using ExamDesk.Desktop.ViewModels;
using Microsoft.Win32;

namespace ExamDesk.Desktop.Services;

public enum AppTheme { System, Light, Dark }
public enum ConnectionMode { Demo, Server }

/// <summary>Per-user preferences stored in %APPDATA%\ExamDesk\settings.json.</summary>
public sealed class AppSettings
{
    public string? Language { get; set; }
    public AppTheme Theme { get; set; } = AppTheme.System;
    public ConnectionMode Mode { get; set; } = ConnectionMode.Demo;
    public string ServerUrl { get; set; } = "https://";
    /// <summary>SHA-256 fingerprint of the school server certificate (own certificate, e.g. server reached by IP over ZeroTier).</summary>
    public string? ServerCertificatePin { get; set; }
    public string? LastUsername { get; set; }
    public double WindowWidth { get; set; }
    public double WindowHeight { get; set; }
    public bool WindowMaximized { get; set; }

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    /// <summary>True when the school server comes from server.json next to the program (users never see server settings).</summary>
    [System.Text.Json.Serialization.JsonIgnore] public static bool ServerManaged { get; private set; }

    private sealed record ManagedServerFile(string? Url, string? Pin);

    /// <summary>
    /// server.json beside ExamDesk.exe (written by the installer build: build-installer.ps1 -ServerUrl ... -ServerPin ...)
    /// pre-sets the school server, so ordinary users just sign in.
    /// </summary>
    private static void ApplyManagedServer(AppSettings settings)
    {
        try
        {
            var file = Path.Combine(AppContext.BaseDirectory, "server.json");
            if (!File.Exists(file)) return;
            var managed = JsonSerializer.Deserialize<ManagedServerFile>(File.ReadAllText(file), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (managed?.Url is not { Length: > 0 } url || !Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme != Uri.UriSchemeHttps) return;
            settings.ServerUrl = url;
            settings.ServerCertificatePin = RemoteBackend.NormalizePin(managed.Pin);
            ServerManaged = true;
        }
        catch (Exception ex) { Log.Error("server.json is not valid; it is ignored", ex); }
    }

    public static AppSettings Load()
    {
        var settings = new AppSettings();
        try
        {
            if (File.Exists(AppPaths.SettingsFile))
                settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(AppPaths.SettingsFile)) ?? new();
        }
        catch (Exception ex) { Log.Error("Settings file is corrupt; defaults are used", ex); }
        settings.Mode = Edition.Mode; // each edition works in exactly one mode
        if (Edition.IsFull) ApplyManagedServer(settings);
        return settings;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(AppPaths.SettingsFile)!);
            var tmp = AppPaths.SettingsFile + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
            File.Move(tmp, AppPaths.SettingsFile, overwrite: true);
        }
        catch (Exception ex) { Log.Error("Cannot save settings", ex); }
    }
}

public static class AppPaths
{
    public static string RoamingDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Edition.DataFolder);
    public static string LocalDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Edition.DataFolder);
    public static string SettingsFile => Path.Combine(RoamingDir, "settings.json");
    public static string DemoDatabase => Path.Combine(LocalDir, "examdesk-demo.db");
    public static string BackupDir => Path.Combine(LocalDir, "Backups");
    public static string LogDir => Path.Combine(LocalDir, "Logs");
    public static string LanguagesDir => Path.Combine(AppContext.BaseDirectory, "Languages");
}

/// <summary>Composition root shared by all view models.</summary>
public static class AppServices
{
    public static AppSettings Settings { get; set; } = new();
    public static IExamBackend Backend { get; set; } = null!;
    public static LocalBackupService? Backup { get; set; }
    /// <summary>Set when the local database was found damaged at start-up and repaired (shown once to the user).</summary>
    public static RepairResult? Repair { get; set; }
    public static MainViewModel Main { get; set; } = null!;

    /// <summary>Full edition: a usable https:// server address has been saved.</summary>
    public static bool ServerManaged => AppSettings.ServerManaged;
    public static bool ServerConfigured =>
        Uri.TryCreate(Settings.ServerUrl?.Trim(), UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps && u.Host.Length > 0;

    public static async Task<IExamBackend> CreateBackendAsync()
    {
        if (Edition.IsFull)
        {
            Backup = null;
            // Until the server address is entered the login screen asks for it; the placeholder is never contacted.
            return new RemoteBackend(ServerConfigured ? Settings.ServerUrl : "https://localhost", null, ServerConfigured ? Settings.ServerCertificatePin : null);
        }
        Backup = new LocalBackupService(AppPaths.DemoDatabase, AppPaths.BackupDir);
        try
        {
            Repair = Backup.RepairIfDamaged();
            if (Repair is not null) Log.Error($"Damaged database moved to {Repair.DamagedFile}; restored from {Repair.RestoredFrom ?? "(none, new database)"}", null);
        }
        catch (Exception ex) { Log.Error("Database check failed", ex); }
        var local = await LocalBackend.CreateAsync(AppPaths.DemoDatabase);
        try { Backup.RunScheduled(); } catch (Exception ex) { Log.Error("Scheduled backup failed", ex); }
        return local;
    }
}

public static class ThemeService
{
    public static bool IsDark { get; private set; }

    public static void Apply(AppTheme mode)
    {
        IsDark = mode == AppTheme.Dark || (mode == AppTheme.System && SystemPrefersDark());
        var uri = new Uri($"pack://application:,,,/ExamDesk;component/Themes/{(IsDark ? "Dark" : "Light")}.xaml");
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        var existing = dictionaries.FirstOrDefault(d => d.Source?.OriginalString.Contains("Themes/Light.xaml") == true
                                                        || d.Source?.OriginalString.Contains("Themes/Dark.xaml") == true);
        var fresh = new ResourceDictionary { Source = uri };
        if (existing is null) dictionaries.Insert(0, fresh);
        else dictionaries[dictionaries.IndexOf(existing)] = fresh;
    }

    private static bool SystemPrefersDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
        catch { return false; }
    }
}

public static class Log
{
    private static readonly object Sync = new();

    public static void Info(string message) => Write("INFO", message, null);
    public static void Error(string message, Exception? ex = null) => Write("ERROR", message, ex);

    private static void Write(string level, string message, Exception? ex)
    {
        try
        {
            lock (Sync)
            {
                Directory.CreateDirectory(AppPaths.LogDir);
                var file = Path.Combine(AppPaths.LogDir, $"app-{DateTime.Now:yyyyMMdd}.log");
                File.AppendAllText(file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{level}] {message}{(ex is null ? "" : Environment.NewLine + ex)}{Environment.NewLine}");
                // Keep 30 days of local logs.
                foreach (var old in Directory.GetFiles(AppPaths.LogDir, "app-*.log").Where(f => File.GetLastWriteTime(f) < DateTime.Now.AddDays(-30)))
                    File.Delete(old);
            }
        }
        catch { /* logging must never crash the app */ }
    }
}

public static class ErrorText
{
    public static string For(Exception ex) => ex switch
    {
        ApiException api when api.Code == ApiErrorCode.PasswordPolicy && api.Detail is { } d =>
            L.T("Error.PasswordPolicy") + Environment.NewLine + string.Join(Environment.NewLine, d.Split(';').Select(k => "• " + L.T(k))),
        ApiException { Code: ApiErrorCode.Validation, Detail: { } d } => ValidationText(d),
        ApiException { Code: ApiErrorCode.Conflict, Detail: { } d } when Has("Conflict." + d) => L.T("Conflict." + d),
        ApiException { Code: ApiErrorCode.ActiveAttemptExists, Detail: { } d } => L.F("Error.ActiveAttemptExistsNamed", d),
        ApiException api => L.T($"Error.{api.Code}"),
        _ => L.T("Error.Unexpected") + Environment.NewLine + ex.Message
    };

    private static bool Has(string key) => L.T(key) != key;

    /// <summary>Server validation codes ("Title", "Question 3: NoCorrect") as plain sentences in the user's language.</summary>
    private static string ValidationText(string detail)
    {
        var m = System.Text.RegularExpressions.Regex.Match(detail, @"^Question (\d+): (\w+)$");
        if (m.Success && Has("Validation.Question." + m.Groups[2].Value))
            return L.F("Validation.Question." + m.Groups[2].Value, m.Groups[1].Value);
        return Has("Validation." + detail)
            ? L.T("Validation." + detail)
            : L.T("Error.Validation") + " " + L.F("Error.ValidationField", detail);
    }
}
