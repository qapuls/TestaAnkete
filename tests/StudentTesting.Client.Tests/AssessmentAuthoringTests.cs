using StudentTesting.Client.Services;

namespace StudentTesting.Client.Tests;

public sealed class AssessmentAuthoringTests
{
    private static string NewPath()
    {
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_e_sqlite3());
        return Path.Combine(Path.GetTempPath(), $"examiq-authoring-{Guid.NewGuid()}.db");
    }

    [Fact]
    public void NewAssessmentIsEmptyAndCannotBeStartedUntilAuthored()
    {
        using var store = new DemoWorkspaceStore(NewPath()); var demo=new DemoWorkspace(store); demo.Initialize();
        var quiz=demo.CreateQuiz("Empty assessment",10,1,false);
        Assert.Empty(demo.GetQuestions(quiz.Id)); Assert.Equal(0,quiz.QuestionCount);
        Assert.False(demo.CanStart(quiz.Id,demo.GetDemoUserForRole(Roles.Student).Id));
    }

    [Fact]
    public void MixedTypesAreGradedAgainstTheSnapshotAfterEditingAndRestart()
    {
        var path=NewPath(); Guid quizId; Guid attemptId; Guid studentId;
        Dictionary<Guid,string?> answers;
        using(var store=new DemoWorkspaceStore(path)) {
            var demo=new DemoWorkspace(store);demo.Initialize(); studentId=demo.GetDemoUserForRole(Roles.Student).Id;
            var quiz=demo.CreateQuiz("Mixed types",10,2,false); quizId=quiz.Id;
            var questions=new[] {
                new QuizQuestion(Guid.NewGuid(),"One?","Correct","Wrong 1","Wrong 2","Wrong 3"),
                new QuizQuestion(Guid.NewGuid(),"Several?","Right 1","Wrong 1","Right 2","Wrong 2","MultipleChoice"),
                new QuizQuestion(Guid.NewGuid(),"True?","True","False","","","TrueFalse"),
                new QuizQuestion(Guid.NewGuid(),"Term?","","","","","ShortAnswer")
            };
            var keys=new[] {"A","A,C","B","DOI"};
            for(var i=0;i<questions.Length;i++)demo.SaveQuestion(quizId,questions[i],keys[i]);
            demo.SaveRules(quizId,new("Custom instructions",true,true,0));
            var attempt=demo.StartAttempt(quizId,studentId);attemptId=attempt.AttemptId;
            answers=attempt.Questions.ToDictionary(q=>q.Id,q=>(string?)(q.Kind switch {
                "ShortAnswer"=>"  doi  ", "TrueFalse"=>"B",
                "MultipleChoice"=>string.Join(",",new[]{q.OptionA,q.OptionB,q.OptionC,q.OptionD}.Select((v,i)=>(v,i)).Where(x=>x.v.StartsWith("Right")).Select(x=>((char)('A'+x.i)).ToString()).Reverse()),
                _=>((char)('A'+Array.IndexOf(new[]{q.OptionA,q.OptionB,q.OptionC,q.OptionD},"Correct"))).ToString()
            }));
            demo.SaveAnswerDraft(attemptId,answers);
            // Changes to the live question bank must not alter grading of an in-progress attempt.
            demo.SaveQuestion(quizId,questions[0] with { Text="Changed after starting" },"D");
            demo.DeleteQuestion(quizId,questions[1].Id);
        }
        using(var store=new DemoWorkspaceStore(path)) {
            var demo=new DemoWorkspace(store);demo.Initialize();
            Assert.Equal("Custom instructions",demo.GetRules(quizId).Instructions);
            var active=demo.GetActiveAttempt(studentId)!;Assert.Equal(attemptId,active.AttemptId);
            var result=demo.SubmitAttempt(active,answers);Assert.Equal(4,result.Score);Assert.Equal(4,result.QuestionCount);
            Assert.Contains(result.Review,q=>q.Question=="One?");
            Assert.All(result.Review,q=>Assert.True(q.IsCorrect));
        }
    }

    [Fact]
    public void DuplicationSamplingOrderingAndValidationPreserveIndependentQuestions()
    {
        using var store=new DemoWorkspaceStore(NewPath());var demo=new DemoWorkspace(store);demo.Initialize();
        var quiz=demo.CreateQuiz("Bank",10,5,false);
        var ids=new List<Guid>();
        for(var i=0;i<6;i++) { var id=Guid.NewGuid();ids.Add(id);demo.SaveQuestion(quiz.Id,new(id,$"Question {i}","A","B","C","D"),"A"); }
        Assert.Throws<InvalidOperationException>(()=>demo.SaveRules(quiz.Id,new(QuestionLimit:7)));
        Assert.Throws<InvalidOperationException>(()=>demo.SaveQuestion(quiz.Id,new(Guid.NewGuid(),"Invalid","A","B","C","D"),"Z"));
        Assert.Throws<InvalidOperationException>(()=>demo.SaveQuestion(quiz.Id,new(Guid.NewGuid(),"Invalid multiple key","A","B","C","D","MultipleChoice"),"AB"));
        demo.MoveQuestion(quiz.Id,ids[1],-1);Assert.Equal(ids[1],demo.GetQuestions(quiz.Id)[0].Id);
        demo.SaveRules(quiz.Id,new(ShuffleQuestions:true,ShuffleAnswers:true,QuestionLimit:3));
        var copy=demo.DuplicateQuiz(quiz.Id);Assert.Equal(6,copy.QuestionCount);Assert.Equal(3,demo.GetRules(copy.Id).QuestionLimit);
        Assert.Empty(demo.GetQuestions(quiz.Id).Select(q=>q.Id).Intersect(demo.GetQuestions(copy.Id).Select(q=>q.Id)));
        var student=demo.GetDemoUserForRole(Roles.Student);
        var attempt=demo.StartAttempt(copy.Id,student.Id);Assert.Equal(3,attempt.Questions.Count);Assert.Equal(3,attempt.Questions.Select(q=>q.Id).Distinct().Count());
        demo.DeleteQuestion(quiz.Id,ids[0]);Assert.Equal(6,demo.GetQuestions(copy.Id).Count);
    }
}
