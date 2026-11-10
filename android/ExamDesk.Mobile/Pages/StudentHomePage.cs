using ExamDesk.Core.Contracts;
using ExamDesk.Core.Qr;
using ExamDesk.Mobile.Services;

namespace ExamDesk.Mobile.Pages;

/// <summary>Student home: scan the teacher's QR code / enter a code, or pick an available test.</summary>
public sealed class StudentHomePage : ContentPage
{
    private readonly VerticalStackLayout _list = new() { Spacing = 12 };
    private readonly RefreshView _refresh = new();
    private Entry _code = null!;
    private bool _askedResume;

    public StudentHomePage()
    {
        Title = "ExamDesk";
        this.Themed();
        ToolbarItems.Add(new ToolbarItem(Loc.T("MyResults.Title"), null, async () => await Navigation.PushAsync(new MyResultsPage())));
        ToolbarItems.Add(new ToolbarItem(Loc.T("Settings.Title"), null, async () => await Navigation.PushAsync(new SettingsPage())));

        var session = AppState.Api.Session!;
        var hello = new Border
        {
            Padding = new Thickness(20, 18), StrokeThickness = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 20 },
            Background = new LinearGradientBrush(new GradientStopCollection { new(Ui.Hero1, 0), new(Ui.Hero2, 1) }, new Point(0, 0), new Point(1, 1)),
            Content = new VerticalStackLayout
            {
                Spacing = 4,
                Children =
                {
                    new Label { Text = Loc.F("Home.Greeting", FirstName(session.FullName)), FontSize = 22, FontAttributes = FontAttributes.Bold, TextColor = Colors.White },
                    new Label { Text = Loc.T("Home.Intro"), FontSize = 14, TextColor = Color.FromArgb("#C7D2FE"), LineBreakMode = LineBreakMode.WordWrap }
                }
            }
        };

        // Access code: scan or type
        var (codeBox, code) = Ui.Input(Loc.T("Mobile.CodeHint"));
        _code = code;
        _code.Keyboard = Keyboard.Create(KeyboardFlags.CapitalizeCharacter);
        _code.ReturnType = ReturnType.Go;
        _code.Completed += async (_, _) => await OpenTypedCodeAsync();
        var openButton = Ui.Soft(Loc.T("Home.Open"), OpenTypedCodeAsync);
        var codeRow = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        codeRow.Add(codeBox, 0);
        codeRow.Add(openButton, 1);
        var scan = Ui.Primary("📷  " + Loc.T("Mobile.ScanQr"), ScanAsync);

        var codeCard = Ui.Card(new VerticalStackLayout
        {
            Spacing = 12,
            Children = { Ui.H2(Loc.T("Home.CodeTitle")), Ui.Muted(Loc.T("Mobile.CodeText")), scan, codeRow }
        });

