using System.Globalization;
using System.Reflection;
using System.Text.Json;
using ExamDesk.Core.Contracts;

namespace ExamDesk.Mobile.Services;

/// <summary>
/// Translations shared with the desktop app (Languages/*.json embedded in the APK).
/// The phone language is used on first start (lv / ru, otherwise English); the user can change it in Settings.
/// </summary>
public static class Loc
{
    public static readonly (string Code, string Name)[] Languages = { ("lv", "Latviešu"), ("en", "English"), ("ru", "Русский") };

    private static readonly Dictionary<string, Dictionary<string, string>> Cache = new();
    private static Dictionary<string, string> _current = new();
    private static Dictionary<string, string> _fallback = new();

    public static string Code { get; private set; } = "en";
    public static CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo("en-GB");

    public static void Init()
    {
        _fallback = Load("en");
        var saved = Preferences.Get("lang", "");
        if (string.IsNullOrEmpty(saved))
        {
            var sys = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            saved = sys is "lv" or "ru" ? sys : "en";
        }
        Set(saved, persist: false);
    }

    public static void Set(string code, bool persist = true)
    {
        Code = code;
        _current = Load(code);
        Culture = CultureInfo.GetCultureInfo(code switch { "lv" => "lv-LV", "ru" => "ru-RU", _ => "en-GB" });
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = Culture;
        if (persist) Preferences.Set("lang", code);
    }

    public static string T(string key) =>
        _current.TryGetValue(key, out var v) || _fallback.TryGetValue(key, out v) ? v : key;

    public static string F(string key, params object?[] args)
    {
        try { return string.Format(Culture, T(key), args); }
        catch (FormatException) { return T(key); }
    }

    public static string Enum(object value) => T($"Enum.{value.GetType().Name}.{value}");

    public static string Error(Exception ex) => ex switch
    {
        ApiException { Code: ApiErrorCode.PasswordPolicy, Detail: { } d } =>
            T("Error.PasswordPolicy") + "\n" + string.Join("\n", d.Split(';').Select(k => "• " + T(k))),
        ApiException { Code: ApiErrorCode.Validation, Detail: { } d } => ValidationText(d),
        ApiException { Code: ApiErrorCode.Conflict, Detail: { } d } when Has("Conflict." + d) => T("Conflict." + d),
        ApiException { Code: ApiErrorCode.ActiveAttemptExists, Detail: { } d } => F("Error.ActiveAttemptExistsNamed", d),
        ApiException api => T($"Error.{api.Code}"),
        HttpRequestException or TaskCanceledException => T("Error.ServerUnavailable"),
        _ => T("Error.Unexpected") + "\n" + ex.Message
    };

    private static bool Has(string key) => T(key) != key;

    /// <summary>Server validation codes ("Title", "Question 3: NoCorrect") as plain sentences.</summary>
    private static string ValidationText(string detail)
    {
        var m = System.Text.RegularExpressions.Regex.Match(detail, @"^Question (\d+): (\w+)$");
        if (m.Success && Has("Validation.Question." + m.Groups[2].Value))
            return F("Validation.Question." + m.Groups[2].Value, m.Groups[1].Value);
        return Has("Validation." + detail) ? T("Validation." + detail) : T("Error.Validation") + " " + F("Error.ValidationField", detail);
    }

    private static Dictionary<string, string> Load(string code)
    {
        if (Cache.TryGetValue(code, out var cached)) return cached;
        var result = new Dictionary<string, string>();
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"Languages.{code}.json");
            if (stream is not null)
            {
                var doc = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(stream) ?? new();
                foreach (var (k, v) in doc)
                    if (v.ValueKind == JsonValueKind.String) result[k] = v.GetString() ?? "";
            }
        }
        catch { /* missing language file: fall back to English */ }
        Cache[code] = result;
        return result;
    }
}
