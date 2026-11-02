using StudentTesting.Client.Services;

namespace StudentTesting.Client;

public partial class MainPage
{
    private void RenderAssessmentLibrary(IReadOnlyList<QuizSummary> quizzes)
    {
        var toolbar = new Grid { ColumnDefinitions = { new(GridLength.Star),new(GridLength.Auto),new(GridLength.Auto) },ColumnSpacing=12 };
        var search = new SearchBar { Placeholder="Search assessments", AutomationId="assessment-search" };
        toolbar.Add(search,0);
        var filter = new Picker { Title="Status", ItemsSource=new[] { "All assessments", "Ready", "Drafts" }.Select(T).ToArray(), SelectedIndex=0, WidthRequest=150 }; toolbar.Add(filter,1);
        var create = PrimaryButton("+ Create assessment");
        create.Clicked += (_,_) => {
            ClearContent(); AddBrandHeader("NEW ASSESSMENT"); AddHero("Create an assessment", "Start from scratch. Add questions directly or import an Excel workbook."); AddStatus(); RenderCreateQuizForm();
            AddActionLink("Back to library",async()=>await NavigateToSectionAsync("Tests"));
        }; toolbar.Add(create,2); PageContent.Add(toolbar);
        if(_demoMode && _role==Roles.Teacher) AddNotice("Teacher authoring is enabled in this local demo. Institution access remains controlled by the server’s assigned roles.");
        var count = new Label { Style=(Style)Application.Current!.Resources["MutedText"] }; PageContent.Add(count);
        var list = new VerticalStackLayout { Spacing=12 }; PageContent.Add(list);
        void Refresh() {
            list.Clear();
            var visible=quizzes.Where(q=>q.Title.Contains(search.Text ?? "",StringComparison.OrdinalIgnoreCase) && (filter.SelectedIndex==0 || (filter.SelectedIndex==1 ? q.QuestionCount>0 : q.QuestionCount==0))).ToArray();
            count.Text=L("{0} assessments · {1} ready · {2} drafts",visible.Length,quizzes.Count(q=>q.QuestionCount>0),quizzes.Count(q=>q.QuestionCount==0));
            foreach(var quiz in visible) {
                var card=CreateCard();
                var row=new Grid { ColumnDefinitions={ new(GridLength.Star),new(GridLength.Auto) },ColumnSpacing=20 };
                var info=new VerticalStackLayout { Spacing=8 };
                info.Add(new Label { StyleId="user-content", Text=quiz.Title, FontSize=19,FontFamily="OpenSansSemibold" });
                info.Add(new Label { Text=L("{0} questions  ·  {1} min  ·  {2} attempt(s)  ·  {3}",quiz.QuestionCount,quiz.DurationMinutes,quiz.MaxAttempts,T(quiz.RequiresInvitation ? "QR access" : "Open to signed-in students")),Style=(Style)Application.Current!.Resources["MutedText"] });
                var rules=_demoMode ? _demo.GetRules(quiz.Id) : new AssessmentRules();
                var stateLabel=new Label { Text=quiz.QuestionCount==0 ? T("DRAFT · Add questions to make this assessment available") : string.Join(" · ",new[] { T("READY"),rules.ShuffleQuestions || rules.ShuffleAnswers ? T("Individual variants") : null,rules.QuestionLimit>0 ? L("{0}-question sample",rules.QuestionLimit) : null }.Where(v=>v is not null)), FontSize=11 };
                stateLabel.SetAppThemeColor(Label.TextColorProperty,Color.FromArgb("#716B9A"),Color.FromArgb("#BDB5F4"));info.Add(stateLabel);
                row.Add(info,0);
                var open=PrimaryButton("Open editor  →"); open.VerticalOptions=LayoutOptions.Center;
                open.Clicked+=(_,_)=> { if(_demoMode) OpenAssessmentStudio(quiz.Id); else { ClearContent(); AddHero(quiz.Title,"Connected assessment settings"); AddStatus(); RenderQuizEditor(quiz); } }; row.Add(open,1);
                card.Add(row); list.Add(card);
            }
            if(visible.Length==0) list.Add(new Label { Text="No assessments match. Try another search or create a new assessment.",Margin=new Thickness(0,24),Style=(Style)Application.Current!.Resources["MutedText"] });
        }
        search.TextChanged+=(_,_)=>Refresh(); filter.SelectedIndexChanged+=(_,_)=>Refresh(); Refresh();
    }
}