        var stack = Ui.Stack(16, hello, codeCard, Ui.H2(Loc.T("Home.YourTests")), _list);
        _refresh.Content = new ScrollView { Content = stack };
        _refresh.Command = new Command(async () => { await LoadAsync(); _refresh.IsRefreshing = false; });
        _refresh.Tint(RefreshView.RefreshColorProperty, Ui.Accent);
        Content = _refresh;
    }

    private static string FirstName(string full) => full.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? full;

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadAsync();
        if (!_askedResume)
        {
            _askedResume = true;
            AttemptSessionDto? active = null;
            await Ui.Run(this, async () => active = await AppState.Api.GetActiveAttemptAsync());
            if (active is not null && await DisplayAlertAsync(Loc.T("Exam.ResumeTitle"), Loc.F("Exam.ResumePrompt", active.TestTitle), Loc.T("Exam.Resume"), Loc.T("Common.Cancel")))
                await Navigation.PushAsync(new ExamPage(active));
        }
    }

    private async Task LoadAsync()
    {
        List<StudentTestDto>? tests = null;
        if (!await Ui.Run(this, async () => tests = await AppState.Api.GetAvailableTestsAsync())) return;
        _list.Clear();
        if (tests!.Count == 0)
        {
            _list.Add(Ui.Card(new VerticalStackLayout
            {
                Spacing = 6,
                Children = { new Label { Text = "📭", FontSize = 34, HorizontalOptions = LayoutOptions.Center }, Ui.Muted(Loc.T("Home.NoTests")) }
            }));
            return;
        }
        foreach (var t in tests) _list.Add(TestCard(t));
    }

    private View TestCard(StudentTestDto t)
    {
        var meta = new List<string> { $"{Loc.T("Home.Questions")}: {t.QuestionCount}" };
        meta.Add(t.TimeLimitMinutes > 0 ? Loc.F("Common.Minutes", t.TimeLimitMinutes) : Loc.T("Common.NoLimit"));
        if (t.MaxAttempts > 0) meta.Add(Loc.F("Home.AttemptsUsed", t.AttemptsUsed, t.MaxAttempts));

        var body = new VerticalStackLayout { Spacing = 8 };
        var top = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        top.Add(new Label { Text = t.Title, FontSize = 18, FontAttributes = FontAttributes.Bold, LineBreakMode = LineBreakMode.WordWrap }.Tint(Label.TextColorProperty, Ui.Text), 0);
        if (t.InProgressAttemptId is not null) top.Add(Ui.Pill(Loc.T("Home.InProgress"), Ui.AccentSoft, Ui.AccentText), 1);
        else if (t.BestPercent is { } best) top.Add(Ui.Pill($"{Loc.T("Home.Best")}: {Ui.Pct(best)}", Ui.SuccessSoft, Ui.Success), 1);
        body.Add(top);
        if (!string.IsNullOrWhiteSpace(t.CategoryName)) body.Add(Ui.Muted(t.CategoryName!, 13));
        body.Add(Ui.Muted(string.Join("  ·  ", meta), 14));
        if (!string.IsNullOrWhiteSpace(t.Description)) body.Add(Ui.Body(t.Description!, 14));

        var canOpen = t.CanStart || t.InProgressAttemptId is not null;
        var action = Ui.Primary(t.InProgressAttemptId is not null ? Loc.T("Exam.Resume") : Loc.T("Exam.Start"), () => StartAsync(this, t, null));
        action.IsEnabled = canOpen;
        action.Opacity = canOpen ? 1 : 0.45;
        action.Margin = new Thickness(0, 6, 0, 0);
        body.Add(action);
        return Ui.Card(body);
    }

    private async Task OpenTypedCodeAsync()
    {
        var c = QrCodeService.ExtractCode(_code.Text);
        if (string.IsNullOrWhiteSpace(c)) { _code.Focus(); return; }
        _code.Unfocus();
        if (await OpenCodeAsync(this, c)) _code.Text = "";
    }

    private async Task ScanAsync()
    {
        var status = await Permissions.RequestAsync<Permissions.Camera>();
        if (status != PermissionStatus.Granted)
        {
            await DisplayAlertAsync(Loc.T("Mobile.ScanQr"), Loc.T("Mobile.CameraDenied"), Loc.T("Common.OK"));
            return;
        }
        var scanner = new ScanPage();
        await Navigation.PushAsync(scanner);
        var result = await scanner.Result;
        if (result is not null && QrCodeService.ExtractCode(result) is { } code) await OpenCodeAsync(this, code);
    }

    /// <summary>Redeems an access code (from QR, link or typed) and offers to start the test.</summary>
    public static async Task<bool> OpenCodeAsync(Page page, string code)
    {
        StudentTestDto? test = null;
        if (!await Ui.Run(page, async () => test = await AppState.Api.RedeemAccessCodeAsync(code.Trim().ToUpperInvariant()))) return false;
        await StartAsync(page, test!, code);
        return true;
    }

    public static async Task StartAsync(Page page, StudentTestDto test, string? accessCode)
    {
        if (test.InProgressAttemptId is null)
        {
            var details = Loc.F("Exam.StartDetails", test.QuestionCount,
                test.TimeLimitMinutes > 0 ? Loc.F("Common.Minutes", test.TimeLimitMinutes) : Loc.T("Common.NoLimit"),
                test.MaxAttempts > 0 ? $"{test.AttemptsUsed + 1} / {test.MaxAttempts}" : $"{test.AttemptsUsed + 1}");
            if (!await page.DisplayAlertAsync(test.Title, details, Loc.T("Exam.Start"), Loc.T("Common.Cancel"))) return;
        }
        AttemptSessionDto? session = null;
        if (!await Ui.Run(page, async () => session = await AppState.Api.StartAttemptAsync(new StartAttemptRequest { TestId = test.TestId, AccessCode = accessCode ?? test.AccessCode })))
            return;
        await page.Navigation.PushAsync(new ExamPage(session!));
    }
}
