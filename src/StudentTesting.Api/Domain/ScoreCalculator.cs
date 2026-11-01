namespace StudentTesting.Api.Domain;

public static class ScoreCalculator
{
    public static int CountCorrect(IEnumerable<AttemptAnswer> answers) =>
        answers.Count(answer =>
            string.Equals(answer.SelectedOption, answer.SnapshotCorrectOption, StringComparison.Ordinal));
}
