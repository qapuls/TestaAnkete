using System.Text.Json;

namespace ExamDesk.Tests;

/// <summary>
/// The translation files are shared by the desktop and Android apps. A single malformed file makes the whole UI
/// show raw keys, so they are parsed here with the same strict parser the apps use.
/// </summary>
public class LanguageFileTests
{
    private static string LanguagesDir()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "ExamDesk.sln"))) dir = Path.GetDirectoryName(dir);
        return Path.Combine(dir ?? throw new DirectoryNotFoundException("solution root"), "src", "ExamDesk.Desktop", "Languages");
    }

    private static Dictionary<string, string> Load(string code) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(LanguagesDir(), code + ".json")))!;

    [Theory]
    [InlineData("lv")]
    [InlineData("ru")]
    public void Translations_parse_and_cover_every_english_key(string code)
    {
        var en = Load("en");
        var other = Load(code);
        var missing = en.Keys.Where(k => !k.StartsWith("_meta") && !other.ContainsKey(k)).ToList();
        Assert.True(missing.Count == 0, $"{code}.json is missing: {string.Join(", ", missing)}");
        var extra = other.Keys.Where(k => !k.StartsWith("_meta") && !en.ContainsKey(k)).ToList();
        Assert.True(extra.Count == 0, $"{code}.json has keys that English does not: {string.Join(", ", extra)}");

        // Placeholders such as {0} must match, otherwise string.Format throws or shows wrong data.
        foreach (var (key, text) in en)
        {
            var expected = System.Text.RegularExpressions.Regex.Matches(text, @"\{\d").Select(m => m.Value).Distinct().OrderBy(x => x);
            var actual = System.Text.RegularExpressions.Regex.Matches(other[key], @"\{\d").Select(m => m.Value).Distinct().OrderBy(x => x);
            Assert.True(expected.SequenceEqual(actual), $"{code}.json '{key}' placeholders differ");
        }
    }
}
