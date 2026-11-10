using ExamDesk.Core.Contracts;
using ExamDesk.Mobile.Services;
using Microsoft.Maui.Controls.Shapes;

namespace ExamDesk.Mobile.Pages;

/// <summary>
/// Taking a test on the phone: one question per screen, big answer cards, timer, automatic saving
/// (answers that fail to save are retried every second), question overview when navigation is allowed.
/// </summary>
public sealed class ExamPage : ContentPage
{
    private readonly AttemptSessionDto _session;
    private readonly TimeSpan _clockOffset;
    private readonly HashSet<int>[] _selected;
    private readonly bool[] _locked;
    private readonly Dictionary<int, int[]> _pending = new();
    private readonly IDispatcherTimer _timer;
    private int _index;
    private bool _saving, _finished, _submitting;

    private readonly Label _progressText = new() { FontSize = 13, TextColor = Color.FromArgb("#C7D2FE") };
    private readonly Label _timerLabel = new() { FontSize = 17, FontAttributes = FontAttributes.Bold, TextColor = Colors.White };
    private readonly Border _timerPill;
    private readonly ProgressBar _progress = new() { ProgressColor = Color.FromArgb("#60A5FA"), HeightRequest = 6 };
    private readonly Label _saveState = new() { FontSize = 12, TextColor = Color.FromArgb("#C7D2FE") };
    private readonly VerticalStackLayout _questionHost = new() { Spacing = 12, Padding = new Thickness(16, 16, 16, 24) };
    private readonly ScrollView _scroll = new();
    private readonly Button _prev, _next;

