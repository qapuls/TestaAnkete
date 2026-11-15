using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ExamDesk.Core.Contracts;
using ExamDesk.Core.Excel;
using ExamDesk.Core.Qr;
using ExamDesk.Desktop.Services;

namespace ExamDesk.Desktop.ViewModels;

public sealed partial class StaffHomeViewModel : PageViewModel
{
    public override string TitleKey => "Dashboard.Title";
    public override string? SubtitleKey => "Dashboard.Subtitle";

    [ObservableProperty] private DashboardDto? _stats;

    public string Greeting => L.F("Home.Greeting", Backend.Session?.FullName);
    public bool CanManageTests => Backend.Session?.Role >= Core.Domain.UserRole.Teacher;

    public override Task LoadAsync() => RunAsync(async () => Stats = await Backend.GetDashboardAsync());

    [RelayCommand]
    private Task GoAsync(string key)
    {
        var shell = (ShellViewModel)AppServices.Main.Current!;
        var item = shell.Items.FirstOrDefault(i => i.Key == key);
        return item is null ? Task.CompletedTask : shell.NavigateCommand.ExecuteAsync(item);
    }

    [RelayCommand]
    private Task OpenReviewAsync(ResultRowDto row) => ((ShellViewModel)AppServices.Main.Current!).ShowReviewAsync(row.AttemptId, this);
}

public sealed partial class TestsViewModel : PageViewModel
{
    public override string TitleKey => "Tests.Title";
    public override string? SubtitleKey => "Tests.Subtitle";

    [ObservableProperty] private string _search = "";
    [ObservableProperty] private bool _showCategories;
    [ObservableProperty] private CategoryDto? _selectedCategory;
    [ObservableProperty] private string _categoryName = "";

    private List<TestSummaryDto> _all = new();
    public ObservableCollection<TestSummaryDto> Tests { get; } = new();
    public ObservableCollection<CategoryDto> Categories { get; } = new();

    /// <summary>"Mine", "Library" (shared templates) or "All" (administrators).</summary>
    [ObservableProperty] private string _scope = Backend.Session?.Role >= Core.Domain.UserRole.TestAdministrator ? "All" : "Mine";

    public bool IsAdmin => Backend.Session?.Role >= Core.Domain.UserRole.TestAdministrator;
    /// <summary>The author column is pointless when only the user's own tests are listed.</summary>
    public bool ShowAuthor => Scope != "Mine";
    public int MyCount => _all.Count(IsMine);
    public int LibraryCount => _all.Count(t => t.IsSharedTemplate);

    private bool IsMine(TestSummaryDto t) => t.OwnerId == Backend.Session?.UserId || (!IsAdmin && t.CanEdit);

    partial void OnScopeChanged(string value)
    {
        OnPropertyChanged(nameof(ShowAuthor));
        ApplyFilter();
    }

    partial void OnSearchChanged(string value) => ApplyFilter();

    partial void OnSelectedCategoryChanged(CategoryDto? value) => CategoryName = value?.Name ?? "";

    private void ApplyFilter()
    {
        Tests.Clear();
        var scoped = Scope switch
        {
            "Library" => _all.Where(t => t.IsSharedTemplate),
            "Mine" => _all.Where(IsMine),
            // Teachers: their own tests plus everything they can use (published tests to supervise, shared templates).
            _ => IsAdmin ? _all : _all.Where(t => IsMine(t) || t.IsPublished || t.IsSharedTemplate)
        };
        foreach (var t in scoped.Where(t => string.IsNullOrWhiteSpace(Search)
                                          || t.Title.Contains(Search, StringComparison.CurrentCultureIgnoreCase)
                                          || (t.CategoryName?.Contains(Search, StringComparison.CurrentCultureIgnoreCase) ?? false)))
            Tests.Add(t);
    }

    public override Task LoadAsync() => RunAsync(async () =>
    {
        _all = await Backend.GetTestsAsync();
        ApplyFilter();
        OnPropertyChanged(nameof(MyCount));
        OnPropertyChanged(nameof(LibraryCount));
        Categories.Clear();
        foreach (var c in await Backend.GetCategoriesAsync()) Categories.Add(c);
    });

