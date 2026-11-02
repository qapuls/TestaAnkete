using StudentTesting.Client.Services;

namespace StudentTesting.Client.Tests;

public sealed class DemoScenarioTests
{
    [Fact]
    public void SeedHistoryHasConsistentScoresAndAPlayableStudentAssignment()
    {
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_e_sqlite3());
        var path = Path.Combine(Path.GetTempPath(), $"examiq-scenario-{Guid.NewGuid()}.db");
        try
        {
            using var store = new DemoWorkspaceStore(path);
            var demo = new DemoWorkspace(store);
            demo.Initialize();
            var student = demo.GetDemoUserForRole(Roles.Student);
            Assert.NotEmpty(demo.GetResults(student.Id));
            foreach (var result in demo.Results)
            {
                Assert.Equal(result.Review.Count, result.QuestionCount);
                Assert.Equal(result.Review.Count(r => r.IsCorrect), result.Score);
            }
            var quiz = demo.GetAvailableQuizzes(student.Id).First(q => demo.CanStart(q.Id, student.Id));
            var attempt = demo.StartAttempt(quiz.Id, student.Id);
            Assert.NotEmpty(attempt.Questions);
            Assert.False(demo.CanStart(quiz.Id, student.Id));
            var resultId = demo.SubmitAttempt(attempt, new Dictionary<Guid, string?>()).AttemptId;
            Assert.NotNull(demo.GetResult(resultId));
            Assert.Throws<InvalidOperationException>(() => demo.SubmitAttempt(attempt, new Dictionary<Guid, string?>()));
        }
        finally
        {
            foreach (var suffix in new[] { "", "-wal", "-shm", "-journal" })
                if (File.Exists(path + suffix)) File.Delete(path + suffix);
        }
    }
}
