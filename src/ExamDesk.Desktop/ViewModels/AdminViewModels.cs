using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ExamDesk.Core.Contracts;
using ExamDesk.Core.Domain;
using ExamDesk.Core.Excel;
using ExamDesk.Core.Qr;
using ExamDesk.Core.Security;
using ExamDesk.Desktop.Services;

namespace ExamDesk.Desktop.ViewModels;

public sealed record HistogramBar(string Label, int Count, double Height);

public sealed partial class ResultsViewModel : PageViewModel
{
    public override string TitleKey => "Results.Title";
    public override string? SubtitleKey => "Results.Subtitle";

    [ObservableProperty] private string _studentQuery = "";
    [ObservableProperty] private TestSummaryDto? _selectedTest;
    [ObservableProperty] private DateTime? _from;
    [ObservableProperty] private DateTime? _to;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasSelection))] private ResultRowDto? _selected;
    /// <summary>"Review" works on the chosen row, so it is enabled only when a row is selected.</summary>
    public bool HasSelection => Selected is not null;

    [ObservableProperty] private int _count;
    [ObservableProperty] private double? _average;
    [ObservableProperty] private double? _median;
    [ObservableProperty] private double? _passRate;
    [ObservableProperty] private double? _best;
    [ObservableProperty] private double? _worst;

    public ObservableCollection<TestSummaryDto> TestChoices { get; } = new();
    public ObservableCollection<ResultRowDto> Rows { get; } = new();
    public ObservableCollection<HistogramBar> Histogram { get; } = new();

    public override async Task LoadAsync()
    {
        await RunAsync(async () =>
        {
            TestChoices.Clear();
            TestChoices.Add(new TestSummaryDto { Id = 0, Title = L.T("Results.AllTests") });
            foreach (var t in await Backend.GetTestsAsync()) TestChoices.Add(t);
            SelectedTest = TestChoices[0];
        });
        await SearchAsync();
    }

    [RelayCommand]
    private Task SearchAsync() => RunAsync(async () =>
    {
        var rows = await Backend.SearchResultsAsync(new ResultFilter
        {
            StudentQuery = string.IsNullOrWhiteSpace(StudentQuery) ? null : StudentQuery,
            TestId = SelectedTest is { Id: > 0 } t ? t.Id : null,
            From = From is { } f ? DateTime.SpecifyKind(f.Date, DateTimeKind.Local).ToUniversalTime() : null,
            To = To is { } to ? DateTime.SpecifyKind(to.Date.AddDays(1), DateTimeKind.Local).ToUniversalTime() : null
        });
        Rows.Clear();
        foreach (var r in rows) Rows.Add(r);
        ComputeStats();
    });

    [RelayCommand]
    private async Task ClearAsync()
    {
        StudentQuery = "";
        SelectedTest = TestChoices.FirstOrDefault();
        From = To = null;
        await SearchAsync();
    }

    private void ComputeStats()
    {
        var finished = Rows.Where(r => r.Status != AttemptStatus.InProgress).ToList();
        Count = finished.Count;
        var scores = finished.Select(r => r.Percent).OrderBy(p => p).ToList();
        Average = scores.Count == 0 ? null : Math.Round(scores.Average(), 1);
        Median = scores.Count == 0 ? null : scores.Count % 2 == 1 ? scores[scores.Count / 2] : Math.Round((scores[scores.Count / 2 - 1] + scores[scores.Count / 2]) / 2, 1);
        Best = scores.Count == 0 ? null : scores[^1];
        Worst = scores.Count == 0 ? null : scores[0];
        var withPass = finished.Where(r => r.Passed is not null).ToList();
        PassRate = withPass.Count == 0 ? null : Math.Round(withPass.Count(r => r.Passed == true) * 100.0 / withPass.Count, 1);

        var buckets = new int[10];
        foreach (var s in scores) buckets[Math.Min(9, (int)(s / 10))]++;
        var max = Math.Max(1, buckets.Max());
        Histogram.Clear();
        for (var i = 0; i < 10; i++) Histogram.Add(new HistogramBar($"{i * 10}", buckets[i], buckets[i] / (double)max));
    }

    [RelayCommand]
    private Task ReviewAsync(ResultRowDto? row) =>
        row is null ? Task.CompletedTask : ((ShellViewModel)AppServices.Main.Current!).ShowReviewAsync(row.AttemptId, this);

    [RelayCommand]
    private void Export(string format)
    {
        if (Rows.Count == 0) { Dialogs.Info(L.T("Results.NothingToExport")); return; }
        var columns = ResultExporter.DefaultColumns(L.T);
        var name = $"ExamDesk-results-{DateTime.Now:yyyyMMdd-HHmm}";
        var path = format == "csv" ? Dialogs.SaveFile(Dialogs.CsvFilter, name + ".csv") : Dialogs.SaveFile(Dialogs.ExcelFilter, name + ".xlsx");
        if (path is null) return;
        try
        {
            File.WriteAllBytes(path, format == "csv" ? ResultExporter.ToCsv(Rows, columns, Localizer.Regional) : ResultExporter.ToXlsx(Rows, columns, L.T("Results.Title")));
            Dialogs.Success(L.F("Common.SavedTo", path));
        }
        catch (IOException ex) { Dialogs.Error(ex.Message); }
    }
}

