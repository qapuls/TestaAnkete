using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ExamDesk.Client;
using ExamDesk.Core.Contracts;
using ExamDesk.Core.Domain;
using ExamDesk.Core.Qr;
using ExamDesk.Desktop.Services;

namespace ExamDesk.Desktop.ViewModels;

public abstract partial class ViewModelBase : ObservableObject
{
    [ObservableProperty] private bool _isBusy;

    protected static IExamBackend Backend => AppServices.Backend;

    /// <summary>Runs an operation with a busy indicator and user-friendly, localized error handling.</summary>
    protected async Task<bool> RunAsync(Func<Task> action, bool showBusy = true)
    {
        if (showBusy) IsBusy = true;
        try
        {
            await action();
            return true;
        }
        catch (ApiException ex) when (ex.Code is ApiErrorCode.SessionExpired or ApiErrorCode.Unauthorized)
        {
            AppServices.Main.OnSessionExpired();
        }
        catch (ApiException ex)
        {
            Dialogs.Error(ErrorText.For(ex));
        }
        catch (Exception ex)
        {
            Log.Error("Unexpected error", ex);
            Dialogs.Error(ErrorText.For(ex));
        }
        finally
        {
            if (showBusy) IsBusy = false;
        }
        return false;
    }

    /// <summary>Called when the page becomes visible.</summary>
    public virtual Task LoadAsync() => Task.CompletedTask;
}

/// <summary>Top level: login screen, forced password change, or the main shell.</summary>
public sealed partial class MainViewModel : ViewModelBase
{
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsDarkChrome))] private object? _current;
    [ObservableProperty] private string? _pendingAccessCode;

    /// <summary>True when the screen under the window buttons is dark (loading, login, exam header): buttons are drawn light.</summary>
    public bool IsDarkChrome => Current is null or LoginViewModel || Current is ShellViewModel { IsExamMode: true };

    partial void OnCurrentChanged(object? oldValue, object? newValue)
    {
        if (oldValue is ShellViewModel oldShell) oldShell.PropertyChanged -= OnShellChanged;
        if (newValue is ShellViewModel shell) shell.PropertyChanged += OnShellChanged;
    }

    private void OnShellChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ShellViewModel.IsExamMode) or nameof(ShellViewModel.Page)) OnPropertyChanged(nameof(IsDarkChrome));
    }
    [ObservableProperty] private string? _toast;

    private System.Windows.Threading.DispatcherTimer? _toastTimer;

    /// <summary>Short, non-blocking confirmation at the bottom of the window (replaces "Done" dialogs).</summary>
    public void ShowToast(string message)
    {
        Toast = message;
        _toastTimer ??= new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _toastTimer.Stop();
        _toastTimer.Tick -= HideToast;
        _toastTimer.Tick += HideToast;
        _toastTimer.Start();
    }

    private void HideToast(object? sender, EventArgs e)
    {
        _toastTimer?.Stop();
        Toast = null;
    }

    public MainViewModel()
    {
        AppServices.Main = this;
    }

    public void ShowLogin(string? messageKey = null)
    {
        Current = new LoginViewModel(messageKey);
    }

    public async Task OnLoggedInAsync()
    {
        var session = Backend.Session!;
        AppServices.Settings.LastUsername = session.Username;
        AppServices.Settings.Save();
        if (session.MustChangePassword)
        {
            Current = new ChangePasswordViewModel(forced: true);
            return;
        }
        var shell = new ShellViewModel(session);
        Current = shell;
        await shell.StartAsync();
        if (PendingAccessCode is { } code)
        {
            PendingAccessCode = null;
            await shell.OpenAccessCodeAsync(code);
        }
    }

    public async Task LogoutAsync()
    {
        try { await Backend.LogoutAsync(); } catch (Exception ex) { Log.Error("Logout failed", ex); }
        ShowLogin();
    }

    public void OnSessionExpired()
    {
        if (Current is LoginViewModel) return;
        ShowLogin("Login.SessionExpired");
    }

    /// <summary>examdesk://join/CODE opened from a QR code or link (also forwarded from a second app instance).</summary>
    public async Task HandleJoinUriAsync(string uriOrCode)
    {
        var code = QrCodeService.ExtractCode(uriOrCode);
        if (string.IsNullOrWhiteSpace(code)) return;
        if (Current is ShellViewModel shell && Backend.Session?.Role == UserRole.Student)
            await shell.OpenAccessCodeAsync(code);
        else
        {
            PendingAccessCode = code;
            if (Current is LoginViewModel login) login.PendingCode = code;
        }
    }

    /// <summary>Asked when the window is closing. Returns false to cancel.</summary>
    public bool ConfirmClose()
    {
        if (Current is ShellViewModel { Page: TakeTestViewModel test } && !test.IsFinished)
            return Dialogs.Confirm(L.T("Exam.CloseWarning"), L.T("Exam.CloseTitle"), L.T("Exam.CloseAnyway"), danger: true);
        if (Current is ShellViewModel { Page: { } page }) return page.CanLeave();
        return true;
    }
}

