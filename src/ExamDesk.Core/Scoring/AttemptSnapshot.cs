using System.Text.Json;

namespace ExamDesk.Core.Scoring;

public sealed class SnapshotOption
{
    public int Id { get; set; }
    public string Text { get; set; } = "";
    public bool IsCorrect { get; set; }
}

public sealed class SnapshotQuestion
{
    public int QuestionId { get; set; }
    public string ExternalId { get; set; } = "";
    public string Text { get; set; } = "";
    public string? Category { get; set; }
    public string? Explanation { get; set; }
    public List<SnapshotOption> Options { get; set; } = new();

    public bool IsMultiple => Options.Count(o => o.IsCorrect) > 1;
}

/// <summary>The exact question set (order, options and correct answers) a student received.</summary>
public sealed class AttemptSnapshot
{
    public List<SnapshotQuestion> Questions { get; set; } = new();

    public string ToJson() => JsonSerializer.Serialize(this);
    public static AttemptSnapshot FromJson(string json) => JsonSerializer.Deserialize<AttemptSnapshot>(json) ?? new AttemptSnapshot();
}

public sealed record ScoreResult(int Correct, int Incorrect, int Unanswered, int Total, double Percent, bool? Passed);

public static class ScoreCalculator
{
    /// <summary>A question counts as correct only when the selected set equals the correct set exactly.</summary>
    public static bool IsCorrect(SnapshotQuestion question, IReadOnlyCollection<int>? selected)
    {
        if (selected is null || selected.Count == 0) return false;
        var correct = question.Options.Where(o => o.IsCorrect).Select(o => o.Id).ToHashSet();
        return correct.Count > 0 && correct.SetEquals(selected);
    }

    public static ScoreResult Calculate(AttemptSnapshot snapshot, IReadOnlyDictionary<int, int[]> answers, double? passThreshold)
    {
        var total = snapshot.Questions.Count;
        int correct = 0, unanswered = 0;
        foreach (var q in snapshot.Questions)
        {
            answers.TryGetValue(q.QuestionId, out var sel);
            if (sel is null || sel.Length == 0) unanswered++;
            else if (IsCorrect(q, sel)) correct++;
        }
        var percent = total == 0 ? 0 : Math.Round(correct * 100.0 / total, 1);
        bool? passed = passThreshold is null ? null : percent >= passThreshold.Value;
        return new ScoreResult(correct, total - correct, unanswered, total, percent, passed);
    }

    public static int[] ParseIds(string? csv) =>
        string.IsNullOrWhiteSpace(csv)
            ? Array.Empty<int>()
            : csv.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();

    public static string FormatIds(IEnumerable<int> ids) => string.Join(',', ids.Distinct().OrderBy(i => i));
}