public sealed partial class UsersViewModel : PageViewModel
{
    public override string TitleKey => "Users.Title";
    public override string? SubtitleKey => "Users.Subtitle";

    [ObservableProperty] private string _query = "";
    [ObservableProperty] private UserRole? _roleFilter;
    [ObservableProperty] private UserDto? _selected;
    [ObservableProperty] private bool _isEditing;

    // edit form
    [ObservableProperty] private int? _editId;
    [ObservableProperty] private string _editUsername = "";
    [ObservableProperty] private string _editFullName = "";
    [ObservableProperty] private string? _editEmail;
    [ObservableProperty] private string? _editStudentNumber;
    [ObservableProperty] private UserRole _editRole = UserRole.Student;
    [ObservableProperty] private bool _editActive = true;
    [ObservableProperty] private string _editPassword = "";
    [ObservableProperty] private bool _editMustChange = true;

    public ObservableCollection<UserDto> Users { get; } = new();
    public IReadOnlyList<UserRole> Roles { get; } = Enum.GetValues<UserRole>();
    public List<Choice<UserRole?>> RoleFilters { get; } =
        new[] { new Choice<UserRole?>(null, L.T("Users.AllRoles")) }
            .Concat(Enum.GetValues<UserRole>().Select(r => new Choice<UserRole?>(r, L.T($"Enum.UserRole.{r}")))).ToList();

    [ObservableProperty] private Choice<UserRole?>? _roleChoice;

    public UsersViewModel() => _roleChoice = RoleFilters[0];

    // ---------- bulk accounts from Excel ----------

    [RelayCommand]
    private void DownloadUserTemplate()
    {
        var path = Dialogs.SaveFile(Dialogs.ExcelFilter, "ExamDesk-users-template.xlsx");
        if (path is null) return;
        File.WriteAllBytes(path, ExamDesk.Core.Excel.UserListExcel.CreateTemplate());
        Dialogs.Success(L.F("Common.SavedTo", path));
    }

    /// <summary>
    /// Creates accounts from an Excel list. Every person gets a temporary password; the list with the passwords is saved
    /// once for handing out (it is not stored anywhere else) and the users must change the password at the first sign-in.
    /// </summary>
    [RelayCommand]
    private async Task ImportUsersAsync()
    {
        var path = Dialogs.OpenFile(Dialogs.ExcelFilter, L.T("Users.Import.Choose"));
        if (path is null) return;
        List<UserImportRow> rows;
        List<(int Row, string Key)> errors;
        try
        {
            using var stream = File.OpenRead(path);
            rows = ExamDesk.Core.Excel.UserListExcel.Parse(stream, out errors);
        }
        catch (IOException ex) { Dialogs.Error(ex.Message); return; }

        var problems = string.Join(Environment.NewLine, errors.Take(15).Select(e => e.Row > 0 ? L.F("Users.Import.RowError", e.Row, L.T(e.Key)) : L.T(e.Key)));
        if (rows.Count == 0) { Dialogs.Error(L.T("Users.Import.Nothing") + (problems.Length > 0 ? Environment.NewLine + Environment.NewLine + problems : "")); return; }

        var summary = string.Join(", ", rows.GroupBy(r => r.Role).Select(g => $"{L.T($"Enum.UserRole.{g.Key}")}: {g.Count()}"));
        var text = L.F("Users.Import.Confirm", rows.Count, summary) + (problems.Length > 0 ? Environment.NewLine + Environment.NewLine + L.T("Users.Import.Skipped") + Environment.NewLine + problems : "");
        if (!Dialogs.Confirm(text, L.T("Users.Import.Title"), L.T("Users.Import.Create"))) return;

        List<UserImportResultDto>? results = null;
        if (!await RunAsync(async () => results = await Backend.ImportUsersAsync(rows))) return;
        await LoadAsync();

        var created = results!.Count(r => r.Error is null);
        var save = Dialogs.SaveFile(Dialogs.ExcelFilter, $"ExamDesk-accounts-{DateTime.Now:yyyyMMdd-HHmm}.xlsx", L.T("Users.Import.SaveTitle"));
        if (save is not null)
            File.WriteAllBytes(save, ExamDesk.Core.Excel.UserListExcel.CreateCredentials(results!, L.T));
        Dialogs.Info(L.F("Users.Import.Done", created, results!.Count - created) + Environment.NewLine + Environment.NewLine + L.T("Users.Import.Warning"));
    }

