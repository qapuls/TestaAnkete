using StudentTesting.Client.Services;

namespace StudentTesting.Client;

public partial class MainPage
{
    private void AddDashboardIntro()
    {
        // The dashboard prioritizes real tasks and results over decorative promotional panels.
        if (_role == Roles.Student && _demoMode && _demoUser is not null && _demo.GetAvailableQuizzes(_demoUser.Id).Count == 0)
            AddNotice("No tests available. Redeem an invitation code to unlock an assigned test.");
    }

    private void RenderQuizManagementCard(QuizSummary quiz)
    {
        var card = CreateCard();
        var row = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 16 };
        var copy = new VerticalStackLayout { Spacing = 8 };
        copy.Add(new Label { Text = quiz.QuestionCount == 0 ? "DRAFT / QUESTIONS NEEDED" : "READY / ASSESSMENT", FontSize = 11, TextColor = Color.FromArgb("#635BFF"), CharacterSpacing = 1 });
        copy.Add(new Label { StyleId="user-content", Text=quiz.Title, Style = (Style)Application.Current!.Resources["SectionTitle"] });
        copy.Add(new Label { Text = $"{quiz.QuestionCount} questions   /   {quiz.DurationMinutes} minutes   /   {quiz.MaxAttempts} attempt(s)", Style = (Style)Application.Current.Resources["MutedText"] });
        row.Add(copy, 0);
        var open = SecondaryButton("Manage  →"); open.VerticalOptions = LayoutOptions.Center;
        open.Clicked += (_,_) => {
            if (_demoMode) OpenAssessmentStudio(quiz.Id);
            else { ClearContent(); AddBrandHeader("TEST LIBRARY / ASSESSMENT SETTINGS"); AddHero(quiz.Title,"Edit the connected assessment."); AddStatus(); RenderQuizEditor(quiz); AddActionLink("Back to test library", async () => await NavigateToSectionAsync("Tests")); }
        };
        row.Add(open, 1); card.Add(row); PageContent.Add(card);
    }

    private void AddDirectoryRow(DemoUser user)
    {
        var card = CreateCard();
        card.Add(new Label { StyleId="user-content", Text=user.Name, Style = (Style)Application.Current!.Resources["SectionTitle"] });
        card.Add(new Label { Text = $"{user.Email}   /   {RoleLabel(user.Role)}   /   {(user.IsActive ? "Active" : "Inactive")}", Style = (Style)Application.Current.Resources["MutedText"] });
        PageContent.Add(card);
    }

    private void AddSubmissionRow(StaffResult result)
    {
        var card = CreateCard();
        var row = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        var copy = new VerticalStackLayout { Spacing = 4 };
        copy.Add(new Label { StyleId="user-content", Text=result.StudentName, Style = (Style)Application.Current!.Resources["FieldLabel"] });
        copy.Add(new Label { Text = $"{(_demo.AllQuizzes.FirstOrDefault(q => q.Id == result.QuizId)?.Title ?? "Assessment")}  /  {result.SubmittedAtUtc?.LocalDateTime:g}", Style = (Style)Application.Current.Resources["MutedText"] });
        row.Add(copy,0);
        row.Add(new Label { Text = $"{result.Score} / {result.QuestionCount}", FontSize = 22, FontFamily = "OpenSansSemibold", VerticalTextAlignment = TextAlignment.Center },1);
        card.Add(row); PageContent.Add(card);
    }
}
