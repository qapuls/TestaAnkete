using System.Reflection;
using System.Text.RegularExpressions;
using StudentTesting.Client.Services;
namespace StudentTesting.Client.Tests;

public sealed class TranslationCatalogIntegrityTests
{
    [Fact]
    public void EveryCatalogEntryHasBothLanguagesAndPreservesFormatParameters()
    {
        var fields=typeof(LocalizationCatalog).GetFields(BindingFlags.NonPublic|BindingFlags.Static);
        var entries=fields.Where(f=>f.FieldType==typeof(IReadOnlyDictionary<string,(string,string)>))
            .SelectMany(f=>(IReadOnlyDictionary<string,(string Lv,string Ru)>)f.GetValue(null)!).ToArray();
        Assert.True(entries.Length>300);
        string[] Slots(string value)=>Regex.Matches(value,@"\{\d+\}").Select(m=>m.Value).Order().ToArray();
        foreach(var (key,translation) in entries) {
            Assert.False(string.IsNullOrWhiteSpace(translation.Lv),key);Assert.False(string.IsNullOrWhiteSpace(translation.Ru),key);
            // The legacy English plural suffix is intentionally absent in Latvian/Russian.
            var expected=key=="Based on {0} submitted test{1}." ? new[] { "{0}" } : Slots(key);
            Assert.True(expected.SequenceEqual(Slots(translation.Lv)),"LV: "+key+" => "+translation.Lv);
            Assert.True(expected.SequenceEqual(Slots(translation.Ru)),"RU: "+key+" => "+translation.Ru);
        }
    }
}
