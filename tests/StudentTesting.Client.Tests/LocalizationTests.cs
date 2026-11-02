using StudentTesting.Client.Services;
namespace StudentTesting.Client.Tests;

public sealed class LocalizationTests
{
    [Theory]
    [InlineData("LV","Rules & access","Noteikumi un piekļuve")]
    [InlineData("RU","Rules & access","Правила и доступ")]
    [InlineData("EN","Rules & access","Rules & access")]
    [InlineData("DE","Rules & access","Rules & access")]
    [InlineData("LV","3 questions  ·  15 min  ·  Up to 2 attempt(s)","3 jautājumi · 15 min · Līdz 2 mēģinājumiem")]
    [InlineData("RU","You answered 2 out of 4 questions correctly.","Вы правильно ответили на 2 из 4 вопросов.")]
    [InlineData("RU","Answer C","Ответ C")]
    [InlineData("LV","Selected answer: DOI","Izvēlētā atbilde: DOI")]
    public void TranslatesExactAndDynamicUiWithoutCorruptingValues(string lang,string source,string expected) =>
        Assert.Equal(expected,LocalizationCatalog.Localize(source,lang));

    [Theory]
    [InlineData("LV")]
    [InlineData("RU")]
    public void HandlesShortAndUnrecognizedTextWithoutThrowing(string lang)
    {
        foreach(var text in new[] { "", "a", "1  ·  x  ·  Up to 2 attempt(s)", "Student-created question", "2 / 3 correct  ·  01.11.2026", "You answered correctly to 10 out of 20 questions." })
            Assert.NotNull(LocalizationCatalog.Localize(text,lang));
    }
}