public sealed partial class LoginViewModel : ViewModelBase
{
    [ObservableProperty] private string _username = AppServices.Settings.LastUsername ?? "";
    [ObservableProperty] private string _password = "";
    [ObservableProperty] private string _mfaCode = "";
    [ObservableProperty] private bool _mfaRequired;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private string? _infoMessage;
    [ObservableProperty] private string? _pendingCode;
    [ObservableProperty] private bool _showConnection;
    [ObservableProperty] private ConnectionMode _mode = Edition.Mode;
    [ObservableProperty] private string _serverUrl = AppServices.ServerConfigured ? AppServices.Settings.ServerUrl : "";
    [ObservableProperty] private string _certificatePin = AppServices.Settings.ServerCertificatePin is { Length: 64 } p ? RemoteBackend.FormatPin(p) : "";
    [ObservableProperty] private string? _connectionStatus;

    // Messages are kept as "how to build the text", so they are translated again when the language changes.
    private Func<string>? _error, _info, _status;
    private bool _setupHint;

    private void ShowError(Func<string>? text) { _error = text; ErrorMessage = text?.Invoke(); }
    private void ShowInfo(Func<string>? text) { _info = text; _setupHint = false; InfoMessage = text?.Invoke(); }
    private void ShowStatus(Func<string>? text) { _status = text; ConnectionStatus = text?.Invoke(); }

    /// <param name="messageKey">Language key of a notice to show above the form (e.g. Login.SessionExpired).</param>
    public LoginViewModel(string? messageKey = null)
    {
        if (messageKey is not null) ShowInfo(() => L.T(messageKey));
        PendingCode = AppServices.Main.PendingAccessCode;
        if (Edition.IsFull && !AppServices.ServerConfigured)
        {
            // First start of the full version: the screen shows only the server address until it works.
            if (_info is null) { ShowInfo(() => L.T("Login.SetupServer")); _setupHint = true; }
        }
        Localizer.Instance.LanguageChanged += (_, _) =>
        {
            ErrorMessage = _error?.Invoke();
            InfoMessage = _info?.Invoke();
            ConnectionStatus = _status?.Invoke();
            OnPropertyChanged(nameof(Endpoint));
        };
    }

    public bool IsDemo => Backend.IsDemo;
    /// <summary>Server settings exist only in the full edition; the demo edition always uses its own database.</summary>
    public bool CanChangeConnection => Edition.IsFull && !AppServices.ServerManaged;
    /// <summary>Full version without a working server address: only "address + Connect" is shown.</summary>
    public bool NeedsServer => Edition.IsFull && !AppServices.ServerConfigured;
    public bool HasServer => !NeedsServer;
    public bool IsConnectionReady => !Edition.IsFull || AppServices.ServerConfigured;
    public string Endpoint => Backend.IsDemo ? L.T("Login.DemoDatabase")
        : AppServices.ServerConfigured ? Backend.Endpoint : L.T("Login.ServerNotSet");
    public IReadOnlyList<Data.DemoSeeder.DemoAccount> DemoAccounts => Data.DemoSeeder.Accounts;
    public List<LanguageChoice> LanguageChoices { get; } = LanguageChoice.Build();

    [RelayCommand]
    private void SetLanguage(string code)
    {
        LanguageChoice.Apply(LanguageChoices, code);
        OnPropertyChanged(nameof(Endpoint));
    }