    private static ShellViewModel Shell => (ShellViewModel)AppServices.Main.Current!;

    [RelayCommand]
    private Task NewAsync() => Shell.ShowAsync(new TestEditorViewModel(0));

    [RelayCommand]
    private Task EditAsync(TestSummaryDto? t) =>
        t is null ? Task.CompletedTask : t.CanEdit ? Shell.ShowAsync(new TestEditorViewModel(t.Id)) : UseTemplateAsync(t);

    /// <summary>Access code / QR page for a published test (also for teachers supervising someone else's test).</summary>
    [RelayCommand]
    private Task OpenCodesAsync(TestSummaryDto t) => Shell.ShowAsync(new AccessCodesViewModel(t));

    /// <summary>Copies a shared template (or an own test) into a new draft owned by the current user and opens it.</summary>
    [RelayCommand]
    private async Task UseTemplateAsync(TestSummaryDto t)
    {
        if (!Dialogs.Confirm(L.F("Tests.UseTemplateConfirm", t.Title), L.T("Tests.UseTemplate"), L.T("Tests.UseTemplate"))) return;
        TestDetailDto? copy = null;
        if (await RunAsync(async () => copy = await Backend.CopyTestAsync(t.Id, L.T("Tests.CopySuffix"))))
            await Shell.ShowAsync(new TestEditorViewModel(copy!.Id));
    }

    [RelayCommand]
    private async Task DeleteAsync(TestSummaryDto t)
    {
        if (!Dialogs.Confirm(L.F("Tests.DeleteConfirm", t.Title), L.T("Tests.Delete"), L.T("Common.Delete"), danger: true)) return;
        if (await RunAsync(() => Backend.DeleteTestAsync(t.Id))) await LoadAsync();
    }

    [RelayCommand]
    private void DownloadTemplate()
    {
        var path = Dialogs.SaveFile(Dialogs.ExcelFilter, "ExamDesk-question-template.xlsx");
        if (path is null) return;
        File.WriteAllBytes(path, QuestionTemplateWriter.Create());
        Dialogs.Success(L.F("Common.SavedTo", path));
    }

    /// <summary>Creates a new test from an Excel file (one file per test).</summary>
    [RelayCommand]
    private async Task ImportNewAsync()
    {
        var path = Dialogs.OpenFile(Dialogs.ExcelFilter, L.T("Import.ChooseFile"));
        if (path is null) return;
        var bytes = await File.ReadAllBytesAsync(path);
        var parsed = new QuestionExcelImporter().Parse(new MemoryStream(bytes));
        if (!parsed.IsValid)
        {
            ImportUi.ShowReport(new ImportReportDto { Errors = parsed.Errors, Warnings = parsed.Warnings, QuestionsRead = parsed.Questions.Count }, confirm: false);
            return;
        }
        var preview = new ImportReportDto { QuestionsRead = parsed.Questions.Count, Added = parsed.Questions.Count, Warnings = parsed.Warnings };
        if (!ImportUi.ShowReport(preview, confirm: true)) return;

        await RunAsync(async () =>
        {
            var test = await Backend.SaveTestAsync(new TestDetailDto { Title = Path.GetFileNameWithoutExtension(path), IsPublished = false });
            var report = await Backend.ImportQuestionsAsync(new ImportRequest { TestId = test.Id, Content = bytes, Mode = ImportMode.Replace });
            if (!report.Applied) { ImportUi.ShowReport(report, confirm: false); return; }
            await Shell.ShowAsync(new TestEditorViewModel(test.Id));
        });
    }

    [RelayCommand]
    private void ToggleCategories() => ShowCategories = !ShowCategories;

    [RelayCommand]
    private async Task SaveCategoryAsync()
    {
        if (string.IsNullOrWhiteSpace(CategoryName)) return;
        var dto = new CategoryDto { Id = SelectedCategory?.Id ?? 0, Name = CategoryName.Trim(), Description = SelectedCategory?.Description };
        if (await RunAsync(() => Backend.SaveCategoryAsync(dto)))
        {
            SelectedCategory = null;
            CategoryName = "";
            await LoadAsync();
        }
    }