    public ExamPage(AttemptSessionDto session)
    {
        _session = session;
        _clockOffset = session.ServerNow - DateTime.UtcNow;
        _selected = session.Questions.Select(q => q.SelectedOptionIds.ToHashSet()).ToArray();
        _locked = new bool[session.Questions.Count];
        NavigationPage.SetHasNavigationBar(this, false);
        this.Themed();

        // Header
        _timerPill = new Border
        {
            Padding = new Thickness(12, 6), StrokeThickness = 0, BackgroundColor = Color.FromArgb("#33FFFFFF"),
            StrokeShape = new RoundRectangle { CornerRadius = 12 }, Content = _timerLabel, VerticalOptions = LayoutOptions.Center,
            IsVisible = session.Deadline is not null
        };
        var titleRow = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto) } };
        titleRow.Add(new VerticalStackLayout
        {
            Children =
            {
                new Label { Text = session.TestTitle, FontSize = 17, FontAttributes = FontAttributes.Bold, TextColor = Colors.White, LineBreakMode = LineBreakMode.TailTruncation },
                _progressText
            }
        }, 0);
        titleRow.Add(_timerPill, 1);
        var overview = new Button { Text = "☰", FontSize = 20, WidthRequest = 46, HeightRequest = 46, CornerRadius = 12, Padding = 0, BackgroundColor = Color.FromArgb("#33FFFFFF"), TextColor = Colors.White };
        SemanticProperties.SetDescription(overview, Loc.T("Exam.Questions"));
        overview.Clicked += async (_, _) => await ShowOverviewAsync();
        titleRow.Add(overview, 2);
        var header = new VerticalStackLayout
        {
            Padding = new Thickness(16, 18, 16, 12), Spacing = 10, BackgroundColor = Ui.Hero1,
            Children = { titleRow, _progress, _saveState }
        };

        // Bottom navigation
        _prev = Ui.Secondary("‹  " + Loc.T("Exam.Previous"), () => { Go(_index - 1); return Task.CompletedTask; });
        _next = Ui.Primary(Loc.T("Exam.Next") + "  ›", NextAsync);
        var bottom = new Grid { Padding = new Thickness(16, 10, 16, 14), ColumnSpacing = 12, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) } }
            .Tint(VisualElement.BackgroundColorProperty, Ui.Surface);
        bottom.Add(_prev, 0);
        bottom.Add(_next, 1);

        _scroll.Content = _questionHost;
        var root = new Grid { RowDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) } };
        root.Add(header, 0, 0);
        root.Add(_scroll, 0, 1);
        root.Add(new BoxView { HeightRequest = 1, VerticalOptions = LayoutOptions.Start }.Tint(BoxView.ColorProperty, Ui.Line), 0, 2);
        root.Add(bottom, 0, 2);
        Content = root;

        var firstOpen = Array.FindIndex(_selected, s => s.Count == 0);
        _index = session.AllowNavigation || firstOpen < 0 ? 0 : firstOpen;
        if (!session.AllowNavigation) for (var i = 0; i < _index; i++) _locked[i] = true;

        _timer = Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += async (_, _) => await TickAsync();
        Render();
        UpdateTimer();
        SetSaveState("Saved");
    }

    private AttemptQuestionDto Q => _session.Questions[_index];
    private int Count => _session.Questions.Count;
    private bool IsLast => _index == Count - 1;

    protected override void OnAppearing()
    {
        base.OnAppearing();
        DeviceDisplay.Current.KeepScreenOn = true;
        if (!_finished) _timer.Start();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        DeviceDisplay.Current.KeepScreenOn = false;
        _timer.Stop();
    }

    /// <summary>Hardware back: the test keeps running (answers are saved), so ask first.</summary>
    protected override bool OnBackButtonPressed()
    {
        if (_finished) return base.OnBackButtonPressed();
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (await DisplayAlertAsync(Loc.T("Exam.CloseTitle"), Loc.T("Mobile.LeaveExam"), Loc.T("Mobile.Leave"), Loc.T("Common.Cancel")))
            {
                await FlushAsync();
                _finished = true;
                await Navigation.PopAsync();
            }
        });
        return true;
    }

    // ---------- rendering ----------

    private void Render()
    {
        var q = Q;
        var answered = _selected.Count(s => s.Count > 0);
        _progressText.Text = Loc.F("Exam.Progress", _index + 1, Count) + "  ·  " + Loc.F("Exam.AnsweredOf", answered, Count);
        _progress.Progress = Count == 0 ? 0 : (double)answered / Count;

        _questionHost.Clear();
        var badges = new HorizontalStackLayout { Spacing = 8 };
        badges.Add(Ui.Pill(Loc.F("Exam.QuestionN", _index + 1), Ui.AccentSoft, Ui.AccentText));
        if (!string.IsNullOrWhiteSpace(q.Category)) badges.Add(Ui.Pill(q.Category!, Ui.SurfaceAlt, Ui.Dim));
        _questionHost.Add(badges);
        _questionHost.Add(new Label { Text = q.Text, FontSize = 20, FontAttributes = FontAttributes.Bold, LineBreakMode = LineBreakMode.WordWrap }.Tint(Label.TextColorProperty, Ui.Text));
        _questionHost.Add(Ui.Muted(q.IsMultiple ? Loc.T("Exam.SelectMany") : Loc.T("Exam.SelectOne")));

        var locked = _locked[_index];
        for (var i = 0; i < q.Options.Count; i++) _questionHost.Add(OptionCard(q, q.Options[i], i, locked));

        if (!_session.AllowNavigation)
            _questionHost.Add(new Label { Text = "ⓘ  " + Loc.T("Exam.NoNavigation"), FontSize = 13, Margin = new Thickness(0, 6, 0, 0), LineBreakMode = LineBreakMode.WordWrap }.Tint(Label.TextColorProperty, Ui.Warning));

        _prev.IsVisible = _session.AllowNavigation;
        _prev.IsEnabled = _index > 0;
        _prev.Opacity = _index > 0 ? 1 : 0.4;
        Grid.SetColumn(_next, _session.AllowNavigation ? 1 : 0);
        Grid.SetColumnSpan(_next, _session.AllowNavigation ? 1 : 2);
        _next.Text = IsLast ? "✓  " + Loc.T("Exam.Submit") : Loc.T("Exam.Next") + "  ›";
        _next.Tint(VisualElement.BackgroundColorProperty, IsLast ? Ui.Success : Ui.Accent);
        _ = _scroll.ScrollToAsync(0, 0, false);
    }

    private View OptionCard(AttemptQuestionDto q, AttemptOptionDto option, int i, bool locked)
    {
        var on = _selected[_index].Contains(option.Id);
        var letter = ((char)('A' + i)).ToString();
        var badge = new Border
        {
            WidthRequest = 34, HeightRequest = 34, StrokeThickness = on ? 0 : 1.5,
            StrokeShape = q.IsMultiple ? new RoundRectangle { CornerRadius = 8 } : new Ellipse(),
            Content = new Label { Text = on ? "✓" : letter, FontSize = 15, FontAttributes = FontAttributes.Bold, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, TextColor = on ? Colors.White : null }
        };
        if (on) badge.Tint(VisualElement.BackgroundColorProperty, Ui.Accent);
        else
        {
            badge.Tint(VisualElement.BackgroundColorProperty, Ui.Surface).Tint(Border.StrokeProperty, Ui.Line);
            ((Label)badge.Content).Tint(Label.TextColorProperty, Ui.Dim);
        }
        var row = new Grid { ColumnSpacing = 14, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
        row.Add(badge, 0);
        row.Add(new Label { Text = option.Text, FontSize = 17, VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.WordWrap }.Tint(Label.TextColorProperty, Ui.Text), 1);

        var card = new Border { Padding = new Thickness(14, 14), StrokeThickness = on ? 2 : 1, StrokeShape = new RoundRectangle { CornerRadius = 16 }, Content = row, MinimumHeightRequest = 60 }
            .Tint(VisualElement.BackgroundColorProperty, on ? Ui.AccentSoft : Ui.Surface)
            .Tint(Border.StrokeProperty, on ? Ui.Accent : Ui.Line);
        card.Opacity = locked ? 0.6 : 1;
        SemanticProperties.SetDescription(card, $"{letter}. {option.Text}");
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await ToggleAsync(option.Id);
        card.GestureRecognizers.Add(tap);
        return card;
    }

    // ---------- answering ----------

    private async Task ToggleAsync(int optionId)
    {
        if (_finished || _locked[_index]) return;
        var set = _selected[_index];
        if (Q.IsMultiple)
        {
            if (!set.Remove(optionId)) set.Add(optionId);
        }
        else
        {
            set.Clear();
            set.Add(optionId);
        }
        try { HapticFeedback.Default.Perform(HapticFeedbackType.Click); } catch { /* optional */ }
        _pending[Q.QuestionId] = set.ToArray();
        Render();
        await FlushAsync();
    }

    private void Go(int index)
    {
        if (index < 0 || index >= Count) return;
        _index = index;
        Render();
    }

    private async Task NextAsync()
    {
        if (IsLast) { await FinishAsync(timeUp: false); return; }
        if (!_session.AllowNavigation)
        {
            if (_selected[_index].Count == 0 &&
                !await DisplayAlertAsync(Loc.T("Exam.Next"), Loc.T("Mobile.SkipLocked"), Loc.T("Exam.Next"), Loc.T("Common.Cancel"))) return;
            _locked[_index] = true;
        }
        Go(_index + 1);
    }

    private async Task ShowOverviewAsync()
    {
        var page = new ContentPage { Title = Loc.T("Exam.Questions") }.Themed();
        var grid = new Grid { ColumnSpacing = 10, RowSpacing = 10, Padding = 18 };
        for (var c = 0; c < 5; c++) grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        for (var i = 0; i < Count; i++)
        {
            if (i % 5 == 0) grid.RowDefinitions.Add(new RowDefinition(new GridLength(54)));
            var index = i;
            var done = _selected[i].Count > 0;
            var b = new Button { Text = (i + 1).ToString(), CornerRadius = 12, FontSize = 16, FontAttributes = FontAttributes.Bold, IsEnabled = _session.AllowNavigation || i == _index };
            if (done) { b.Tint(VisualElement.BackgroundColorProperty, Ui.Accent); b.TextColor = Colors.White; }
            else b.Tint(VisualElement.BackgroundColorProperty, Ui.SurfaceAlt).Tint(Button.TextColorProperty, Ui.Text);
            if (i == _index) { b.BorderWidth = 3; b.Tint(Button.BorderColorProperty, Ui.AccentText); }
            b.Clicked += async (_, _) => { Go(index); await Navigation.PopModalAsync(); };
            grid.Add(b, i % 5, i / 5);
        }
        var legend = Ui.Muted($"■ {Loc.T("Exam.LegendAnswered")}   □ {Loc.T("Exam.LegendOpen")}", 13);
        var close = Ui.Secondary(Loc.T("Common.Back"), async () => await Navigation.PopModalAsync());
        var submit = Ui.Primary("✓  " + Loc.T("Exam.Submit"), async () => { await Navigation.PopModalAsync(); await FinishAsync(false); });
        page.Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(0, 10, 0, 20), Spacing = 8,
                Children =
                {
                    new Label { Text = Loc.F("Exam.AnsweredOf", _selected.Count(s => s.Count > 0), Count), FontSize = 18, FontAttributes = FontAttributes.Bold, Margin = new Thickness(18, 8, 18, 0) }.Tint(Label.TextColorProperty, Ui.Text),
                    new ContentView { Content = legend, Padding = new Thickness(18, 0) },
                    grid,
                    new VerticalStackLayout { Padding = new Thickness(18, 0), Spacing = 10, Children = { submit, close } }
                }
            }
        };
        await Navigation.PushModalAsync(page);
    }

    // ---------- timer & saving ----------

    private async Task TickAsync()
    {
        UpdateTimer();
        if (_session.Deadline is { } d && DateTime.UtcNow + _clockOffset >= d && !_finished && !_submitting)
            await FinishAsync(timeUp: true);
        else if (_pending.Count > 0 && !_saving)
            await FlushAsync();
    }

    private void UpdateTimer()
    {
        if (_session.Deadline is not { } deadline) return;
        var left = deadline - (DateTime.UtcNow + _clockOffset);
        if (left < TimeSpan.Zero) left = TimeSpan.Zero;
        _timerLabel.Text = "⏱ " + (left.TotalHours >= 1 ? left.ToString(@"h\:mm\:ss") : left.ToString(@"mm\:ss"));
        _timerPill.BackgroundColor = left.TotalSeconds <= 60 ? Color.FromArgb("#DC2626") : Color.FromArgb("#33FFFFFF");
    }

    private void SetSaveState(string state) => _saveState.Text = state switch
    {
        "Saving" => "⟳  " + Loc.T("Exam.Saving"),
        "Offline" => "⚠  " + Loc.T("Exam.Offline"),
        _ => "✓  " + Loc.T("Exam.Saved")
    };

    private async Task FlushAsync()
    {
        if (_saving || _pending.Count == 0) return;
        _saving = true;
        SetSaveState("Saving");
        try
        {
            foreach (var (questionId, ids) in _pending.ToList())
            {
                await AppState.Api.SaveAnswerAsync(_session.AttemptId, new SaveAnswerRequest { QuestionId = questionId, SelectedOptionIds = ids });
                if (_pending.TryGetValue(questionId, out var latest) && latest == ids) _pending.Remove(questionId);
            }
            SetSaveState("Saved");
        }
        catch (ApiException ex) when (ex.Code is ApiErrorCode.TimeExpired or ApiErrorCode.AttemptClosed)
        {
            _pending.Clear();
            _saving = false;
            await FinishAsync(timeUp: true);
        }
        catch (ApiException ex) when (ex.Code is ApiErrorCode.SessionExpired or ApiErrorCode.Unauthorized)
        {
            _timer.Stop();
            App.ShowLogin(Loc.T("Login.SessionExpired"));
        }
        catch
        {
            SetSaveState("Offline");
        }
        finally { _saving = false; }
    }

    private async Task FinishAsync(bool timeUp)
    {
        if (_submitting || _finished) return;
        if (!timeUp)
        {
            var open = _selected.Count(s => s.Count == 0);
            var msg = open > 0 ? Loc.F("Exam.SubmitConfirmUnanswered", open) : Loc.T("Exam.SubmitConfirm");
            if (!await DisplayAlertAsync(Loc.T("Exam.SubmitTitle"), msg, Loc.T("Exam.Submit"), Loc.T("Common.Cancel"))) return;
        }
        _submitting = true;
        try
        {
            await FlushAsync();
            AttemptResultDto? result = null;
            try
            {
                result = await AppState.Api.SubmitAttemptAsync(_session.AttemptId);
            }
            catch (ApiException ex) when (ex.Code is ApiErrorCode.AttemptClosed or ApiErrorCode.TimeExpired)
            {
                result = (await AppState.Api.GetMyResultsAsync()).FirstOrDefault(r => r.AttemptId == _session.AttemptId);
            }
            if (result is null) throw new ApiException(ApiErrorCode.Unknown);
            _finished = true;
            _timer.Stop();
            if (timeUp) await DisplayAlertAsync(Loc.T("Exam.TimeUpTitle"), Loc.T("Exam.TimeUp"), Loc.T("Common.OK"));
            var resultPage = new ResultPage(result);
            Navigation.InsertPageBefore(resultPage, this);
            await Navigation.PopAsync();
        }
        catch (Exception ex)
        {
            if (ex is ApiException { Code: ApiErrorCode.SessionExpired or ApiErrorCode.Unauthorized }) { App.ShowLogin(Loc.T("Login.SessionExpired")); return; }
            await DisplayAlertAsync(Loc.T("Mobile.Error"), Loc.T("Exam.SubmitRetry") + "\n\n" + Loc.Error(ex), Loc.T("Common.OK"));
        }
        finally { _submitting = false; }
    }
}
