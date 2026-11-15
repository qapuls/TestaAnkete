using ExamDesk.Core.Contracts;
using ExamDesk.Core.Qr;
using ExamDesk.Mobile.Services;
using Microsoft.Maui.Controls.Shapes;

namespace ExamDesk.Mobile.Pages;

/// <summary>Teachers and administrators: bottom tabs. Test editing and Excel import stay on the desktop app.</summary>
public sealed class StaffTabsPage : Microsoft.Maui.Controls.TabbedPage
{
    public StaffTabsPage()
    {
        Microsoft.Maui.Controls.PlatformConfiguration.AndroidSpecific.TabbedPage.SetToolbarPlacement(this, Microsoft.Maui.Controls.PlatformConfiguration.AndroidSpecific.ToolbarPlacement.Bottom);
        BarBackgroundColor = Ui.Hero1;
        UnselectedTabColor = Color.FromArgb("#8EA0C8");
        SelectedTabColor = Colors.White;
        Children.Add(Tab(new DashboardPage(), "tab_home.png"));
        Children.Add(Tab(new StaffTestsPage(), "tab_tests.png"));
        Children.Add(Tab(new StaffResultsPage(), "tab_results.png"));
        Children.Add(Tab(new SettingsPage(), "tab_settings.png"));
    }

    private static NavigationPage Tab(Page page, string icon)
    {
        var nav = App.Nav(page);
        nav.Title = page.Title;
        nav.IconImageSource = icon;
        return nav;
    }
}

public sealed class DashboardPage : ContentPage
{
    private readonly Grid _tiles = new() { ColumnSpacing = 12, RowSpacing = 12, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) } };
    private readonly VerticalStackLayout _recent = new() { Spacing = 10 };
    private readonly RefreshView _refresh = new();

    public DashboardPage()
    {
        Title = Loc.T("Dashboard.Title");
        this.Themed();
        var session = AppState.Api.Session!;
        var hello = Ui.Muted(session.FullName + "  ·  " + Loc.Enum(session.Role) + (AppState.Api.IsDemo ? "  ·  " + Loc.T("Shell.DemoMode") : ""), 13);
        _refresh.Content = new ScrollView { Content = Ui.Stack(16, hello, _tiles, Ui.H2(Loc.T("Dashboard.Recent")), _recent) };
        _refresh.Command = new Command(async () => { await LoadAsync(); _refresh.IsRefreshing = false; });
        _refresh.Tint(RefreshView.RefreshColorProperty, Ui.Accent);
        Content = _refresh;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        DashboardDto? d = null;
        if (!await Ui.Run(this, async () => d = await AppState.Api.GetDashboardAsync())) return;
        _tiles.Clear();
        _tiles.RowDefinitions.Clear();
        var tiles = new (string Label, string Value, string Sub, Tone Tone)[]
        {
            (Loc.T("Dashboard.Students"), d!.Students.ToString(), "", Ui.AccentText),
            (Loc.T("Dashboard.Tests"), $"{d.PublishedTests} / {d.Tests}", Loc.T("Dashboard.PublishedOfAll"), Ui.AccentText),
            (Loc.T("Dashboard.Attempts7"), d.AttemptsLast7Days.ToString(), Loc.T("Dashboard.ActiveNow") + " " + d.ActiveAttempts, Ui.AccentText),
            (Loc.T("Dashboard.Average"), Ui.Pct(d.AveragePercent), Loc.T("Dashboard.Last30"), Ui.Text),
            (Loc.T("Dashboard.PassRate"), Ui.Pct(d.PassRate), Loc.T("Dashboard.Last30"), Ui.Success)
        };
        for (var i = 0; i < tiles.Length; i++)
        {
            if (i % 2 == 0) _tiles.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var t = tiles[i];
            var content = new VerticalStackLayout { Spacing = 4, Children = { Ui.Muted(t.Label, 13), new Label { Text = t.Value, FontSize = 26, FontAttributes = FontAttributes.Bold }.Tint(Label.TextColorProperty, t.Tone) } };
            if (t.Sub.Length > 0) content.Add(Ui.Muted(t.Sub, 12));
            _tiles.Add(Ui.Card(content, 16), i % 2, i / 2);
        }
        _recent.Clear();
        if (d.Recent.Count == 0) _recent.Add(Ui.Card(Ui.Muted(Loc.T("Results.Empty"))));
        foreach (var r in d.Recent.Take(10)) _recent.Add(StaffResultsPage.Row(this, r));
    }
}