    [RelayCommand]
    private void NewCategory()
    {
        SelectedCategory = null;
        CategoryName = "";
    }

    [RelayCommand]
    private async Task DeleteCategoryAsync(CategoryDto c)
    {
        if (!Dialogs.Confirm(L.F("Categories.DeleteConfirm", c.Name), null, L.T("Common.Delete"), danger: true)) return;
        if (await RunAsync(() => Backend.DeleteCategoryAsync(c.Id))) await LoadAsync();
    }
}

public sealed partial class OptionEditVm : ObservableObject
{
    [ObservableProperty] private string _text = "";
    [ObservableProperty] private bool _isCorrect;
}

public sealed partial class QuestionEditVm : ObservableObject
{
    [ObservableProperty] private string _externalId = "";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Preview))] private string _text = "";
    [ObservableProperty] private string? _category;
    [ObservableProperty] private string? _explanation;
    [ObservableProperty] private int _number;

    public ObservableCollection<OptionEditVm> Options { get; } = new();
    public string Preview => string.IsNullOrWhiteSpace(Text) ? L.T("Editor.NewQuestion") : Text.ReplaceLineEndings(" ");
    public bool IsMultiple => Options.Count(o => o.IsCorrect) > 1;

    public static QuestionEditVm From(QuestionDto q)
    {
        var vm = new QuestionEditVm { ExternalId = q.ExternalId, Text = q.Text, Category = q.Category, Explanation = q.Explanation };
        foreach (var o in q.Options) vm.Options.Add(new OptionEditVm { Text = o.Text, IsCorrect = o.IsCorrect });
        vm.Hook();
        return vm;
    }

    public QuestionDto ToDto() => new()
    {
        ExternalId = ExternalId,
        Text = Text,
        Category = Category,
        Explanation = Explanation,
        Options = Options.Select(o => new OptionDto { Text = o.Text, IsCorrect = o.IsCorrect }).ToList()
    };

    public void Hook()
    {
        foreach (var o in Options) o.PropertyChanged += (_, _) => OnPropertyChanged(nameof(IsMultiple));
        Options.CollectionChanged += (_, e) =>
        {
            if (e.NewItems is not null)
                foreach (OptionEditVm o in e.NewItems) o.PropertyChanged += (_, _) => OnPropertyChanged(nameof(IsMultiple));
            OnPropertyChanged(nameof(IsMultiple));
        };
    }
}

public sealed record Choice<T>(T Value, string Label);

public sealed partial class TestEditorViewModel : PageViewModel
{
    private int _testId;

    public TestEditorViewModel(int testId) => _testId = testId;

    public override string TitleKey => _testId == 0 ? "Editor.NewTitle" : "Editor.Title";
    public override string? NavKey => "Nav.Tests";

    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string? _description;
    [ObservableProperty] private CategoryDto? _category;
    [ObservableProperty] private string _timeLimit = "20";
    [ObservableProperty] private string _passThreshold = "60";
    [ObservableProperty] private string _maxAttempts = "0";
    [ObservableProperty] private string _questionsPerAttempt = "0";
    [ObservableProperty] private bool _shuffleQuestions = true;
    [ObservableProperty] private bool _shuffleAnswers = true;
    [ObservableProperty] private bool _allowNavigation = true;
    [ObservableProperty] private bool _allowReview = true;
    [ObservableProperty] private bool _isPublished;
    [ObservableProperty] private bool _openToAll = true;
    [ObservableProperty] private bool _isSharedTemplate;
    [ObservableProperty] private DateTime? _availableFromDate;
    [ObservableProperty] private string _availableFromTime = "08:00";
    [ObservableProperty] private DateTime? _availableUntilDate;
    [ObservableProperty] private string _availableUntilTime = "23:59";
    [ObservableProperty] private int _version;
    [ObservableProperty] private QuestionEditVm? _selectedQuestion;
    [ObservableProperty] private int _selectedTab;

