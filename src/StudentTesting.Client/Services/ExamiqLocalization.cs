using System.Globalization;

namespace StudentTesting.Client.Services;

public static class ExamiqLocalization
{
    public static IReadOnlyList<string> SupportedLanguages { get; } = ["EN", "LV", "RU"];

    public static string CurrentLanguage { get; private set; } = "EN";

    public static void Initialize()
    {
        var savedLanguage = Preferences.Default.Get("ui-language", string.Empty);
        if (string.IsNullOrWhiteSpace(savedLanguage))
        {
            var languageFile = Path.Combine(AppContext.BaseDirectory, "initial-language.txt");
            if (File.Exists(languageFile)) {
                var installedLanguage = File.ReadAllText(languageFile).Trim();
                if (SupportedLanguages.Contains(installedLanguage)) { SetLanguage(installedLanguage); return; }
            }
            var systemLanguage = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            savedLanguage = systemLanguage switch
            {
                "lv" => "LV",
                "ru" => "RU",
                _ => "EN"
            };
            Preferences.Default.Set("ui-language", savedLanguage);
        }
        SetLanguage(savedLanguage);
    }

    public static void SetLanguage(string language)
    {
        CurrentLanguage = SupportedLanguages.Contains(language, StringComparer.Ordinal) ? language : "EN";
        Preferences.Default.Set("ui-language", CurrentLanguage);
        var cultureName = CurrentLanguage switch
        {
            "LV" => "lv-LV",
            "RU" => "ru-RU",
            _ => "en-US"
        };
        var culture = CultureInfo.GetCultureInfo(cultureName);
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    public static string LanguageLabel(string language) => language switch
    {
        "LV" => "Latviešu",
        "RU" => "Русский",
        _ => "English"
    };

    public static string Translate(string text) => LocalizationCatalog.Localize(text, CurrentLanguage);
    public static string Format(string template, params object?[] args) => string.Format(CultureInfo.CurrentCulture, Translate(template), args);
}
