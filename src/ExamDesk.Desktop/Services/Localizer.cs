using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows.Data;
using System.Windows.Markup;

namespace ExamDesk.Desktop.Services;

public sealed record LanguageInfo(string Code, string Name, string Culture);

/// <summary>
/// UI translations loaded from Languages/*.json next to the executable. Adding a language = adding a file;
/// no code changes. Bindings to the indexer refresh instantly when the language changes.
/// </summary>
public sealed class Localizer : INotifyPropertyChanged
{
    /// <summary>Windows regional format as it was before the UI language changed the thread culture (CSV separators etc.).</summary>
    public static CultureInfo Regional { get; } = CultureInfo.CurrentCulture;

    public static Localizer Instance { get; } = new();

    private readonly Dictionary<string, Dictionary<string, string>> _languages = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _current = new();
    private Dictionary<string, string> _fallback = new();

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? LanguageChanged;

    public List<LanguageInfo> Available { get; } = new();
    public string CurrentCode { get; private set; } = "en";
    public CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo("en-GB");

    public string this[string key] => T(key);

    public void Load(string folder)
    {
        _languages.Clear();
        Available.Clear();
        if (!Directory.Exists(folder)) return;
        foreach (var file in Directory.GetFiles(folder, "*.json").OrderBy(f => f))
        {
            try
            {
                var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file)) ?? new();
                var code = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
                _languages[code] = dict;
                Available.Add(new LanguageInfo(code, dict.GetValueOrDefault("_meta.name", code.ToUpperInvariant()),
                    dict.GetValueOrDefault("_meta.culture", code)));
            }
            catch (Exception ex) { Log.Error($"Cannot load language file {file}", ex); }
        }
        _fallback = _languages.GetValueOrDefault("en") ?? new();
    }

    /// <summary>Language matching the Windows UI language when supported, otherwise English.</summary>
    public string DetectSystemLanguage()
    {
        var sys = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
        return _languages.ContainsKey(sys) ? sys : "en";
    }

    public void SetLanguage(string code)
    {
        if (!_languages.TryGetValue(code, out var dict)) { code = "en"; dict = _fallback; }
        CurrentCode = code;
        _current = dict;
        var info = Available.FirstOrDefault(l => l.Code == code);
        try { Culture = CultureInfo.GetCultureInfo(info?.Culture ?? code); } catch (CultureNotFoundException) { Culture = CultureInfo.InvariantCulture; }
        CultureInfo.CurrentUICulture = Culture;
        CultureInfo.CurrentCulture = Culture;
        CultureInfo.DefaultThreadCurrentCulture = Culture;
        CultureInfo.DefaultThreadCurrentUICulture = Culture;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    public string T(string key) =>
        _current.TryGetValue(key, out var v) ? v : _fallback.TryGetValue(key, out var f) ? f : key;

    public string F(string key, params object?[] args)
    {
        try { return string.Format(Culture, T(key), args); }
        catch (FormatException) { return T(key); }
    }
}

/// <summary>Shortcut for code: L.T("key"), L.F("key", args).</summary>
public static class L
{
    public static string T(string key) => Localizer.Instance.T(key);
    public static string F(string key, params object?[] args) => Localizer.Instance.F(key, args);
}

/// <summary>XAML: Text="{loc:Loc Login.Title}" — live-updating translated text.</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class LocExtension : MarkupExtension
{
    public LocExtension() { }
    public LocExtension(string key) => Key = key;

    [ConstructorArgument("key")]
    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Key}]") { Source = Localizer.Instance, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider);
}
