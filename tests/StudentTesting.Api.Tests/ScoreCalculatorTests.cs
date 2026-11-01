using StudentTesting.Api.Domain;

namespace StudentTesting.Api.Tests;

public sealed class ScoreCalculatorTests
{
    [Fact]
    public void CountsOnlyMatchingSubmittedAnswers()
    {
        var answers = new[]
        {
            CreateAnswer("A", "A"),
            CreateAnswer("B", "D"),
            CreateAnswer(null, "C")
        };

        Assert.Equal(1, ScoreCalculator.CountCorrect(answers));
    }

    private static AttemptAnswer CreateAnswer(string? selected, string correct) => new()
    {
        AttemptId = Guid.NewGuid(),
        QuestionId = Guid.NewGuid(),
        SnapshotQuestionText = "Question",
        SnapshotOptionA = "A",
        SnapshotOptionB = "B",
        SnapshotOptionC = "C",
        SnapshotOptionD = "D",
        SnapshotCorrectOption = correct,
        SelectedOption = selected
    };
}