    partial void OnRoleChoiceChanged(Choice<UserRole?>? value)
    {
        RoleFilter = value?.Value;
        _ = LoadAsync();
    }

    partial void OnSelectedChanged(UserDto? value)
    {
        if (value is null) return;
        EditId = value.Id;
        EditUsername = value.Username;
        EditFullName = value.FullName;
        EditEmail = value.Email;
        EditStudentNumber = value.StudentNumber;
        EditRole = value.Role;
        EditActive = value.IsActive;
        EditPassword = "";
        EditMustChange = false;
        IsEditing = true;
    }

    public override Task LoadAsync() => RunAsync(async () =>
    {
        var id = Selected?.Id;
        Users.Clear();
        foreach (var u in await Backend.GetUsersAsync(new UserFilter { Query = Query, Role = RoleFilter })) Users.Add(u);
        if (id is not null) Selected = Users.FirstOrDefault(u => u.Id == id);
    });

    [RelayCommand]
    private Task SearchAsync() => LoadAsync();

    [RelayCommand]
    private void New()
    {
        Selected = null;
        EditId = null;
        EditUsername = EditFullName = EditPassword = "";
        EditEmail = EditStudentNumber = null;
        EditRole = UserRole.Student;
        EditActive = true;
        EditMustChange = true;
        IsEditing = true;
    }

    [RelayCommand]
    private void CloseEditor()
    {
        IsEditing = false;
        Selected = null;
    }

    [RelayCommand]
    private void GeneratePassword()
    {
        const string sets = "ABCDEFGHJKLMNPQRSTUVWXYZ|abcdefghijkmnopqrstuvwxyz|23456789|#$%&*+-=?@";
        var groups = sets.Split('|');
        var chars = groups.Select(g => g[System.Security.Cryptography.RandomNumberGenerator.GetInt32(g.Length)]).ToList();
        var all = string.Concat(groups);
        while (chars.Count < 14) chars.Add(all[System.Security.Cryptography.RandomNumberGenerator.GetInt32(all.Length)]);
        EditPassword = new string(chars.OrderBy(_ => System.Security.Cryptography.RandomNumberGenerator.GetInt32(1000)).ToArray());
    }

    [RelayCommand]
    private void CopyPassword()
    {
        if (EditPassword.Length > 0) try { Clipboard.SetText(EditPassword); } catch (Exception ex) { Log.Error("Clipboard", ex); }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var request = new UserSaveRequest
        {
            Id = EditId,
            Username = EditUsername,
            FullName = EditFullName,
            Email = EditEmail,
            StudentNumber = EditStudentNumber,
            Role = EditRole,
            IsActive = EditActive,
            NewPassword = string.IsNullOrEmpty(EditPassword) ? null : EditPassword,
            MustChangePassword = EditMustChange
        };
        UserDto? saved = null;
        if (!await RunAsync(async () => saved = await Backend.SaveUserAsync(request))) return;
        EditPassword = "";
        await LoadAsync();
        Selected = Users.FirstOrDefault(u => u.Id == saved!.Id);
        Dialogs.Success(L.T("Users.Saved"));
    }

    [RelayCommand]
    private async Task UnlockAsync()
    {
        if (EditId is not { } id) return;
        if (await RunAsync(() => Backend.UnlockUserAsync(id))) await LoadAsync();
    }

