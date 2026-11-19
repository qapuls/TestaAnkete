using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ExamDesk.Core.Contracts;
using ExamDesk.Desktop.Services;

namespace ExamDesk.Desktop.ViewModels;

public sealed partial class StudentHomeViewModel : PageViewModel
{
    public override string TitleKey => "Home.Title";
    public override string? SubtitleKey => "Home.Subtitle";

    [ObservableProperty] private string _accessCode = "";
    [ObservableProperty] private DashboardDto? _stats;

    public ObservableCollection<StudentTestDto> Tests { get; } = new();
    public string Greeting => L.F("Home.Greeting", Backend.Session?.FullName);

    public override Task LoadAsync() => RunAsync(async () =>
    {
        var tests = await Backend.GetAvailableTestsAsync();
        Tests.Clear();
        foreach (var t in tests.OrderByDescending(t => t.InProgressAttemptId.HasValue).ThenByDescending(t => t.CanStart)) Tests.Add(t);
        Stats = await Backend.GetDashboardAsync();
    });

    [RelayCommand]
    private async Task OpenCodeAsync()
    {
        if (string.IsNullOrWhiteSpace(AccessCode)) return;
        var shell = (ShellViewModel)AppServices.Main.Current!;
        await shell.OpenAccessCodeAsync(AccessCode.Trim());
        AccessCode = "";
    }

    [RelayCommand]
    private Task StartAsync(StudentTestDto test) => ((ShellViewModel)AppServices.Main.Current!).StartTestAsync(test);
}

public sealed partial class AnswerOptionVm : ObservableObject
{
    public AnswerOptionVm(AttemptOptionDto dto, string letter, bool selected)
    {
        Id = dto.Id;
        Text = dto.Text;
        Letter = letter;
        _isSelected = selected;
    }

    public int Id { get; }
    public string Text { get; }
    public string Letter { get; }
    [ObservableProperty] private bool _isSelected;
}

public sealed partial class QuestionVm : ObservableObject
{
    public QuestionVm(AttemptQuestionDto dto)
    {
        Dto = dto;
        Options = dto.Options.Select((o, i) => new AnswerOptionVm(o, ((char)('A' + i)).ToString(), dto.SelectedOptionIds.Contains(o.Id))).ToList();
        _isAnswered = dto.SelectedOptionIds.Count > 0;
    }

    public AttemptQuestionDto Dto { get; }
    public int Number => Dto.Index;
    public List<AnswerOptionVm> Options { get; }
    [ObservableProperty] private bool _isAnswered;
    [ObservableProperty] private bool _isCurrent;
    [ObservableProperty] private bool _isLocked;
}

/// <summary>
/// The exam screen. Every selection is saved to the backend immediately (crash-safe); the server owns the clock
/// and the correct answers never reach this process.
/// </summary>
public sealed partial class TakeTestViewModel : PageViewModel
{
    private readonly ShellViewModel _shell;
    private readonly DispatcherTimer _timer;
    private readonly TimeSpan _clockOffset;
    private readonly Dictionary<int, int[]> _pending = new();
    private bool _saving;
    private bool _submitting;

