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

    public void ShowLogin(string? message = null)
    {
        Current = new LoginViewModel(message);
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
        ShowLogin(L.T("Login.SessionExpired"));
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
    [ObservableProperty] private string _serverUrl = AppServices.Settings.ServerUrl;
    [ObservableProperty] private string _certificatePin = AppServices.Settings.ServerCertificatePin is { Length: 64 } p ? RemoteBackend.FormatPin(p) : "";
    [ObservableProperty] private string? _connectionStatus;

    public LoginViewModel(string? message = null)
    {
        InfoMessage = message;
        PendingCode = AppServices.Main.PendingAccessCode;
        if (Edition.IsFull && !AppServices.ServerConfigured)
        {
            // First start of the full version: nothing works until the school server is set.
            ShowConnection = true;
            InfoMessage ??= L.T("Login.SetupServer");
        }
        Localizer.Instance.LanguageChanged += (_, _) => OnPropertyChanged(nameof(Endpoint));
    }

    public bool IsDemo => Backend.IsDemo;
    /// <summary>Server settings exist only in the full edition; the demo edition always uses its own database.</summary>
    public bool CanChangeConnection => Edition.IsFull;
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
        ErrorMessage = null;
        if (Edition.IsFull && !AppServices.ServerConfigured)
        {
            ErrorMessage = L.T("Login.ServerNotSet");
            ShowConnection = true;
            return;
        }
        if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrEmpty(Password))
        {
            ErrorMessage = L.T("Login.Required");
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
                ErrorMessage = ErrorText.For(ex);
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
                    InfoMessage = L.T("Login.MfaPrompt");
                    break;
                case LoginStatus.MfaInvalid:
                    ErrorMessage = L.T("Login.MfaInvalid");
                    MfaCode = "";
                    break;
                case LoginStatus.Locked:
                    ErrorMessage = L.F("Login.Locked", result.LockedUntil?.ToLocalTime().ToString("t", Localizer.Instance.Culture));
                    break;
                case LoginStatus.Inactive:
                    ErrorMessage = L.T("Login.Inactive");
                    break;
                default:
                    ErrorMessage = result.RemainingAttempts is > 0 and < 5
                        ? L.F("Login.InvalidWithRemaining", result.RemainingAttempts)
                        : L.T("Login.Invalid");
                    break;
            }
        });
    }

    [RelayCommand]
    private void ToggleConnection() => ShowConnection = Edition.IsFull && !ShowConnection;

    [RelayCommand]
    private async Task TestConnectionAsync()
    {
        ConnectionStatus = L.T("Login.Connecting");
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
                    ConnectionStatus = L.F("Login.CertMismatch", RemoteBackend.FormatPin(cert.Fingerprint));
                    return;
                }
                if (pin is null && !cert.IsTrusted)
                {
                    if (!Dialogs.Confirm(L.F("Login.TrustCertText", cert.Subject, RemoteBackend.FormatPin(cert.Fingerprint)),
                            L.T("Login.TrustCertTitle"), L.T("Login.TrustCert")))
                    {
                        ConnectionStatus = L.T("Login.CertNotTrusted");
                        return;
                    }
                    pin = cert.Fingerprint;
                    CertificatePin = RemoteBackend.FormatPin(pin);
                }
            }
            using var probe = new RemoteBackend(url, null, pin);
            var info = await probe.PingAsync();
            ConnectionStatus = L.F("Login.ServerOk", info.Version);
        }
        catch (ApiException ex) { ConnectionStatus = ErrorText.For(ex); }
        catch (Exception ex) { ConnectionStatus = ex.Message; }
    }

    [RelayCommand]
    private async Task ApplyConnectionAsync()
    {
        await RunAsync(async () =>
        {
            if (!Edition.IsFull) return;
            if (!Uri.TryCreate(ServerUrl.Trim(), UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps || url.Host.Length == 0)
            {
                ConnectionStatus = L.T("Login.ServerUrlInvalid");
                return;
            }
            AppServices.Settings.Mode = Edition.Mode;
            AppServices.Settings.ServerUrl = ServerUrl.Trim();
            AppServices.Settings.ServerCertificatePin = Mode == ConnectionMode.Server ? RemoteBackend.NormalizePin(CertificatePin) : null;
            var backend = await AppServices.CreateBackendAsync();
            (AppServices.Backend as IDisposable)?.Dispose();
            AppServices.Backend = backend;
            AppServices.Settings.Save();
            ShowConnection = false;
            OnPropertyChanged(nameof(IsDemo));
            if (InfoMessage == L.T("Login.SetupServer")) InfoMessage = null;
            ErrorMessage = null;
            OnPropertyChanged(nameof(IsConnectionReady));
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

    public ChangePasswordViewModel(bool forced) => _forced = forced;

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
        ErrorMessage = null;
        if (NewPassword != ConfirmPassword) { ErrorMessage = L.T("Password.Mismatch"); return; }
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