    [RelayCommand]
    private async Task AnonymizeAsync()
    {
        if (EditId is not { } id) return;
        if (!Dialogs.Confirm(L.F("Users.AnonymizeConfirm", EditFullName), L.T("Users.Anonymize"), L.T("Users.Anonymize"), danger: true)) return;
        if (await RunAsync(() => Backend.AnonymizeUserAsync(id)))
        {
            IsEditing = false;
            await LoadAsync();
        }
    }
}

public sealed partial class AuditViewModel : PageViewModel
{
    public override string TitleKey => "Audit.Title";
    public override string? SubtitleKey => "Audit.Subtitle";

    [ObservableProperty] private string _query = "";
    [ObservableProperty] private Choice<AuditCategory?>? _category;
    [ObservableProperty] private DateTime? _from;
    [ObservableProperty] private DateTime? _to;
    [ObservableProperty] private bool _onlyFailures;

    public ObservableCollection<AuditEntryDto> Entries { get; } = new();
    public List<Choice<AuditCategory?>> Categories { get; } =
        new[] { new Choice<AuditCategory?>(null, L.T("Audit.AllCategories")) }
            .Concat(Enum.GetValues<AuditCategory>().Select(c => new Choice<AuditCategory?>(c, L.T($"Enum.AuditCategory.{c}")))).ToList();

    public override Task LoadAsync()
    {
        Category ??= Categories[0];
        return SearchAsync();
    }

    [RelayCommand]
    private Task SearchAsync() => RunAsync(async () =>
    {
        var list = await Backend.SearchAuditAsync(new AuditFilter
        {
            Category = Category?.Value,
            Query = Query,
            From = From is { } f ? DateTime.SpecifyKind(f.Date, DateTimeKind.Local).ToUniversalTime() : null,
            To = To is { } t ? DateTime.SpecifyKind(t.Date.AddDays(1), DateTimeKind.Local).ToUniversalTime() : null,
            OnlyFailures = OnlyFailures
        });
        Entries.Clear();
        foreach (var e in list) Entries.Add(e);
    });
    [RelayCommand]
    private async Task ClearAsync()
    {
        Query = "";
        Category = Categories[0];
        From = To = null;
        OnlyFailures = false;
        await SearchAsync();
    }
}

public sealed partial class SettingsViewModel : PageViewModel
{
    public override string TitleKey => "Settings.Title";
    public override string? SubtitleKey => "Settings.Subtitle";

    [ObservableProperty] private AppTheme _theme = AppServices.Settings.Theme;

    // password
    [ObservableProperty] private string _currentPassword = "";
    [ObservableProperty] private string _newPassword = "";
    [ObservableProperty] private string _confirmPassword = "";