public sealed class StaffTestsPage : ContentPage
{
    private readonly VerticalStackLayout _list = new() { Spacing = 12 };
    private readonly RefreshView _refresh = new();
    private List<TestSummaryDto> _tests = new();
    private string _query = "";

    public StaffTestsPage()
    {
        Title = Loc.T("Tests.Title");
        this.Themed();
        var (searchBox, search) = Ui.Input(Loc.T("Common.Search"));
        search.TextChanged += (_, e) => { _query = e.NewTextValue ?? ""; Render(); };
        _refresh.Content = new ScrollView { Content = Ui.Stack(14, Ui.Muted(Loc.T("Mobile.TestsText")), searchBox, _list) };
        _refresh.Command = new Command(async () => { await LoadAsync(); _refresh.IsRefreshing = false; });
        _refresh.Tint(RefreshView.RefreshColorProperty, Ui.Accent);
        Content = _refresh;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        List<TestSummaryDto>? tests = null;
        if (!await Ui.Run(this, async () => tests = await AppState.Api.GetTestsAsync())) return;
        _tests = tests!;
        Render();
    }

    private void Render()
    {
        _list.Clear();
        var shown = _tests.Where(t => _query.Length == 0 || t.Title.Contains(_query, StringComparison.CurrentCultureIgnoreCase)).ToList();
        if (shown.Count == 0) { _list.Add(Ui.Card(Ui.Muted(Loc.T("Tests.Empty")))); return; }
        foreach (var t in shown)
        {
            var body = new VerticalStackLayout { Spacing = 6 };
            var top = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
            top.Add(new Label { Text = t.Title, FontSize = 17, FontAttributes = FontAttributes.Bold, LineBreakMode = LineBreakMode.WordWrap }.Tint(Label.TextColorProperty, Ui.Text), 0);
            top.Add(t.IsPublished ? Ui.Pill(Loc.T("Tests.Published"), Ui.SuccessSoft, Ui.Success) : Ui.Pill(Loc.T("Tests.Draft"), Ui.SurfaceAlt, Ui.Dim), 1);
            body.Add(top);
            var meta = $"{Loc.T("Home.Questions")}: {t.QuestionCount}  ·  " + (t.TimeLimitMinutes > 0 ? Loc.F("Common.Minutes", t.TimeLimitMinutes) : Loc.T("Common.NoLimit")) +
                       $"  ·  {Loc.T("Results.Count")}: {t.AttemptCount}";
            body.Add(Ui.Muted(meta, 13));
            if (!string.IsNullOrEmpty(t.OwnerName)) body.Add(Ui.Muted("👤 " + t.OwnerName, 13));
            if (t.IsPublished)
            {
                var test = t;
                var qr = Ui.Soft("▦  " + Loc.T("Mobile.ShowQr"), async () => await Navigation.PushAsync(new AccessCodePage(test)));
                qr.HorizontalOptions = LayoutOptions.Start;
                qr.Margin = new Thickness(0, 4, 0, 0);
                body.Add(qr);
            }
            else if (!t.IsPublished) body.Add(Ui.Muted("ⓘ " + Loc.T("Mobile.PublishOnDesktop"), 12));
            _list.Add(Ui.Card(body, 16));
        }
    }
}

/// <summary>Generates a time-limited access code and shows it as a big QR code for the class.</summary>
public sealed class AccessCodePage : ContentPage
{
    private readonly TestSummaryDto _test;
    private readonly VerticalStackLayout _current = new() { Spacing = 12 };
    private readonly VerticalStackLayout _history = new() { Spacing = 10 };
    private int _minutes = 60;
    private int _maxUses;

    public AccessCodePage(TestSummaryDto test)
    {
        _test = test;
        Title = Loc.T("Access.Title");
        this.Themed();
        var validity = Ui.Segments(new[] { ("15", "15"), ("45", "45"), ("60", "60"), ("120", "120"), ("1440", Loc.T("Common.OneDay")) }, "60", k => _minutes = int.Parse(k));
        var (usesBox, uses) = Ui.Input(Loc.T("Common.Unlimited"), Keyboard.Numeric);
        uses.TextChanged += (_, e) => _maxUses = int.TryParse(e.NewTextValue, out var n) && n > 0 ? n : 0;

        Content = Ui.Scroll(Ui.Stack(16,
            Ui.H2(test.Title),
            Ui.Muted(Loc.T("Access.Text")),
            Ui.Card(new VerticalStackLayout
            {
                Spacing = 12,
                Children =
                {
                    Ui.FieldLabel(Loc.T("Access.Validity") + " (" + Loc.T("Mobile.MinutesUnit") + ")"),
                    validity,
                    Ui.Field(Loc.T("Access.MaxUses"), usesBox),
                    Ui.Primary(Loc.T("Access.Generate"), GenerateAsync)
                }
            }),
            _current,
            Ui.H2(Loc.T("Access.History")),
            _history));
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadHistoryAsync();
    }

