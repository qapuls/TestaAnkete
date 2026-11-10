using ExamDesk.Core.Domain;
using ExamDesk.Core.Qr;
using ExamDesk.Mobile.Pages;
using ExamDesk.Mobile.Services;

namespace ExamDesk.Mobile;

public class App : Application
{
    private static string? _pendingCode;

    public App()
    {
        Loc.Init();
        AppState.ApplyTheme();
    }

    protected override Window CreateWindow(IActivationState? activationState) => new(new LoginPage());

    public static NavigationPage Nav(Page root)
    {
        var nav = new NavigationPage(root) { BarBackgroundColor = Ui.Hero1, BarTextColor = Colors.White };
        return nav;
    }

    public static void SetRoot(Page page) => MainThread.BeginInvokeOnMainThread(() =>
    {
        if (Current?.Windows.FirstOrDefault() is { } window) window.Page = page;
    });

    public static void ShowLogin(string? message = null) => SetRoot(new LoginPage(message));

    /// <summary>Opens the right home screen for the signed-in role.</summary>
    public static void ShowHome()
    {
        var session = AppState.Api.Session;
        if (session is null) { ShowLogin(); return; }
        if (session.MustChangePassword) { SetRoot(Nav(new ChangePasswordPage(forced: true))); return; }
        if (session.Role == UserRole.Student) SetRoot(Nav(new StudentHomePage()));
        else SetRoot(new StaffTabsPage());
    }

    /// <summary>examdesk://join/CODE from a scanned QR code or a link.</summary>
    public static void HandleJoinLink(string link)
    {
        var code = QrCodeService.ExtractCode(link);
        if (string.IsNullOrWhiteSpace(code)) return;
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            var root = Current?.Windows.FirstOrDefault()?.Page;
            if (AppState.Backend?.Session?.Role == UserRole.Student && root is NavigationPage nav)
            {
                if (nav.CurrentPage is ExamPage) return; // never interrupt a running test
                await StudentHomePage.OpenCodeAsync(nav.CurrentPage, code);
            }
            else
            {
                _pendingCode = code;
                if (root is LoginPage login) login.ShowPendingCode(code);
            }
        });
    }

    public static string? TakePendingCode()
    {
        var c = _pendingCode;
        _pendingCode = null;
        return c;
    }

    public static string? PeekPendingCode() => _pendingCode;
}