    // Access codes
    [ObservableProperty] private Choice<int> _codeValidity = null!;
    [ObservableProperty] private string _codeMaxUses = "0";
    [ObservableProperty] private AccessCodeDto? _currentCode;
    [ObservableProperty] private ImageSource? _qrImage;

    public ObservableCollection<CategoryDto> Categories { get; } = new();
    public ObservableCollection<QuestionEditVm> Questions { get; } = new();
    public ObservableCollection<AccessCodeDto> Codes { get; } = new();
    public ObservableCollection<TestVersionDto> Versions { get; } = new();
    public bool IsSaved => _testId != 0;
    public string QuestionsHeader => L.F("Editor.TabQuestions", Questions.Count);

    public List<Choice<int>> ValidityChoices { get; } = new[] { 15, 30, 45, 60, 90, 120, 240, 1440 }
        .Select(m => new Choice<int>(m, m < 60 ? L.F("Common.Minutes", m) : m == 1440 ? L.T("Common.OneDay") : L.F("Common.Hours", m / 60.0))).ToList();

    private byte[]? _qrPng;

    public override async Task LoadAsync()
    {
        CodeValidity = ValidityChoices[3];
        Questions.CollectionChanged += (_, _) => { Renumber(); OnPropertyChanged(nameof(QuestionsHeader)); };
        await RunAsync(async () =>
        {
            Categories.Clear();
            foreach (var c in await Backend.GetCategoriesAsync()) Categories.Add(c);
            if (_testId != 0) Fill(await Backend.GetTestAsync(_testId));
            await LoadCodesAsync();
        });
    }

