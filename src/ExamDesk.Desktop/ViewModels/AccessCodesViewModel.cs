using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ExamDesk.Core.Contracts;
using ExamDesk.Core.Qr;
using ExamDesk.Desktop.Services;

namespace ExamDesk.Desktop.ViewModels;

/// <summary>
/// Access codes / QR for one published test, opened from the tests list. Used by teachers supervising a class
/// for tests they did not write (they see and manage only the codes they handed out themselves).
/// </summary>
public sealed partial class AccessCodesViewModel : PageViewModel
{
    private readonly TestSummaryDto _test;
    private byte[]? _qrPng;

    public AccessCodesViewModel(TestSummaryDto test) => _test = test;

    private static ShellViewModel Shell => (ShellViewModel)AppServices.Main.Current!;

    public override string TitleKey => "Access.Title";
    public override string? NavKey => "Nav.Tests";

    public string TestTitle => _test.Title;
    public string? TestInfo => _test.CategoryName;

    [ObservableProperty] private Choice<int> _codeValidity = null!;
    [ObservableProperty] private string _codeMaxUses = "0";
    [ObservableProperty] private AccessCodeDto? _currentCode;
    [ObservableProperty] private ImageSource? _qrImage;

    public ObservableCollection<AccessCodeDto> Codes { get; } = new();

    public List<Choice<int>> ValidityChoices { get; } = new[] { 15, 30, 45, 60, 90, 120, 240, 1440 }
        .Select(m => new Choice<int>(m, m < 60 ? L.F("Common.Minutes", m) : m == 1440 ? L.T("Common.OneDay") : L.F("Common.Hours", m / 60.0))).ToList();

    public override async Task LoadAsync()
    {
        CodeValidity = ValidityChoices[3];
        await RunAsync(LoadCodesAsync);
    }

    private async Task LoadCodesAsync()
    {
        Codes.Clear();
        foreach (var c in await Backend.GetAccessCodesAsync(_test.Id)) Codes.Add(c);
        if (CurrentCode is null) ShowCode(Codes.FirstOrDefault(c => !c.IsRevoked && c.ValidUntil > DateTime.UtcNow));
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
    private Task BackAsync() => Shell.ShowAsync(new TestsViewModel());

    [RelayCommand]
    private async Task GenerateCodeAsync()
    {
        if (!int.TryParse(CodeMaxUses, out var maxUses) || maxUses < 0) { Dialogs.Error(L.F("Editor.InvalidNumber", L.T("Access.MaxUses"))); return; }
        await RunAsync(async () =>
        {
            var code = await Backend.CreateAccessCodeAsync(new AccessCodeRequest { TestId = _test.Id, ValidMinutes = CodeValidity.Value, MaxUses = maxUses });
            ShowCode(code);
            await LoadCodesAsync();
        });
    }

    [RelayCommand]
    private void SelectCode(AccessCodeDto? code) => ShowCode(code);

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
        try
        {
            Clipboard.SetText(CurrentCode.Code);
            AppServices.Main.ShowToast(L.T("Access.Copied"));
        }
        catch (Exception ex) { Log.Error("Clipboard", ex); }
    }

    [RelayCommand]
    private void SaveQr()
    {
        if (_qrPng is null || CurrentCode is null) return;
        var name = string.Concat(_test.Title.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        var path = Dialogs.SaveFile(Dialogs.PngFilter, $"QR-{name}-{CurrentCode.Code}.png");
        if (path is null) return;
        File.WriteAllBytes(path, _qrPng);
        Dialogs.Success(L.F("Common.SavedTo", path));
    }
}