    [RelayCommand]
    private void UseDemoAccount(Data.DemoSeeder.DemoAccount account)
    {
        Username = account.Username;
        Password = account.Password;
        MfaRequired = false;
        MfaCode = "";
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        ShowError(null);
        if (Edition.IsFull && !AppServices.ServerConfigured)
        {
            ShowError(() => L.T("Login.ServerNotSet"));
            ShowConnection = true;
            return;
        }
        if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrEmpty(Password))
        {
            ShowError(() => L.T("Login.Required"));
            return;
        }
        await RunAsync(async () =>
        {
            LoginResult result;
            try
            {
                result = await Backend.LoginAsync(new LoginRequest { Username = Username, Password = Password, MfaCode = MfaRequired ? MfaCode : null });
            }
            catch (ApiException ex) when (ex.Code is ApiErrorCode.ServerUnavailable or ApiErrorCode.TooManyRequests)
            {
                ShowError(() => ErrorText.For(ex));
                return;
            }
            switch (result.Status)
            {
                case LoginStatus.Success:
                    Password = "";
                    await AppServices.Main.OnLoggedInAsync();
                    break;
                case LoginStatus.MfaRequired:
                    MfaRequired = true;
                    ShowInfo(() => L.T("Login.MfaPrompt"));
                    break;
                case LoginStatus.MfaInvalid:
                    ShowError(() => L.T("Login.MfaInvalid"));
                    MfaCode = "";
                    break;
                case LoginStatus.Locked:
                    ShowError(() => L.F("Login.Locked", result.LockedUntil?.ToLocalTime().ToString("t", Localizer.Instance.Culture)));
                    break;
                case LoginStatus.Inactive:
                    ShowError(() => L.T("Login.Inactive"));
                    break;
                default:
                    ShowError(() => result.RemainingAttempts is > 0 and < 5
                        ? L.F("Login.InvalidWithRemaining", result.RemainingAttempts)
                        : L.T("Login.Invalid"));
                    break;
            }
        });
    }

    [RelayCommand]
    private void ToggleConnection() => ShowConnection = Edition.IsFull && !ShowConnection;

    /// <summary>Accepts what people actually type: "10.147.17.5", "exam.school.lv", "https://..." → https URL, or null.</summary>
    internal static string? NormalizeServerUrl(string? input)
    {
        var s = (input ?? "").Trim().TrimEnd('/');
        if (s.Length == 0 || s.Equals("https:", StringComparison.OrdinalIgnoreCase) || s.Equals("https://", StringComparison.OrdinalIgnoreCase)) return null;
        if (!s.Contains("://")) s = "https://" + s;
        return Uri.TryCreate(s, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps && u.Host.Length > 0 && !s.Contains(' ')
            ? u.GetLeftPart(UriPartial.Authority) : null;
    }

    /// <summary>One button for people: check the address, confirm the school certificate once, save, done.</summary>
    [RelayCommand]
    private async Task ConnectAsync()
    {
        if (!Edition.IsFull) return;
        var url = NormalizeServerUrl(ServerUrl);
        if (url is null) { ShowStatus(() => L.T("Login.ServerUrlInvalid")); return; }
        ServerUrl = url;
        // A certificate remembered for another address must not block a new one.
        if (!string.Equals(url, NormalizeServerUrl(AppServices.Settings.ServerUrl), StringComparison.OrdinalIgnoreCase)) CertificatePin = "";
        if (await TestConnectionAsync()) await ApplyConnectionAsync();
    }

    private async Task<bool> TestConnectionAsync()
    {
        ShowStatus(() => L.T("Login.Connecting"));
        IsBusy = true;
        try
        {
            var url = ServerUrl.Trim();
            var pin = RemoteBackend.NormalizePin(CertificatePin);
            if (new Uri(url).Scheme == Uri.UriSchemeHttps)
            {
                // Look at the certificate first: an own (self-signed) school certificate must be confirmed once.
                var cert = await RemoteBackend.InspectCertificateAsync(url);
                if (pin is not null && !string.Equals(pin, cert.Fingerprint, StringComparison.OrdinalIgnoreCase))
                {
                    ShowStatus(() => L.T("Login.CertMismatch"));
                    return false;
                }
                if (pin is null && !cert.IsTrusted)
                {
                    if (!Dialogs.Confirm(L.F("Login.TrustCertText", url, RemoteBackend.FormatPin(cert.Fingerprint)),
                            L.T("Login.TrustCertTitle"), L.T("Login.TrustCert")))
                    {
                        ShowStatus(() => L.T("Login.CertNotTrusted"));
                        return false;
                    }
                    pin = cert.Fingerprint;
                    CertificatePin = RemoteBackend.FormatPin(pin);
                }
            }
            using var probe = new RemoteBackend(url, null, pin);
            await probe.PingAsync();
            ShowStatus(null);
            return true;
        }
        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or TaskCanceledException or System.Net.Sockets.SocketException or System.IO.IOException
                                   || ex is ApiException { Code: ApiErrorCode.ServerUnavailable })
        {
            ShowStatus(() => L.T("Login.ServerNotFound"));
            return false;
        }
        catch (ApiException ex) { ShowStatus(() => ErrorText.For(ex)); return false; }
        catch (Exception ex)
        {
            Log.Error("Server check failed", ex);
            ShowStatus(() => L.T("Login.ServerNotFound"));
            return false;
        }
        finally { IsBusy = false; }
    }

    private async Task ApplyConnectionAsync()
    {
        await RunAsync(async () =>
        {
            if (!Edition.IsFull) return;
            AppServices.Settings.Mode = Edition.Mode;
            AppServices.Settings.ServerUrl = ServerUrl.Trim();
            AppServices.Settings.ServerCertificatePin = Mode == ConnectionMode.Server ? RemoteBackend.NormalizePin(CertificatePin) : null;
            var backend = await AppServices.CreateBackendAsync();
            (AppServices.Backend as IDisposable)?.Dispose();
            AppServices.Backend = backend;
            AppServices.Settings.Save();
            ShowConnection = false;
            OnPropertyChanged(nameof(IsDemo));
            if (_setupHint) ShowInfo(null);
            ShowError(null);
            OnPropertyChanged(nameof(IsConnectionReady));
            OnPropertyChanged(nameof(NeedsServer));
            OnPropertyChanged(nameof(HasServer));
            OnPropertyChanged(nameof(Endpoint));
        });
    }
}