    private async Task GenerateAsync()
    {
        AccessCodeDto? code = null;
        if (!await Ui.Run(this, async () => code = await AppState.Api.CreateAccessCodeAsync(new AccessCodeRequest { TestId = _test.Id, ValidMinutes = _minutes, MaxUses = _maxUses })))
            return;
        ShowCode(code!);
        await Task.Delay(100); // let the QR card lay out, then bring it into view
        if (Content is ScrollView scroll) await scroll.ScrollToAsync(_current, ScrollToPosition.Start, true);
        await LoadHistoryAsync();
    }

    private void ShowCode(AccessCodeDto code)
    {
        _current.Clear();
        var png = QrCodeService.GeneratePng(string.IsNullOrEmpty(code.JoinUri) ? QrCodeService.BuildJoinUri(code.Code) : code.JoinUri, 14);
        var image = new Image { Source = ImageSource.FromStream(() => new MemoryStream(png)), WidthRequest = 280, HeightRequest = 280, HorizontalOptions = LayoutOptions.Center };
        var codeLabel = new Label { Text = code.Code, FontSize = 34, FontAttributes = FontAttributes.Bold, CharacterSpacing = 4, HorizontalOptions = LayoutOptions.Center, FontFamily = "monospace" }
            .Tint(Label.TextColorProperty, Ui.AccentText);
        var share = Ui.Secondary("↗  " + Loc.T("Mobile.Share"), async () =>
            await Share.Default.RequestAsync(new ShareTextRequest { Title = _test.Title, Text = $"{_test.Title}\n{Loc.T("Access.Code")}: {code.Code}\n{code.JoinUri}" }));
        var copy = Ui.Secondary("⧉  " + Loc.T("Access.Copy"), async () =>
        {
            await Clipboard.Default.SetTextAsync(code.Code);
            await DisplayAlertAsync(Loc.T("Access.Copy"), Loc.T("Mobile.Copied"), Loc.T("Common.OK"));
        });
        var buttons = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) } };
        buttons.Add(copy, 0);
        buttons.Add(share, 1);
        _current.Add(Ui.Card(new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                new Border { BackgroundColor = Colors.White, Padding = 8, StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 16 }, HorizontalOptions = LayoutOptions.Center, Content = image },
                codeLabel,
                Ui.Muted(Loc.T("Access.ValidUntil") + ": " + Ui.Local(code.ValidUntil, "t") + (code.MaxUses > 0 ? $"  ·  {Loc.T("Access.MaxUses")}: {code.MaxUses}" : ""), 14),
                buttons
            }
        }, 20));
    }

    private async Task LoadHistoryAsync()
    {
        List<AccessCodeDto>? codes = null;
        if (!await Ui.Run(this, async () => codes = await AppState.Api.GetAccessCodesAsync(_test.Id))) return;
        _history.Clear();
        if (codes!.Count == 0) { _history.Add(Ui.Muted("—")); return; }
        foreach (var c in codes.Take(15))
        {
            var expired = c.IsRevoked || c.ValidUntil <= DateTime.UtcNow;
            var row = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
            row.Add(new VerticalStackLayout
            {
                Children =
                {
                    new Label { Text = c.Code, FontSize = 17, FontAttributes = FontAttributes.Bold, FontFamily = "monospace", TextDecorations = expired ? TextDecorations.Strikethrough : TextDecorations.None }.Tint(Label.TextColorProperty, expired ? Ui.Dim : Ui.Text),
                    Ui.Muted($"{Loc.T("Access.ValidUntil")}: {Ui.Local(c.ValidUntil)}  ·  {Loc.T("Access.Used")}: {c.UsedCount}" + (c.MaxUses > 0 ? $"/{c.MaxUses}" : ""), 12)
                }
            }, 0);
            if (!expired)
            {
                var code = c;
                var actions = new HorizontalStackLayout { Spacing = 6 };
                var show = Ui.Soft("▦", async () =>
                {
                    ShowCode(code);
                    await Task.Delay(100);
                    if (Content is ScrollView scroll) await scroll.ScrollToAsync(_current, ScrollToPosition.Start, true);
                });
                show.WidthRequest = 48;
                var revoke = Ui.Soft("✕", async () =>
                {
                    if (!await DisplayAlertAsync(Loc.T("Access.Revoke"), Loc.T("Access.RevokeConfirm"), Loc.T("Access.Revoke"), Loc.T("Common.Cancel"))) return;
                    if (await Ui.Run(this, () => AppState.Api.RevokeAccessCodeAsync(code.Id))) { _current.Clear(); await LoadHistoryAsync(); }
                });
                revoke.WidthRequest = 48;
                revoke.Tint(Button.TextColorProperty, Ui.Bad);
                actions.Add(show);
                actions.Add(revoke);
                row.Add(actions, 1);
            }
            else row.Add(Ui.Pill(c.IsRevoked ? Loc.T("Access.Revoked") : Loc.T("Mobile.Expired"), Ui.SurfaceAlt, Ui.Dim), 1);
            _history.Add(Ui.Card(row, 14));
        }
    }
}