    public override string TitleKey => "Exam.Title";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanGoBack), nameof(IsLast), nameof(ProgressText))]
    private QuestionVm _current;

    [ObservableProperty] private string _remainingText = "";
    [ObservableProperty] private bool _isTimeCritical;
    [ObservableProperty] private string _saveState = "Saved";
    [ObservableProperty] private bool _isFinished;
    [ObservableProperty] private int _answeredCount;

    public TakeTestViewModel(AttemptSessionDto session, ShellViewModel shell)
    {
        Session = session;
        _shell = shell;
        Questions = session.Questions.Select(q => new QuestionVm(q)).ToList();
        _clockOffset = session.ServerNow - DateTime.UtcNow;
        // Without free navigation, resume at the first unanswered question and lock the earlier ones.
        var start = session.AllowNavigation ? Questions[0] : Questions.FirstOrDefault(q => !q.IsAnswered) ?? Questions[^1];
        if (!session.AllowNavigation)
            foreach (var q in Questions.TakeWhile(q => q != start)) q.IsLocked = true;
        _current = start;
        start.IsCurrent = true;
        AnsweredCount = Questions.Count(q => q.IsAnswered);

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _timer.Tick += async (_, _) => await TickAsync();
        UpdateRemaining();
        _timer.Start();
    }

    public AttemptSessionDto Session { get; }
    public List<QuestionVm> Questions { get; }
    public bool HasTimeLimit => Session.Deadline is not null;
    public bool AllowNavigation => Session.AllowNavigation;
    public bool CanGoBack => AllowNavigation && Current.Number > 1;
    public bool IsLast => Current.Number == Questions.Count;
    public string ProgressText => L.F("Exam.Progress", Current.Number, Questions.Count);
    public double Progress => Questions.Count == 0 ? 0 : AnsweredCount * 100.0 / Questions.Count;

    partial void OnAnsweredCountChanged(int value) => OnPropertyChanged(nameof(Progress));

    private async Task TickAsync()
    {
        UpdateRemaining();
        if (Session.Deadline is { } deadline && DateTime.UtcNow + _clockOffset >= deadline && !_submitting && !IsFinished)
            await FinishAsync(timeUp: true);
        else if (_pending.Count > 0 && !_saving)
            await FlushAsync();
    }

    private void UpdateRemaining()
    {
        if (Session.Deadline is not { } deadline) { RemainingText = ""; return; }
        var left = deadline - (DateTime.UtcNow + _clockOffset);
        if (left < TimeSpan.Zero) left = TimeSpan.Zero;
        RemainingText = left.TotalHours >= 1 ? left.ToString(@"h\:mm\:ss") : left.ToString(@"mm\:ss");
        IsTimeCritical = left.TotalSeconds <= 60;
    }

    [RelayCommand]
    private async Task ToggleOptionAsync(AnswerOptionVm option)
    {
        if (IsFinished || Current.IsLocked) return;
        if (Current.Dto.IsMultiple) option.IsSelected = !option.IsSelected;
        else
        {
            foreach (var o in Current.Options) o.IsSelected = o == option;
        }
        var selected = Current.Options.Where(o => o.IsSelected).Select(o => o.Id).ToArray();
        Current.IsAnswered = selected.Length > 0;
        AnsweredCount = Questions.Count(q => q.IsAnswered);
        _pending[Current.Dto.QuestionId] = selected;
        await FlushAsync();
    }

    /// <summary>Sends unsaved answers; on network errors they stay queued and are retried by the timer.</summary>
    private async Task FlushAsync()
    {
        if (_saving || _pending.Count == 0) return;
        _saving = true;
        SaveState = "Saving";
        try
        {
            foreach (var (questionId, ids) in _pending.ToList())
            {
                await Backend.SaveAnswerAsync(Session.AttemptId, new SaveAnswerRequest { QuestionId = questionId, SelectedOptionIds = ids });
                if (_pending.TryGetValue(questionId, out var latest) && latest == ids) _pending.Remove(questionId);
            }
            SaveState = "Saved";
        }
        catch (ApiException ex) when (ex.Code is ApiErrorCode.TimeExpired or ApiErrorCode.AttemptClosed)
        {
            _pending.Clear();
            await FinishAsync(timeUp: true);
        }
        catch (ApiException ex) when (ex.Code is ApiErrorCode.SessionExpired or ApiErrorCode.Unauthorized)
        {
            _timer.Stop();
            AppServices.Main.OnSessionExpired();
        }
        catch (Exception ex)
        {
            Log.Error("Saving answer failed; will retry", ex);
            SaveState = "Offline";
        }
        finally { _saving = false; }
    }

    [RelayCommand]
    private void Next()
    {
        if (IsLast) return;
        if (!AllowNavigation) Current.IsLocked = true;
        GoTo(Questions[Current.Number]);
    }

    [RelayCommand]
    private void Previous()
    {
        if (CanGoBack) GoTo(Questions[Current.Number - 2]);
    }

    [RelayCommand]
    private void Jump(QuestionVm q)
    {
        if (AllowNavigation) GoTo(q);
    }

    private void GoTo(QuestionVm q)
    {
        Current.IsCurrent = false;
        Current = q;
        q.IsCurrent = true;
    }

    [RelayCommand]
    private Task SubmitAsync() => FinishAsync(timeUp: false);

    private async Task FinishAsync(bool timeUp)
    {
        if (_submitting || IsFinished) return;
        if (!timeUp)
        {
            var unanswered = Questions.Count(q => !q.IsAnswered);
            var msg = unanswered > 0 ? L.F("Exam.SubmitConfirmUnanswered", unanswered) : L.T("Exam.SubmitConfirm");
            if (!Dialogs.Confirm(msg, L.T("Exam.SubmitTitle"), L.T("Exam.Submit"))) return;
        }
        _submitting = true;
        try
        {
            await FlushAsync();
            AttemptResultDto? result = null;
            // Retry a few times so a short network outage does not lose the submission.
            for (var attempt = 0; attempt < 3 && result is null; attempt++)
            {
                try { result = await Backend.SubmitAttemptAsync(Session.AttemptId); }
                catch (ApiException ex) when (ex.Code == ApiErrorCode.ServerUnavailable && attempt < 2) { await Task.Delay(1500); }
            }
            _timer.Stop();
            IsFinished = true;
            if (timeUp) Dialogs.Info(L.T("Exam.TimeUp"), L.T("Exam.TimeUpTitle"));
            await _shell.ShowResultAsync(result!);
        }
        catch (ApiException ex) when (ex.Code is ApiErrorCode.SessionExpired or ApiErrorCode.Unauthorized)
        {
            _timer.Stop();
            AppServices.Main.OnSessionExpired();
        }
        catch (Exception ex)
        {
            Log.Error("Submit failed", ex);
            Dialogs.Error(ErrorText.For(ex) + Environment.NewLine + L.T("Exam.SubmitRetry"));
        }
        finally { _submitting = false; }
    }
}