public sealed partial class ChangePasswordViewModel : ViewModelBase
{
    private readonly bool _forced;

    [ObservableProperty] private string _currentPassword = "";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Rules))] private string _newPassword = "";
    [ObservableProperty] private string _confirmPassword = "";
    [ObservableProperty] private string? _errorMessage;

    private Func<string>? _error;
    private void ShowError(Func<string>? text) { _error = text; ErrorMessage = text?.Invoke(); }

    public ChangePasswordViewModel(bool forced)
    {
        _forced = forced;
        Localizer.Instance.LanguageChanged += (_, _) => { ErrorMessage = _error?.Invoke(); OnPropertyChanged(nameof(Rules)); };
    }

    public bool IsForced => _forced;

    public IEnumerable<RuleState> Rules
    {
        get
        {
            var failing = ExamDesk.Core.Security.PasswordPolicy.Validate(NewPassword);
            return new[] { "Password.Rule.Length", "Password.Rule.Upper", "Password.Rule.Lower", "Password.Rule.Digit", "Password.Rule.Special" }
                .Select(k => new RuleState(L.T(k), !failing.Contains(k)));
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        ShowError(null);
        if (NewPassword != ConfirmPassword) { ShowError(() => L.T("Password.Mismatch")); return; }
        var ok = await RunAsync(() => Backend.ChangePasswordAsync(new ChangePasswordRequest { CurrentPassword = CurrentPassword, NewPassword = NewPassword }));
        if (!ok) return;
        CurrentPassword = NewPassword = ConfirmPassword = "";
        Dialogs.Success(L.T("Password.Changed"));
        if (_forced) await AppServices.Main.OnLoggedInAsync();
    }

    [RelayCommand]
    private Task CancelAsync() => AppServices.Main.LogoutAsync();
}

public sealed record RuleState(string Text, bool Ok);

public sealed partial class LanguageChoice : ObservableObject
{
    public LanguageChoice(LanguageInfo info)
    {
        Code = info.Code;
        Name = info.Name;
        _isSelected = info.Code == Localizer.Instance.CurrentCode;
    }

    public string Code { get; }
    public string Name { get; }
    [ObservableProperty] private bool _isSelected;

    // Selecting by mouse, keyboard or accessibility tools all switch the language.
    partial void OnIsSelectedChanged(bool value)
    {
        if (value && Code != Localizer.Instance.CurrentCode) App.ApplyLanguage(Code);
    }

    public static List<LanguageChoice> Build() => Localizer.Instance.Available.Select(l => new LanguageChoice(l)).ToList();

    public static void Apply(IEnumerable<LanguageChoice> choices, string code)
    {
        if (code != Localizer.Instance.CurrentCode) App.ApplyLanguage(code);
        foreach (var c in choices) c.IsSelected = c.Code == code;
    }
}