public sealed class StaffResultsPage : ContentPage
{
    private readonly VerticalStackLayout _list = new() { Spacing = 10 };
    private readonly Label _summary = Ui.Muted("", 13);
    private Entry _search = null!;

    public StaffResultsPage()
    {
        Title = Loc.T("Results.Title");
        this.Themed();
        var (box, search) = Ui.Input(Loc.T("Results.StudentHint"));
        _search = search;
        _search.ReturnType = ReturnType.Search;
        _search.Completed += async (_, _) => await LoadAsync();
        var row = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        row.Add(box, 0);
        row.Add(Ui.Soft(Loc.T("Common.Search"), LoadAsync), 1);
        var refresh = new RefreshView { Content = new ScrollView { Content = Ui.Stack(12, row, _summary, _list) } };
        refresh.Command = new Command(async () => { await LoadAsync(); refresh.IsRefreshing = false; });
        refresh.Tint(RefreshView.RefreshColorProperty, Ui.Accent);
        Content = refresh;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        List<ResultRowDto>? rows = null;
        if (!await Ui.Run(this, async () => rows = await AppState.Api.SearchResultsAsync(new ResultFilter { StudentQuery = string.IsNullOrWhiteSpace(_search.Text) ? null : _search.Text!.Trim(), Take = 200 })))
            return;
        _list.Clear();
        var all = rows!;
        var finished = all.Where(r => r.FinishedAt is not null).ToList();
        _summary.Text = Loc.F("Results.Shown", all.Count) + (finished.Count > 0 ? $"  ·  {Loc.T("Results.Average")}: {Ui.Pct(finished.Average(r => r.Percent))}" : "");
        if (all.Count == 0) { _list.Add(Ui.Card(Ui.Muted(Loc.T("Results.Empty")))); return; }
        foreach (var r in all) _list.Add(Row(this, r));
    }

    public static View Row(Page page, ResultRowDto r)
    {
        var grid = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        grid.Add(new VerticalStackLayout
        {
            Spacing = 2,
            Children =
            {
                new Label { Text = r.StudentName, FontSize = 16, FontAttributes = FontAttributes.Bold, LineBreakMode = LineBreakMode.TailTruncation }.Tint(Label.TextColorProperty, Ui.Text),
                Ui.Muted(r.TestTitle, 13),
                Ui.Muted(Ui.Local(r.FinishedAt ?? r.StartedAt) + "  ·  " + (r.FinishedAt is null ? Loc.Enum(r.Status) : $"{r.Correct}/{r.Total}"), 12)
            }
        }, 0);
        var pill = r.FinishedAt is null ? Ui.Pill(Loc.Enum(r.Status), Ui.AccentSoft, Ui.AccentText)
            : r.Passed == false ? Ui.Pill(Ui.Pct(r.Percent), Ui.DangerSoft, Ui.Bad) : Ui.Pill(Ui.Pct(r.Percent), Ui.SuccessSoft, Ui.Success);
        pill.VerticalOptions = LayoutOptions.Center;
        grid.Add(pill, 1);
        var card = Ui.Card(grid, 14);
        if (r.FinishedAt is not null)
        {
            var tap = new TapGestureRecognizer();
            tap.Tapped += async (_, _) => await page.Navigation.PushAsync(new ReviewPage(r.AttemptId));
            card.GestureRecognizers.Add(tap);
        }
        return card;
    }
}
