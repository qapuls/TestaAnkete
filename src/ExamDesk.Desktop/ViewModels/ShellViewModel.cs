using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ExamDesk.Core.Contracts;
using ExamDesk.Core.Domain;
using ExamDesk.Desktop.Services;

namespace ExamDesk.Desktop.ViewModels;

public abstract class PageViewModel : ViewModelBase
{
    public abstract string TitleKey { get; }
    public virtual string? SubtitleKey => null;
    /// <summary>Navigation entry that stays highlighted while this page is open.</summary>
    public virtual string? NavKey => null;
}

public sealed partial class NavItem : ObservableObject
{
    public NavItem(string key, string icon, Func<PageViewModel> factory)
    {
        Key = key;
        Icon = icon;
        Factory = factory;
        Localizer.Instance.LanguageChanged += (_, _) => OnPropertyChanged(nameof(Label));
    }

    public string Label => L.T(Key);

    public string Key { get; }
    public string Icon { get; }
    public Func<PageViewModel> Factory { get; }
    [ObservableProperty] private bool _isSelected;

    /// <summary>Set by the shell; invoked when the user selects this entry (mouse, keyboard or accessibility tools).</summary>
    internal Func<NavItem, Task>? Activate { get; set; }
    internal bool Silent { get; set; }

    partial void OnIsSelectedChanged(bool value)
    {
        if (value && !Silent && Activate is not null) _ = Activate(this);
    }
}

public sealed partial class ShellViewModel : ViewModelBase
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageTitle), nameof(PageSubtitle), nameof(IsExamMode))]
    private PageViewModel? _page;

    public ShellViewModel(SessionInfo user)
    {
        User = user;
        var role = user.Role;
        if (role == UserRole.Student)
        {
            Items.Add(new NavItem("Nav.Home", "\uE80F", () => new StudentHomeViewModel()));
            Items.Add(new NavItem("Nav.MyResults", "\uE8FD", () => new MyResultsViewModel()));
        }
        else
        {
            Items.Add(new NavItem("Nav.Dashboard", "\uE80F", () => new StaffHomeViewModel()));
            if (role >= UserRole.TestAdministrator) Items.Add(new NavItem("Nav.Tests", "\uE7BE", () => new TestsViewModel()));
            Items.Add(new NavItem("Nav.Results", "\uE9D2", () => new ResultsViewModel()));
            if (role >= UserRole.SystemAdministrator)
            {
                Items.Add(new NavItem("Nav.Users", "\uE716", () => new UsersViewModel()));
                Items.Add(new NavItem("Nav.Audit", "\uE81C", () => new AuditViewModel()));
            }
        }
        Items.Add(new NavItem("Nav.Settings", "\uE713", () => new SettingsViewModel()));
        foreach (var item in Items) item.Activate = NavigateAsync;
        Localizer.Instance.LanguageChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(PageTitle));
            OnPropertyChanged(nameof(PageSubtitle));
            OnPropertyChanged(nameof(RoleName));
        };
    }

    public SessionInfo User { get; }
    public ObservableCollection<NavItem> Items { get; } = new();
    public string RoleName => L.T($"Enum.UserRole.{User.Role}");
    public string ModeName => Backend.IsDemo ? L.T("Shell.DemoMode") : L.T("Shell.ServerMode");
    public bool IsDemo => Backend.IsDemo;
    public string PageTitle => Page is null ? "" : L.T(Page.TitleKey);
    public string? PageSubtitle => Page?.SubtitleKey is { } k ? L.T(k) : null;

    /// <summary>During a running test the navigation is hidden so the student can focus.</summary>
    public bool IsExamMode => Page is TakeTestViewModel { IsFinished: false };

    public async Task StartAsync()
    {
        await NavigateAsync(Items[0]);
        if (User.Role == UserRole.Student)
        {
            AttemptSessionDto? active = null;
            await RunAsync(async () => active = await Backend.GetActiveAttemptAsync(), showBusy: false);
            if (active is not null && Dialogs.Confirm(L.F("Exam.ResumePrompt", active.TestTitle), L.T("Exam.ResumeTitle"), L.T("Exam.Resume")))
                await OpenAttemptAsync(active);
        }
    }

    [RelayCommand]
    private Task NavigateAsync(NavItem item) => ShowAsync(item.Factory());

    public async Task ShowAsync(PageViewModel page)
    {
        if (Page is TakeTestViewModel { IsFinished: false }) return; // never leave a running test via navigation
        Page = page;
        var key = page.NavKey ?? Items.FirstOrDefault(i => i.Factory().GetType() == page.GetType())?.Key;
        foreach (var i in Items)
        {
            i.Silent = true;
            i.IsSelected = i.Key == key;
            i.Silent = false;
        }
        page.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TakeTestViewModel.IsFinished)) OnPropertyChanged(nameof(IsExamMode));
        };
        await page.LoadAsync();
    }

    public Task GoHomeAsync() => NavigateAsync(Items[0]);

    [RelayCommand]
    private Task LogoutAsync() => AppServices.Main.LogoutAsync();

    // ---------- student flows ----------

    public async Task OpenAccessCodeAsync(string code)
    {
        if (User.Role != UserRole.Student)
        {
            Dialogs.Info(L.T("Access.StudentsOnly"));
            return;
        }
        StudentTestDto? test = null;
        if (!await RunAsync(async () => test = await Backend.RedeemAccessCodeAsync(code))) return;
        await StartTestAsync(test!, code);
    }

    public async Task StartTestAsync(StudentTestDto test, string? accessCode = null)
    {
        if (test.InProgressAttemptId is null)
        {
            var details = L.F("Exam.StartDetails", test.QuestionCount,
                test.TimeLimitMinutes > 0 ? L.F("Common.Minutes", test.TimeLimitMinutes) : L.T("Common.NoLimit"),
                test.MaxAttempts > 0 ? $"{test.AttemptsUsed + 1} / {test.MaxAttempts}" : $"{test.AttemptsUsed + 1}");
            if (!Dialogs.Confirm(details, test.Title, L.T("Exam.Start"))) return;
        }
        AttemptSessionDto? session = null;
        if (!await RunAsync(async () => session = await Backend.StartAttemptAsync(new StartAttemptRequest { TestId = test.TestId, AccessCode = accessCode ?? test.AccessCode })))
            return;
        await OpenAttemptAsync(session!);
    }

    private Task OpenAttemptAsync(AttemptSessionDto session) => ShowAsync(new TakeTestViewModel(session, this));

    public Task ShowResultAsync(AttemptResultDto result) => ShowAsync(new ResultViewModel(result, this));

    public Task ShowReviewAsync(int attemptId, PageViewModel? returnTo = null) => ShowAsync(new ReviewViewModel(attemptId, this, returnTo));
}
