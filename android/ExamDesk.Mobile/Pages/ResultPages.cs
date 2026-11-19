using ExamDesk.Core.Contracts;
using ExamDesk.Core.Domain;
using ExamDesk.Mobile.Services;
using Microsoft.Maui.Controls.Shapes;

namespace ExamDesk.Mobile.Pages;

/// <summary>Result right after a test (or opened from "My results").</summary>
public sealed class ResultPage : ContentPage
{
    public ResultPage(AttemptResultDto r)
    {
        Title = Loc.T("Result.Title");
        this.Themed();
        var passed = r.Passed;
        var tone = passed == false ? Ui.Bad : Ui.Success;
        var soft = passed == false ? Ui.DangerSoft : Ui.SuccessSoft;

        var ring = new Grid { WidthRequest = 170, HeightRequest = 170, HorizontalOptions = LayoutOptions.Center };
        ring.Add(new Ellipse { StrokeThickness = 14 }.Tint(Shape.StrokeProperty, Ui.SurfaceAlt));
        ring.Add(ScoreArc.Create(r.Percent).Tint(Shape.StrokeProperty, tone));
        ring.Add(new VerticalStackLayout
        {
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label { Text = Ui.Pct(r.Percent), FontSize = 30, FontAttributes = FontAttributes.Bold, HorizontalOptions = LayoutOptions.Center }.Tint(Label.TextColorProperty, Ui.Text),
                new Label { Text = $"{r.Correct} / {r.Total}", FontSize = 15, HorizontalOptions = LayoutOptions.Center }.Tint(Label.TextColorProperty, Ui.Dim)
            }
        });

        var verdict = Ui.Pill(passed switch { true => "✓  " + Loc.T("Result.Passed"), false => "✕  " + Loc.T("Result.Failed"), _ => Loc.T("Result.NoThreshold") }, soft, tone);
        verdict.HorizontalOptions = LayoutOptions.Center;

        var stats = new Grid { ColumnSpacing = 10, RowSpacing = 10, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) } };
        void Stat(int row, int col, string label, string value, Tone? color = null)
        {
            if (stats.RowDefinitions.Count <= row) stats.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var v = new Label { Text = value, FontSize = 20, FontAttributes = FontAttributes.Bold }.Tint(Label.TextColorProperty, color ?? Ui.Text);
            stats.Add(Ui.Card(new VerticalStackLayout { Children = { Ui.Muted(label, 13), v } }, 14), col, row);
        }
        Stat(0, 0, Loc.T("Result.Correct"), r.Correct.ToString(), Ui.Success);
        Stat(0, 1, Loc.T("Result.Incorrect"), r.AnsweredWrong.ToString(), Ui.Bad);
        Stat(1, 0, Loc.T("Result.Unanswered"), r.Unanswered.ToString());
        Stat(1, 1, Loc.T("Result.Time"), r.Duration.ToString(r.Duration.TotalHours >= 1 ? @"h\:mm\:ss" : @"mm\:ss"));

        var stack = Ui.Stack(16,
            Ui.Card(new VerticalStackLayout
            {
                Spacing = 14,
                Children =
                {
                    new Label { Text = r.TestTitle, FontSize = 18, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center }.Tint(Label.TextColorProperty, Ui.Text),
                    ring,
                    verdict,
                    Ui.Muted(Loc.F("Result.Sentence", r.Correct, r.Total, r.Percent), 15),
                }
            }, 22),
            stats);
        if (r.PassThresholdPercent is { } t) stack.Add(Ui.Muted(Loc.F("Result.Threshold", t)));
        if (r.Status == AttemptStatus.TimedOut) stack.Add(new Label { Text = "⏱  " + Loc.T("Result.TimedOut"), FontSize = 14, LineBreakMode = LineBreakMode.WordWrap }.Tint(Label.TextColorProperty, Ui.Warning));
        if (r.CanReview) stack.Add(Ui.Primary(Loc.T("Result.ReviewMistakes"), async () => await Navigation.PushAsync(new ReviewPage(r.AttemptId))));
        else stack.Add(Ui.Muted(Loc.T("Result.ReviewDisabled")));
        stack.Add(Ui.Secondary(Loc.T("Result.BackHome"), async () => await Navigation.PopToRootAsync()));
        Content = Ui.Scroll(stack);
    }
}

/// <summary>Arc drawn from 12 o'clock clockwise, proportional to the score.</summary>
public static class ScoreArc
{
    public static Microsoft.Maui.Controls.Shapes.Path Create(double percent)
    {
        percent = Math.Clamp(percent, 0, 100);
        var path = new Microsoft.Maui.Controls.Shapes.Path { StrokeThickness = 14, StrokeLineCap = PenLineCap.Round };
        path.SizeChanged += (_, _) =>
        {
            var size = Math.Min(path.Width, path.Height);
            if (size <= 0) return;
            var r = (size - path.StrokeThickness) / 2;
            var c = new Point(size / 2, size / 2);
            if (percent >= 99.99) { path.Data = new EllipseGeometry(c, r, r); return; }
            if (percent <= 0) { path.Data = null; return; }
            var angle = percent / 100 * 2 * Math.PI;
            var figure = new PathFigure { StartPoint = new Point(c.X, c.Y - r), IsClosed = false };
            figure.Segments.Add(new ArcSegment(new Point(c.X + r * Math.Sin(angle), c.Y - r * Math.Cos(angle)), new Size(r, r), 0, SweepDirection.Clockwise, angle > Math.PI));
            path.Data = new PathGeometry { Figures = { figure } };
        };
        return path;
    }
}

