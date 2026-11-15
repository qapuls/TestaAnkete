using ExamDesk.Core.Contracts;
using ExamDesk.Mobile.Services;
using Microsoft.Maui.Controls.Shapes;

namespace ExamDesk.Mobile.Pages;

/// <summary>Sign-in: brand header, card with fields, demo accounts, language and connection settings.</summary>
public sealed class LoginPage : ContentPage
{
    private readonly string? _initialMessage;
    private Entry _user = null!;
    private Entry _password = null!;
    private Entry _mfa = null!;
    private View _mfaField = null!;
    private Label _error = null!;
    private Label _info = null!;
    private Label _mode = null!;
    private Button _signIn = null!;
    private View _demo = null!;

    public LoginPage(string? message = null)
    {
        _initialMessage = message;
        NavigationPage.SetHasNavigationBar(this, false);
        this.Themed();
        Build();
    }

    private void Build()
    {
        // Brand header
        var header = new Grid
        {
            Padding = new Thickness(22, 44, 22, 70),
            Background = new LinearGradientBrush(new GradientStopCollection
            {
                new GradientStop(Ui.Hero1, 0), new GradientStop(Ui.Hero2, 1)
            }, new Point(0, 0), new Point(1, 1)),
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) }
        };
        var langs = Ui.Segments(Loc.Languages.Select(l => (l.Code, l.Code.ToUpperInvariant())).ToList(), Loc.Code, code =>
        {
            Loc.Set(code);
            Content = null;
            Build();
        });
        if (langs is Border lb) { lb.HorizontalOptions = LayoutOptions.End; lb.WidthRequest = 170; lb.BackgroundColor = Color.FromArgb("#22FFFFFF"); lb.Stroke = Color.FromArgb("#33FFFFFF"); }
        header.Add(langs, 0, 0);
        var brand = new HorizontalStackLayout
        {
            Spacing = 14, Margin = new Thickness(0, 26, 0, 0),
            Children =
            {
                new Image { Source = "logo.png", WidthRequest = 56, HeightRequest = 56 },
                new VerticalStackLayout
                {
                    VerticalOptions = LayoutOptions.Center,
                    Children =
                    {
                        new Label { Text = "ExamDesk", FontSize = 28, FontAttributes = FontAttributes.Bold, TextColor = Colors.White },
                        new Label { Text = Loc.T("Login.Hero"), FontSize = 14, TextColor = Color.FromArgb("#C7D2FE"), LineBreakMode = LineBreakMode.WordWrap }
                    }
                }
            }
        };
        header.Add(brand, 0, 1);

        // Sign-in card
        var (userBox, user) = Ui.Input(Loc.T("Login.UsernameHint"));
        _user = user;
        _user.Text = AppState.LastUsername;
        _user.Keyboard = Keyboard.Create(KeyboardFlags.None);
        _user.ReturnType = ReturnType.Next;
        var (passBox, pass) = Ui.PasswordInput(Loc.T("Login.PasswordHint"));
        _password = pass;
        _password.ReturnType = ReturnType.Go;
        _user.Completed += (_, _) => _password.Focus();
        _password.Completed += async (_, _) => await SignInAsync();
        var (mfaBox, mfa) = Ui.Input("123456", Keyboard.Numeric);
        _mfa = mfa;
        _mfa.MaxLength = 6;
        _mfa.Completed += async (_, _) => await SignInAsync();
        _mfaField = new VerticalStackLayout
        {
            IsVisible = false, Spacing = 6,
            Children = { Ui.Muted(Loc.T("Login.MfaPrompt")), Ui.Field(Loc.T("Login.MfaCode"), mfaBox) }
        };
        _error = Ui.Message(Ui.Bad);
        _info = Ui.Message(Ui.AccentText);
        _signIn = Ui.Primary(Loc.T("Login.SignIn"), SignInAsync);

        _mode = Ui.Muted("", 13);
        var settings = new Button { Text = "⚙  " + Loc.T("Login.Connection"), FontSize = 14, BackgroundColor = Colors.Transparent, Padding = new Thickness(0), HorizontalOptions = LayoutOptions.Start }
            .Tint(Button.TextColorProperty, Ui.AccentText);
        settings.Clicked += async (_, _) => await Navigation.PushModalAsync(App.Nav(new ConnectionPage(() => { Content = null; Build(); })));

        var card = Ui.Card(new VerticalStackLayout
        {
            Spacing = 14,
            Children =
            {
                Ui.H1(Loc.T("Login.Title")),
                Ui.Muted(Loc.T("Login.Subtitle")),
                Ui.Field(Loc.T("Login.Username"), userBox),
                Ui.Field(Loc.T("Login.Password"), passBox),
                _mfaField,
                _error,
                _info,
                _signIn,
                new BoxView { HeightRequest = 1, Margin = new Thickness(0, 4) }.Tint(BoxView.ColorProperty, Ui.Line),
                _mode,
                settings
            }
        }, 22);
        card.Margin = new Thickness(16, -48, 16, 0);
        card.Shadow = new Shadow { Brush = Brush.Black, Opacity = 0.18f, Radius = 24, Offset = new Point(0, 8) };

        _demo = BuildDemoAccounts();

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Children = { header, card, _demo, new Label { Text = "© 2026 ExamDesk", FontSize = 12, HorizontalOptions = LayoutOptions.Center, Margin = new Thickness(0, 22, 0, 26) }.Tint(Label.TextColorProperty, Ui.Dim) }
            }
        };

        UpdateMode();
        AppState.Prewarm(); // the demo database is prepared while the user types
        if (_initialMessage is not null) ShowInfo(_initialMessage);
        if (App.PeekPendingCode() is { } code) ShowPendingCode(code);
    }

    private View BuildDemoAccounts()
    {
        var accounts = new (string User, string Pass, string RoleKey, string Icon)[]
        {
            ("student", "Study#Demo2026", "Enum.UserRole.Student", "🎓"),
            ("teacher", "Teach#Demo2026", "Enum.UserRole.Teacher", "🧑‍🏫"),
            ("testadmin", "Tests#Demo2026", "Enum.UserRole.TestAdministrator", "📝"),
            ("admin", "Admin#Demo2026", "Enum.UserRole.SystemAdministrator", "🛡")
        };
        var grid = new Grid { ColumnSpacing = 10, RowSpacing = 10, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) }, RowDefinitions = { new(GridLength.Auto), new(GridLength.Auto) } };
        for (var i = 0; i < accounts.Length; i++)
        {
            var a = accounts[i];
            var tile = new Border
            {
                Padding = new Thickness(12, 10), StrokeThickness = 1, StrokeShape = new RoundRectangle { CornerRadius = 14 },
                Content = new HorizontalStackLayout
                {
                    Spacing = 10,
                    Children =
                    {
                        new Label { Text = a.Icon, FontSize = 22, VerticalOptions = LayoutOptions.Center },
                        new VerticalStackLayout
                        {
                            Children =
                            {
                                new Label { Text = Loc.T(a.RoleKey), FontSize = 13, FontAttributes = FontAttributes.Bold, LineBreakMode = LineBreakMode.TailTruncation, MaximumWidthRequest = 120 }.Tint(Label.TextColorProperty, Ui.Text),
                                new Label { Text = a.User, FontSize = 12 }.Tint(Label.TextColorProperty, Ui.Dim)
                            }
                        }
                    }
                }
            }.Tint(VisualElement.BackgroundColorProperty, Ui.Surface).Tint(Border.StrokeProperty, Ui.Line);
            var tap = new TapGestureRecognizer();
            tap.Tapped += (_, _) => { _user.Text = a.User; _password.Text = a.Pass; _error.IsVisible = false; };
            tile.GestureRecognizers.Add(tap);
            SemanticProperties.SetDescription(tile, a.User);
            grid.Add(tile, i % 2, i / 2);
        }
        return new VerticalStackLayout
        {
            Margin = new Thickness(16, 22, 16, 0), Spacing = 10,
            Children = { new Label { Text = Loc.T("Mobile.DemoAccounts"), FontSize = 14, FontAttributes = FontAttributes.Bold, HorizontalOptions = LayoutOptions.Center }.Tint(Label.TextColorProperty, Ui.Dim), grid }
        };
    }

    private void UpdateMode()
    {
        var server = AppState.UseServer;
        _mode.Text = (server ? "🌐  " + Loc.T("Login.ConnectedTo") + " " + AppState.ServerUrl : "🟢  " + Loc.T("Login.DemoDatabase"));
        _demo.IsVisible = !server;
    }

    public void ShowPendingCode(string code) => ShowInfo(Loc.F("Login.PendingCode", code));

    private void ShowInfo(string text)
    {
        _info.Text = text;
        _info.IsVisible = true;
    }

    private void ShowError(string text)
    {
        _error.Text = "⚠  " + text;
        _error.IsVisible = true;
    }

    private async Task SignInAsync()
    {
        _error.IsVisible = false;
        var username = _user.Text?.Trim() ?? "";
        var password = _password.Text ?? "";
        if (username.Length == 0 || password.Length == 0) { ShowError(Loc.T("Login.Required")); return; }

        _signIn.Text = Loc.T("Login.Connecting");
        try
        {
            var api = await AppState.ConnectAsync();
            var result = await api.LoginAsync(new LoginRequest
            {
                Username = username,
                Password = password,
                MfaCode = _mfaField.IsVisible ? _mfa.Text?.Trim() : null
            });
            switch (result.Status)
            {
                case LoginStatus.Success:
                    AppState.LastUsername = username;
                    App.ShowHome();
                    if (App.TakePendingCode() is { } code && result.Session?.Role == Core.Domain.UserRole.Student)
                        await Task.Delay(400).ContinueWith(_ => App.HandleJoinLink(code));
                    break;
                case LoginStatus.MfaRequired:
                    _mfaField.IsVisible = true;
                    _mfa.Focus();
                    break;
                case LoginStatus.MfaInvalid:
                    _mfaField.IsVisible = true;
                    ShowError(Loc.T("Login.MfaInvalid"));
                    break;
                case LoginStatus.Locked:
                    ShowError(Loc.F("Login.Locked", result.LockedUntil?.ToLocalTime().ToString("t", Loc.Culture) ?? ""));
                    break;
                case LoginStatus.Inactive:
                    ShowError(Loc.T("Login.Inactive"));
                    break;
                default:
                    ShowError(result.RemainingAttempts > 0 ? Loc.F("Login.InvalidWithRemaining", result.RemainingAttempts) : Loc.T("Login.Invalid"));
                    break;
            }
        }
        catch (Exception ex)
        {
            ShowError(Loc.Error(ex));
        }
        finally
        {
            _signIn.Text = Loc.T("Login.SignIn");
        }
    }
}