    private void Fill(TestDetailDto t)
    {
        Title = t.Title;
        Description = t.Description;
        Category = Categories.FirstOrDefault(c => c.Id == t.CategoryId);
        TimeLimit = t.TimeLimitMinutes.ToString();
        PassThreshold = t.PassThresholdPercent?.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) ?? "";
        MaxAttempts = t.MaxAttempts.ToString();
        QuestionsPerAttempt = t.QuestionsPerAttempt.ToString();
        ShuffleQuestions = t.ShuffleQuestions;
        ShuffleAnswers = t.ShuffleAnswers;
        AllowNavigation = t.AllowNavigation;
        AllowReview = t.AllowReview;
        IsPublished = t.IsPublished;
        OpenToAll = t.OpenToAllStudents;
        IsSharedTemplate = t.IsSharedTemplate;
        AvailableFromDate = t.AvailableFrom?.ToLocalTime().Date;
        AvailableFromTime = t.AvailableFrom?.ToLocalTime().ToString("HH:mm") ?? "08:00";
        AvailableUntilDate = t.AvailableUntil?.ToLocalTime().Date;
        AvailableUntilTime = t.AvailableUntil?.ToLocalTime().ToString("HH:mm") ?? "23:59";
        Version = t.Version;
        Questions.Clear();
        foreach (var q in t.Questions) Questions.Add(QuestionEditVm.From(q));
        SelectedQuestion = Questions.FirstOrDefault();
        OnPropertyChanged(nameof(QuestionsHeader));
        _savedFingerprint = Fingerprint();
    }

    private string? _savedFingerprint = "";

    /// <summary>Everything the user can edit, serialized; null when a field is currently invalid.</summary>
    private string? Fingerprint()
    {
        try { return System.Text.Json.JsonSerializer.Serialize(BuildDto()); }
        catch (FormatException) { return null; }
    }

    public override bool CanLeave()
    {
        var current = Fingerprint();
        var empty = _testId == 0 && string.IsNullOrWhiteSpace(Title) && Questions.Count == 0;
        if (empty || current == _savedFingerprint) return true;
        return Dialogs.Confirm(L.T("Editor.UnsavedText"), L.T("Editor.UnsavedTitle"), L.T("Editor.Discard"), danger: true);
    }

    private void Renumber()
    {
        for (var i = 0; i < Questions.Count; i++) Questions[i].Number = i + 1;
    }

    private static int ParseInt(string s, string field)
    {
        if (string.IsNullOrWhiteSpace(s)) return 0;
        if (int.TryParse(s.Trim(), out var v) && v >= 0) return v;
        throw new FormatException(field);
    }

    private static DateTime? Combine(DateTime? date, string time, string field)
    {
        if (date is null) return null;
        if (!TimeSpan.TryParse(time, System.Globalization.CultureInfo.InvariantCulture, out var ts)) throw new FormatException(field);
        return DateTime.SpecifyKind(date.Value.Date + ts, DateTimeKind.Local).ToUniversalTime();
    }

    private TestDetailDto BuildDto()
    {
        double? threshold = null;
        if (!string.IsNullOrWhiteSpace(PassThreshold))
        {
            if (!double.TryParse(PassThreshold.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var th))
                throw new FormatException(L.T("Editor.PassThreshold"));
            threshold = th;
        }
        return new TestDetailDto
        {
            Id = _testId,
            Title = Title,
            Description = Description,
            CategoryId = Category?.Id,
            TimeLimitMinutes = ParseInt(TimeLimit, L.T("Editor.TimeLimit")),
            PassThresholdPercent = threshold,
            MaxAttempts = ParseInt(MaxAttempts, L.T("Editor.MaxAttempts")),
            QuestionsPerAttempt = ParseInt(QuestionsPerAttempt, L.T("Editor.QuestionsPerAttempt")),
            ShuffleQuestions = ShuffleQuestions,
            ShuffleAnswers = ShuffleAnswers,
            AllowNavigation = AllowNavigation,
            AllowReview = AllowReview,
            IsPublished = IsPublished,
            OpenToAllStudents = OpenToAll,
            IsSharedTemplate = IsSharedTemplate,
            AvailableFrom = Combine(AvailableFromDate, AvailableFromTime, L.T("Editor.AvailableFrom")),
            AvailableUntil = Combine(AvailableUntilDate, AvailableUntilTime, L.T("Editor.AvailableUntil")),
            Questions = Questions.Select(q => q.ToDto()).ToList()
        };
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        TestDetailDto dto;
        try { dto = BuildDto(); }
        catch (FormatException ex) { Dialogs.Error(L.F("Editor.InvalidNumber", ex.Message)); return; }

        var selectedIndex = SelectedQuestion is null ? -1 : Questions.IndexOf(SelectedQuestion);
        await RunAsync(async () =>
        {
            var saved = await Backend.SaveTestAsync(dto);
            var wasNew = _testId == 0;
            _testId = saved.Id;
            Fill(saved);
            if (selectedIndex >= 0 && selectedIndex < Questions.Count) SelectedQuestion = Questions[selectedIndex];
            OnPropertyChanged(nameof(IsSaved));
            OnPropertyChanged(nameof(TitleKey));
            if (wasNew) await LoadCodesAsync();
            await LoadVersionsAsync();
            Dialogs.Success(L.F("Editor.Saved", saved.Version));
        });
    }

    [RelayCommand]
    private Task BackAsync() => ((ShellViewModel)AppServices.Main.Current!).ShowAsync(new TestsViewModel());

    // ---------- questions ----------

    [RelayCommand]
    private void AddQuestion()
    {
        var q = new QuestionEditVm { ExternalId = NextId() };
        q.Options.Add(new OptionEditVm { IsCorrect = true });
        q.Options.Add(new OptionEditVm());
        q.Options.Add(new OptionEditVm());
        q.Options.Add(new OptionEditVm());
        q.Hook();
        Questions.Add(q);
        SelectedQuestion = q;
    }

    private string NextId()
    {
        var n = Questions.Count + 1;
        while (Questions.Any(q => q.ExternalId.Equals($"Q{n:000}", StringComparison.OrdinalIgnoreCase))) n++;
        return $"Q{n:000}";
    }

    [RelayCommand]
    private void DeleteQuestion()
    {
        if (SelectedQuestion is null) return;
        if (!Dialogs.Confirm(L.T("Editor.DeleteQuestionConfirm"), null, L.T("Common.Delete"), danger: true)) return;
        var i = Questions.IndexOf(SelectedQuestion);
        Questions.Remove(SelectedQuestion);
        SelectedQuestion = Questions.Count == 0 ? null : Questions[Math.Min(i, Questions.Count - 1)];
    }

    [RelayCommand]
    private void MoveQuestion(string direction)
    {
        if (SelectedQuestion is null) return;
        var i = Questions.IndexOf(SelectedQuestion);
        var j = direction == "up" ? i - 1 : i + 1;
        if (j < 0 || j >= Questions.Count) return;
        var q = SelectedQuestion;
        Questions.Move(i, j);
        SelectedQuestion = q;
    }

    [RelayCommand]
    private void AddOption()
    {
        if (SelectedQuestion is null || SelectedQuestion.Options.Count >= QuestionExcelImporter.MaxOptions) return;
        SelectedQuestion.Options.Add(new OptionEditVm());
    }

    [RelayCommand]
    private void RemoveOption(OptionEditVm option) => SelectedQuestion?.Options.Remove(option);

    // ---------- Excel ----------

    [RelayCommand]
    private async Task ImportAsync(string mode)
    {
        if (_testId == 0) { Dialogs.Info(L.T("Editor.SaveFirst")); return; }
        if (!Dialogs.Confirm(L.T(mode == "Replace" ? "Import.ReplaceInfo" : "Import.MergeInfo"), L.T("Import.Title"), L.T("Import.ChooseFile"))) return;
        var path = Dialogs.OpenFile(Dialogs.ExcelFilter, L.T("Import.ChooseFile"));
        if (path is null) return;
        var bytes = await File.ReadAllBytesAsync(path);
        var importMode = mode == "Replace" ? ImportMode.Replace : ImportMode.Merge;
        await RunAsync(async () =>
        {
            var dry = await Backend.ImportQuestionsAsync(new ImportRequest { TestId = _testId, Content = bytes, Mode = importMode, DryRun = true });
            if (dry.Errors.Count > 0) { ImportUi.ShowReport(dry, confirm: false); return; }
            if (!ImportUi.ShowReport(dry, confirm: true)) return;
            var report = await Backend.ImportQuestionsAsync(new ImportRequest { TestId = _testId, Content = bytes, Mode = importMode });
            if (!report.Applied) { ImportUi.ShowReport(report, confirm: false); return; }
            Fill(await Backend.GetTestAsync(_testId));
            await LoadVersionsAsync();
            Dialogs.Success(L.F("Import.Done", report.Added, report.Updated, report.Removed));
        });
    }

    [RelayCommand]
    private void ExportQuestions()
    {
        var path = Dialogs.SaveFile(Dialogs.ExcelFilter, $"{Sanitize(Title)}.xlsx");
        if (path is null) return;
        File.WriteAllBytes(path, QuestionTemplateWriter.Create(Questions.Select(q => q.ToDto()).ToList()));
        Dialogs.Success(L.F("Common.SavedTo", path));
    }

    private static string Sanitize(string name) =>
        string.Concat((string.IsNullOrWhiteSpace(name) ? "test" : name).Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

    // ---------- access codes / QR ----------

    private async Task LoadCodesAsync()
    {
        Codes.Clear();
        if (_testId == 0) return;
        foreach (var c in await Backend.GetAccessCodesAsync(_testId)) Codes.Add(c);
        await LoadVersionsAsync();
        if (CurrentCode is null)
            ShowCode(Codes.FirstOrDefault(c => !c.IsRevoked && c.ValidUntil > DateTime.UtcNow));
    }

    private async Task LoadVersionsAsync()
    {
        Versions.Clear();
        if (_testId == 0) return;
        foreach (var v in await Backend.GetTestVersionsAsync(_testId)) Versions.Add(v);
    }

    private void ShowCode(AccessCodeDto? code)
    {
        CurrentCode = code;
        if (code is null) { QrImage = null; _qrPng = null; return; }
        _qrPng = QrCodeService.GeneratePng(code.JoinUri, 12);
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.StreamSource = new MemoryStream(_qrPng);
        bmp.EndInit();
        bmp.Freeze();
        QrImage = bmp;
    }

    [RelayCommand]
    private async Task GenerateCodeAsync()
    {
        if (_testId == 0) { Dialogs.Info(L.T("Editor.SaveFirst")); return; }
        if (!int.TryParse(CodeMaxUses, out var maxUses) || maxUses < 0) { Dialogs.Error(L.F("Editor.InvalidNumber", L.T("Access.MaxUses"))); return; }
        await RunAsync(async () =>
        {
            var code = await Backend.CreateAccessCodeAsync(new AccessCodeRequest { TestId = _testId, ValidMinutes = CodeValidity.Value, MaxUses = maxUses });
            ShowCode(code);
            await LoadCodesAsync();
        });
    }

    [RelayCommand]
    private void SelectCode(AccessCodeDto code) => ShowCode(code);

    [RelayCommand]
    private async Task RevokeCodeAsync(AccessCodeDto code)
    {
        if (!Dialogs.Confirm(L.T("Access.RevokeConfirm"), null, L.T("Access.Revoke"), danger: true)) return;
        await RunAsync(async () =>
        {
            await Backend.RevokeAccessCodeAsync(code.Id);
            if (CurrentCode?.Id == code.Id) ShowCode(null);
            await LoadCodesAsync();
        });
    }

    [RelayCommand]
    private void CopyCode()
    {
        if (CurrentCode is null) return;
        try { Clipboard.SetText(CurrentCode.Code); } catch (Exception ex) { Log.Error("Clipboard", ex); }
    }

    [RelayCommand]
    private void SaveQr()
    {
        if (_qrPng is null || CurrentCode is null) return;
        var path = Dialogs.SaveFile(Dialogs.PngFilter, $"QR-{Sanitize(Title)}-{CurrentCode.Code}.png");
        if (path is null) return;
        File.WriteAllBytes(path, _qrPng);
        Dialogs.Success(L.F("Common.SavedTo", path));
    }
}