public sealed partial class ResultViewModel : PageViewModel
{
    private readonly ShellViewModel _shell;

    public ResultViewModel(AttemptResultDto result, ShellViewModel shell)
    {
        Result = result;
        _shell = shell;
    }

    public override string TitleKey => "Result.Title";
    public override string? NavKey => "Nav.Home";
    public AttemptResultDto Result { get; }

    [RelayCommand]
    private Task ReviewAsync() => _shell.ShowReviewAsync(Result.AttemptId, this);

    [RelayCommand]
    private Task HomeAsync() => _shell.GoHomeAsync();
}

public sealed partial class ReviewViewModel : PageViewModel
{
    private readonly int _attemptId;
    private readonly ShellViewModel _shell;
    private readonly PageViewModel? _returnTo;

    [ObservableProperty] private AttemptReviewDto? _review;
    [ObservableProperty] private bool _onlyMistakes = true;

    public ReviewViewModel(int attemptId, ShellViewModel shell, PageViewModel? returnTo)
    {
        _attemptId = attemptId;
        _shell = shell;
        _returnTo = returnTo;
    }

    public override string TitleKey => "Review.Title";
    /// <summary>A teacher or administrator looks at a student's answers: say "Student's answer", not "Your answer".</summary>
    public bool IsStaffView => Backend.Session?.Role is not null and not ExamDesk.Core.Domain.UserRole.Student;
    public override string? SubtitleKey => IsStaffView ? "Review.SubtitleStaff" : "Review.Subtitle";
    public string ChosenLabel => L.T(IsStaffView ? "Review.StudentAnswer" : "Review.YourAnswer");
    public override string? NavKey => _returnTo?.NavKey ?? "Nav.MyResults";

    public IEnumerable<ReviewItemDto> Items =>
        Review?.Items.Where(i => !OnlyMistakes || !i.IsCorrect) ?? Enumerable.Empty<ReviewItemDto>();

    public bool NoMistakes => Review is not null && OnlyMistakes && !Items.Any();

    partial void OnOnlyMistakesChanged(bool value)
    {
        OnPropertyChanged(nameof(Items));
        OnPropertyChanged(nameof(NoMistakes));
    }

    partial void OnReviewChanged(AttemptReviewDto? value)
    {
        OnPropertyChanged(nameof(Items));
        OnPropertyChanged(nameof(NoMistakes));
    }

    public override Task LoadAsync() => RunAsync(async () => Review = await Backend.GetAttemptReviewAsync(_attemptId));

    [RelayCommand]
    private Task BackAsync() => _returnTo is null ? _shell.GoHomeAsync() : _shell.ShowAsync(_returnTo);
}

public sealed partial class MyResultsViewModel : PageViewModel
{
    public override string TitleKey => "MyResults.Title";
    public override string? SubtitleKey => "MyResults.Subtitle";

    public ObservableCollection<AttemptResultDto> Results { get; } = new();

    public override Task LoadAsync() => RunAsync(async () =>
    {
        Results.Clear();
        foreach (var r in await Backend.GetMyResultsAsync()) Results.Add(r);
    });

    [RelayCommand]
    private Task ReviewAsync(AttemptResultDto r) => ((ShellViewModel)AppServices.Main.Current!).ShowReviewAsync(r.AttemptId, this);

    [RelayCommand]
    private Task OpenAsync(AttemptResultDto r) => ((ShellViewModel)AppServices.Main.Current!).ShowResultAsync(r);
}