/// <summary>Which answers were right or wrong (only when the test allows reviewing).</summary>
public sealed class ReviewPage : ContentPage
{
    private readonly int _attemptId;
    private AttemptReviewDto? _review;
    private bool _onlyMistakes;
    private readonly VerticalStackLayout _list = new() { Spacing = 12 };

    private static bool IsStaff => AppState.Backend?.Session?.Role is { } r && r != ExamDesk.Core.Domain.UserRole.Student;

    public ReviewPage(int attemptId)
    {
        _attemptId = attemptId;
        Title = Loc.T("Review.Title");
        this.Themed();
        var filter = Ui.Segments(new[] { ("all", Loc.T("Mobile.All")), ("mistakes", Loc.T("Review.OnlyMistakes")) }, "all", k => { _onlyMistakes = k == "mistakes"; Render(); });
        Content = Ui.Scroll(Ui.Stack(14, Ui.Muted(Loc.T(IsStaff ? "Review.SubtitleStaff" : "Review.Subtitle")), filter, _list));
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_review is not null) return;
        await Ui.Run(this, async () => _review = await AppState.Api.GetAttemptReviewAsync(_attemptId));
        Render();
    }

    private void Render()
    {
        _list.Clear();
        if (_review is null) return;
        var items = _review.Items.Where(i => !_onlyMistakes || !i.IsCorrect).ToList();
        if (items.Count == 0) { _list.Add(Ui.Card(Ui.Body("🎉  " + Loc.T("Review.NoMistakes")))); return; }
        foreach (var item in items)
        {
            var body = new VerticalStackLayout { Spacing = 10 };
            var state = item.IsCorrect ? Ui.Pill("✓  " + Loc.T("Review.Correct"), Ui.SuccessSoft, Ui.Success)
                : item.IsAnswered ? Ui.Pill("✕  " + Loc.T("Review.Incorrect"), Ui.DangerSoft, Ui.Bad)
                : Ui.Pill(Loc.T("Review.NotAnswered"), Ui.SurfaceAlt, Ui.Dim);
            body.Add(new HorizontalStackLayout { Spacing = 8, Children = { Ui.Pill(Loc.F("Exam.QuestionN", item.Index), Ui.AccentSoft, Ui.AccentText), state } });
            body.Add(new Label { Text = item.Text, FontSize = 17, FontAttributes = FontAttributes.Bold, LineBreakMode = LineBreakMode.WordWrap }.Tint(Label.TextColorProperty, Ui.Text));
            foreach (var o in item.Options)
            {
                var (bg, fg, mark) = o.IsCorrect ? (Ui.SuccessSoft, Ui.Success, "✓") : o.IsSelected ? (Ui.DangerSoft, Ui.Bad, "✕") : (Ui.SurfaceAlt, Ui.Text, "•");
                var row = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
                row.Add(new Label { Text = mark, FontSize = 16, FontAttributes = FontAttributes.Bold }.Tint(Label.TextColorProperty, fg), 0);
                var text = o.Text + (o.IsSelected ? "   (" + Loc.T(IsStaff ? "Review.StudentAnswer" : "Review.YourAnswer") + ")" : "");
                row.Add(new Label { Text = text, FontSize = 15, LineBreakMode = LineBreakMode.WordWrap }.Tint(Label.TextColorProperty, Ui.Text), 1);
                body.Add(new Border { Content = row, Padding = new Thickness(12, 10), StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 12 } }
                    .Tint(VisualElement.BackgroundColorProperty, bg));
            }
            if (!string.IsNullOrWhiteSpace(item.Explanation))
                body.Add(Ui.Muted("💡  " + Loc.T("Review.Explanation") + ": " + item.Explanation));
            _list.Add(Ui.Card(body));
        }
    }
}

/// <summary>The student's completed tests.</summary>
public sealed class MyResultsPage : ContentPage
{
    private readonly VerticalStackLayout _list = new() { Spacing = 12 };

    public MyResultsPage()
    {
        Title = Loc.T("MyResults.Title");
        this.Themed();
        Content = Ui.Scroll(Ui.Stack(14, _list));
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        List<AttemptResultDto>? results = null;
        if (!await Ui.Run(this, async () => results = await AppState.Api.GetMyResultsAsync())) return;
        _list.Clear();
        if (results!.Count == 0) { _list.Add(Ui.Card(Ui.Muted(Loc.T("MyResults.Empty")))); return; }
        foreach (var r in results)
        {
            var row = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
            row.Add(new VerticalStackLayout
            {
                Spacing = 4,
                Children =
                {
                    new Label { Text = r.TestTitle, FontSize = 16, FontAttributes = FontAttributes.Bold, LineBreakMode = LineBreakMode.WordWrap }.Tint(Label.TextColorProperty, Ui.Text),
                    Ui.Muted(Ui.Local(r.FinishedAt ?? r.StartedAt) + "  ·  " + $"{r.Correct}/{r.Total}", 13),
                    Ui.Muted(Loc.Enum(r.Status), 13)
                }
            }, 0);
            var tone = r.Passed == false ? (Ui.DangerSoft, Ui.Bad) : (Ui.SuccessSoft, Ui.Success);
            var pill = Ui.Pill(Ui.Pct(r.Percent), tone.Item1, tone.Item2);
            pill.VerticalOptions = LayoutOptions.Center;
            row.Add(pill, 1);
            var card = Ui.Card(row, 16);
            var tap = new TapGestureRecognizer();
            var result = r;
            tap.Tapped += async (_, _) => await Navigation.PushAsync(new ResultPage(result));
            card.GestureRecognizers.Add(tap);
            _list.Add(card);
        }
    }
}
