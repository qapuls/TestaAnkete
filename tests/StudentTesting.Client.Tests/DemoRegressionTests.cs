using StudentTesting.Client.Services;
namespace StudentTesting.Client.Tests;

public sealed class DemoRegressionTests
{
    private static DemoWorkspace Create(out DemoWorkspaceStore store)
    {
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_e_sqlite3());
        store=new DemoWorkspaceStore(Path.Combine(Path.GetTempPath(),$"examiq-regression-{Guid.NewGuid()}.db"));
        var workspace=new DemoWorkspace(store);workspace.Initialize();return workspace;
    }

    [Fact]
    public void InvalidSubmissionDoesNotDestroyTheActiveAttemptAndMetadataUsesSnapshot()
    {
        var demo=Create(out var store);using(store) {
            var student=demo.GetDemoUserForRole(Roles.Student);
            var quiz=demo.CreateQuiz("Original title",10,1,false);
            var q=new QuizQuestion(Guid.NewGuid(),"Question","One","Two","Three","Four");demo.SaveQuestion(quiz.Id,q,"A");
            var active=demo.StartAttempt(quiz.Id,student.Id);
            Assert.Throws<InvalidOperationException>(()=>demo.SubmitAttempt(active,new Dictionary<Guid,string?> { [Guid.NewGuid()]="A" }));
            Assert.NotNull(demo.GetActiveAttempt(student.Id));
            demo.UpdateQuiz(quiz.Id,"Renamed",10,1,false);
            var result=demo.SubmitAttempt(active with { StartedAtUtc=DateTimeOffset.MinValue },new Dictionary<Guid,string?> { [q.Id]="A" });
            Assert.Equal("Original title",result.QuizTitle);Assert.Equal(active.StartedAtUtc,result.StartedAtUtc);Assert.Equal(1,result.Score);
            Assert.False(demo.CanStart(quiz.Id,student.Id));
        }
    }

    [Fact]
    public void InvitesAreStudentOnlyOneUseAndRespectExpiration()
    {
        var demo=Create(out var store);using(store) {
            var quiz=demo.AllQuizzes.First();var student=demo.GetDemoUserForRole(Roles.Student);
            Assert.Throws<InvalidOperationException>(()=>demo.CreateInvite(quiz.Id,0));
            var invite=demo.CreateInvite(quiz.Id,1);
            Assert.Throws<InvalidOperationException>(()=>demo.RedeemInvite(invite.Token,demo.GetDemoUserForRole(Roles.Teacher).Id));
            demo.RedeemInvite(invite.Token,student.Id);
            Assert.Throws<InvalidOperationException>(()=>demo.RedeemInvite(invite.Token,student.Id));
            var expired=demo.CreateInvite(quiz.Id,1);var snapshot=store.Load<DemoWorkspaceSnapshot>()!;
            snapshot.Invites[expired.Token]=snapshot.Invites[expired.Token] with { ExpiresAtUtc=DateTimeOffset.UtcNow.AddMinutes(-1) };store.Save(snapshot);
            var restored=new DemoWorkspace(store);restored.Initialize();
            Assert.Throws<InvalidOperationException>(()=>restored.RedeemInvite(expired.Token,student.Id));
            Assert.False(restored.CanStart(quiz.Id,Guid.NewGuid()));
        }
    }

    [Fact]
    public void ExpiredAttemptUsesSavedDraftAndRejectsFurtherEdits()
    {
        var demo=Create(out var store);using(store) {
            var student=demo.GetDemoUserForRole(Roles.Student);var quiz=demo.CreateQuiz("Deadline",1,1,false);
            var q=new QuizQuestion(Guid.NewGuid(),"Question","One","Two","Three","Four");demo.SaveQuestion(quiz.Id,q,"A");
            var attempt=demo.StartAttempt(quiz.Id,student.Id);demo.SaveAnswerDraft(attempt.AttemptId,new Dictionary<Guid,string?>{[q.Id]="B"});
            var snapshot=store.Load<DemoWorkspaceSnapshot>()!;var saved=snapshot.Attempts[attempt.AttemptId];
            snapshot.Attempts[attempt.AttemptId]=saved with { Attempt=saved.Attempt with { EndsAtUtc=DateTimeOffset.UtcNow.AddMinutes(-1) } };store.Save(snapshot);
            var restored=new DemoWorkspace(store);restored.Initialize();
            Assert.Throws<InvalidOperationException>(()=>restored.SaveAnswerDraft(attempt.AttemptId,new Dictionary<Guid,string?>{[q.Id]="A"}));
            var result=restored.SubmitAttempt(attempt,new Dictionary<Guid,string?>{[q.Id]="A"});Assert.Equal(0,result.Score);Assert.Equal("Two",result.Review[0].SelectedAnswer);
        }
    }

    [Fact]
    public void DuplicateMaximumLengthTitleAndQuestionDeletionDoNotBreakSampling()
    {
        var demo=Create(out var store);using(store) {
            var quiz=demo.CreateQuiz(new string('x',200),10,1,false);var q=new QuizQuestion(Guid.NewGuid(),"Question","One","Two","Three","Four");demo.SaveQuestion(quiz.Id,q,"A");
            demo.SaveRules(quiz.Id,new(QuestionLimit:1));var copy=demo.DuplicateQuiz(quiz.Id);Assert.True(copy.Title.Length<=200);
            demo.DeleteQuestion(quiz.Id,q.Id);Assert.Equal(0,demo.GetRules(quiz.Id).QuestionLimit);Assert.False(demo.CanStart(quiz.Id,demo.GetDemoUserForRole(Roles.Student).Id));
        }
    }
}