/// <summary>Shows the Excel validation report (errors with row numbers) and optionally asks to continue.</summary>
public static class ImportUi
{
    public static bool ShowReport(ImportReportDto report, bool confirm)
    {
        var panel = new StackPanel();
        if (report.Errors.Count > 0)
        {
            panel.Children.Add(Dialogs.Text(L.F("Import.ErrorsFound", report.Errors.Count)));
        }
        else
        {
            panel.Children.Add(Dialogs.Text(L.F("Import.Summary", report.QuestionsRead, report.Added, report.Updated, report.Removed)));
        }

        var issues = report.Errors.Select(e => (e, error: true)).Concat(report.Warnings.Select(w => (e: w, error: false))).ToList();
        if (issues.Count > 0)
        {
            var list = new StackPanel();
            foreach (var (issue, isError) in issues.Take(200))
            {
                var text = (issue.Row > 0 ? L.F("Import.Row", issue.Row) + " · " : "")
                           + (issue.Column is null ? "" : issue.Column + " · ")
                           + L.T(issue.MessageKey) + (issue.Value is null ? "" : $" ({issue.Value})");
                list.Children.Add(new TextBlock
                {
                    Text = (isError ? "✕  " : "!  ") + text,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 2, 0, 2),
                    FontSize = 13,
                    Foreground = (Brush)Application.Current.FindResource(isError ? "Brush.Danger" : "Brush.Warning")
                });
            }
            panel.Children.Add(new Border
            {
                Style = (Style)Application.Current.FindResource("Card.Flat"),
                Margin = new Thickness(0, 8, 0, 0),
                Child = new ScrollViewer { MaxHeight = 300, Content = list }
            });
        }

        var kind = report.Errors.Count > 0 ? DialogKind.Error : report.Warnings.Count > 0 ? DialogKind.Warning : DialogKind.Info;
        return confirm && report.Errors.Count == 0
            ? Dialogs.ShowContent(kind, L.T("Import.Title"), panel, L.T("Import.Apply"), L.T("Common.Cancel"), width: 600)
            : Dialogs.ShowContent(kind, L.T("Import.Title"), panel, L.T("Common.OK"), width: 600) && false;
    }
}