    // MFA
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ShowEnableMfa))] private bool _mfaEnabled = Backend.Session?.MfaEnabled == true;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ShowEnableMfa))] private MfaSetupDto? _mfaSetup;

    public bool ShowEnableMfa => !MfaEnabled && MfaSetup is null;
    [ObservableProperty] private ImageSource? _mfaQr;
    [ObservableProperty] private string _mfaCode = "";
    [ObservableProperty] private string _mfaDisablePassword = "";

    // data
    [ObservableProperty] private RetentionReportDto? _retention;

    public List<LanguageChoice> LanguageChoices { get; } = LanguageChoice.Build();

    public SettingsViewModel() => Localizer.Instance.LanguageChanged += (_, _) => OnPropertyChanged(nameof(ConnectionText));
    public bool IsSystemAdmin => Backend.Session?.Role == UserRole.SystemAdministrator;
    public bool IsStaff => Backend.Session?.Role >= UserRole.TestAdministrator;
    public bool CanBackup => Backend.IsDemo && AppServices.Backup is not null && IsSystemAdmin;
    public string ConnectionText => Backend.IsDemo ? L.T("Settings.DemoConnection") : Backend.Endpoint;
    public string DataFolder => AppPaths.LocalDir;
    /// <summary>Only the full version talks to a server; the demo and a pre-set (server.json) installation have nothing to change.</summary>
    public bool CanChangeConnection => Edition.IsFull && !AppServices.ServerManaged;
    public string Version => typeof(SettingsViewModel).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
    public string Runtime => $".NET {Environment.Version} · {(Environment.Is64BitProcess ? "x64" : "x86")} · {Environment.OSVersion.VersionString}";

    [RelayCommand]
    private void SetLanguage(string code)
    {
        LanguageChoice.Apply(LanguageChoices, code);
        OnPropertyChanged(nameof(ConnectionText));
    }

    partial void OnThemeChanged(AppTheme value)
    {
        AppServices.Settings.Theme = value;
        AppServices.Settings.Save();
        ThemeService.Apply(value);
    }

    [RelayCommand]
    private async Task ChangePasswordAsync()
    {
        if (NewPassword != ConfirmPassword) { Dialogs.Error(L.T("Password.Mismatch")); return; }
        if (await RunAsync(() => Backend.ChangePasswordAsync(new ChangePasswordRequest { CurrentPassword = CurrentPassword, NewPassword = NewPassword })))
        {
            CurrentPassword = NewPassword = ConfirmPassword = "";
            Dialogs.Success(L.T("Password.Changed"));
        }
    }

    [RelayCommand]
    private Task BeginMfaAsync() => RunAsync(async () =>
    {
        MfaSetup = await Backend.BeginMfaSetupAsync();
        var png = QrCodeService.GeneratePng(MfaSetup.OtpAuthUri, 8);
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.StreamSource = new MemoryStream(png);
        bmp.EndInit();
        bmp.Freeze();
        MfaQr = bmp;
    });

    [RelayCommand]
    private async Task ConfirmMfaAsync()
    {
        if (await RunAsync(() => Backend.ConfirmMfaSetupAsync(MfaCode)))
        {
            MfaEnabled = true;
            MfaSetup = null;
            MfaQr = null;
            MfaCode = "";
            Dialogs.Success(L.T("Mfa.Enabled"));
        }
    }

    [RelayCommand]
    private void CancelMfa()
    {
        MfaSetup = null;
        MfaQr = null;
        MfaCode = "";
    }

    [RelayCommand]
    private async Task DisableMfaAsync()
    {
        if (await RunAsync(() => Backend.DisableMfaAsync(MfaDisablePassword)))
        {
            MfaEnabled = false;
            MfaDisablePassword = "";
            Dialogs.Success(L.T("Mfa.Disabled"));
        }
    }

    [RelayCommand]
    private void BackupNow()
    {
        if (AppServices.Backup is null) return;
        var path = Dialogs.SaveFile(Dialogs.BackupFilter, $"examdesk-backup-{DateTime.Now:yyyyMMdd-HHmm}.db");
        if (path is null) return;
        try
        {
            AppServices.Backup.CreateBackup(path);
            Dialogs.Success(L.F("Common.SavedTo", path));
        }
        catch (Exception ex) { Log.Error("Backup failed", ex); Dialogs.Error(ex.Message); }
    }

    [RelayCommand]
    private void Restore()
    {
        if (AppServices.Backup is null) return;
        var path = Dialogs.OpenFile(Dialogs.BackupFilter);
        if (path is null) return;
        if (!Dialogs.Confirm(L.T("Backup.RestoreConfirm"), L.T("Backup.Restore"), L.T("Backup.Restore"), danger: true)) return;
        try
        {
            AppServices.Backup.Restore(path);
            Log.Info($"Database restored from {path}");
            Dialogs.Info(L.T("Backup.Restored"));
            App.Restart();
        }
        catch (Exception ex) { Log.Error("Restore failed", ex); Dialogs.Error(L.T("Backup.RestoreFailed") + Environment.NewLine + ex.Message); }
    }

    [RelayCommand]
    private void OpenFolder(string which)
    {
        var dir = which == "backups" ? AppPaths.BackupDir : which == "logs" ? AppPaths.LogDir : AppPaths.LocalDir;
        Directory.CreateDirectory(dir);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
    }

    [RelayCommand]
    private Task RunRetentionAsync() => RunAsync(async () => Retention = await Backend.RunRetentionAsync());

    [RelayCommand]
    private async Task ChangeConnectionAsync()
    {
        if (!Dialogs.Confirm(L.T("Settings.ConnectionSignOut"), null, L.T("Shell.Logout"))) return;
        await AppServices.Main.LogoutAsync();
        if (AppServices.Main.Current is LoginViewModel login) login.ShowConnection = true;
    }
}
