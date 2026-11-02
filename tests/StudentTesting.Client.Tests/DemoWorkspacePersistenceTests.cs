using StudentTesting.Client.Services;

namespace StudentTesting.Client.Tests;

public sealed class DemoWorkspacePersistenceTests
{
    static DemoWorkspacePersistenceTests() =>
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_e_sqlite3());

    [Fact]
    public void PersistsAccountsTestsInvitationsAndCompletedResults()
    {
        var path = NewDatabasePath();
        Guid studentId;
        Guid quizId;
        Guid resultId;

        using (var store = new DemoWorkspaceStore(path))
        {
            var workspace = new DemoWorkspace(store);
            workspace.Initialize();
            var student = workspace.Authenticate("student.demo@demo.invalid", "DemoStudent2026!")!;
            var quiz = workspace.CreateQuiz("Persistence check", 10, 1, true);
            workspace.SaveQuestion(quiz.Id, new QuizQuestion(Guid.NewGuid(), "Saved question", "One", "Two", "Three", "Four"), "A");
            var invitation = workspace.CreateInvite(quiz.Id, 60);
            workspace.RedeemInvite(invitation.Token, student.Id);
            var attempt = workspace.StartAttempt(quiz.Id, student.Id);
            var result = workspace.SubmitAttempt(attempt, new Dictionary<Guid, string?>());

            studentId = student.Id;
            quizId = quiz.Id;
            resultId = result.AttemptId;
            workspace.AddUser("New Demo Learner", "new.learner@demo.invalid", Roles.Student, "SecureDemo2026!");
        }

        using (var store = new DemoWorkspaceStore(path))
        {
            var restored = new DemoWorkspace(store);
            restored.Initialize();

            Assert.Contains(restored.Users, user => user.Email == "new.learner@demo.invalid");
            Assert.Contains(restored.AllQuizzes, quiz => quiz.Id == quizId);
            Assert.Contains(restored.Results, result => result.AttemptId == resultId);
            Assert.Equal(studentId, restored.Authenticate("student.demo@demo.invalid", "DemoStudent2026!")!.Id);
        }

        DeleteDatabaseFiles(path);
    }

    [Fact]
    public void RestoresAnActiveAttemptAndItsAnswerDraft()
    {
        var path = NewDatabasePath();
        Guid studentId;
        Guid attemptId;
        var selectedAnswers = new Dictionary<Guid, string?>();

        using (var store = new DemoWorkspaceStore(path))
        {
            var workspace = new DemoWorkspace(store);
            workspace.Initialize();
            var student = workspace.Authenticate("student.demo@demo.invalid", "DemoStudent2026!")!;
            var quiz = workspace.AllQuizzes.First();
            var invitation = workspace.CreateInvite(quiz.Id, 60);
            workspace.RedeemInvite(invitation.Token, student.Id);
            var attempt = workspace.StartAttempt(quiz.Id, student.Id);
            selectedAnswers[attempt.Questions[0].Id] = "A";
            workspace.SaveAnswerDraft(attempt.AttemptId, selectedAnswers);
            studentId = student.Id;
            attemptId = attempt.AttemptId;
        }

        using (var store = new DemoWorkspaceStore(path))
        {
            var restored = new DemoWorkspace(store);
            restored.Initialize();
            var attempt = restored.GetActiveAttempt(studentId);

            Assert.NotNull(attempt);
            Assert.Equal(attemptId, attempt.AttemptId);
            Assert.Equal("A", attempt.Questions[0].SelectedOption);

            var answers = attempt.Questions.ToDictionary(question => question.Id, question => question.SelectedOption);
            var result = restored.SubmitAttempt(attempt, answers);
            Assert.Equal(1, result.Score);
        }

        using (var store = new DemoWorkspaceStore(path))
        {
            var restored = new DemoWorkspace(store);
            restored.Initialize();
            Assert.Contains(restored.Results, result => result.AttemptId == attemptId);
            Assert.Null(restored.GetActiveAttempt(studentId));
        }

        DeleteDatabaseFiles(path);
    }

    private static string NewDatabasePath() =>
        Path.Combine(Path.GetTempPath(), $"examiq-demo-test-{Guid.NewGuid():N}.db");

    private static void DeleteDatabaseFiles(string path)
    {
        if (File.Exists(path))
            File.Delete(path);
        if (File.Exists(path + "-wal"))
            File.Delete(path + "-wal");
        if (File.Exists(path + "-shm"))
            File.Delete(path + "-shm");
    }
}
