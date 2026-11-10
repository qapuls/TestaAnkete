using ExamDesk.Core.Contracts;
using ExamDesk.Core.Security;
using ExamDesk.Mobile.Services;

namespace ExamDesk.Mobile.Pages;

/// <summary>Language, theme, password, connection info and sign-out.</summary>
public sealed class SettingsPage : ContentPage
{
    public SettingsPage()
    {
        Title = Loc.T("Settings.Title");
        this.Themed();
        Build();
    }

    private void Build()
    {
        var session = AppState.Api.Session!;
        var account = Ui.Card(new HorizontalStackLayout
        {
            Spacing = 14,
            Children =
            {
                new Border
                {
                    WidthRequest = 52, HeightRequest = 52, StrokeThickness = 0, StrokeShape = new Microsoft.Maui.Controls.Shapes.Ellipse(),
                    Content = new Label { Text = Initials(session.FullName), TextColor = Colors.White, FontSize = 18, FontAttributes = FontAttributes.Bold, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center }
                }.Tint(VisualElement.BackgroundColorProperty, Ui.Accent),
                new VerticalStackLayout
                {
                    VerticalOptions = LayoutOptions.Center,
                    Children = { Ui.H2(session.FullName), Ui.Muted(Loc.Enum(session.Role) + "  ·  " + session.Username, 13) }
                }
            }
        });

        var language = Ui.Segments(Loc.Languages.Select(l => (l.Code, l.Name)).ToList(), Loc.Code, code =>
        {
            Loc.Set(code);
            App.ShowHome(); // rebuild all screens in the new language
        });
        var theme = Ui.Segments(new[] { ("system", Loc.T("Mobile.ThemeSystem")), ("light", Loc.T("Settings.ThemeLight")), ("dark", Loc.T("Settings.ThemeDark")) },
            AppState.Theme, key => AppState.Theme = key);

        var connection = AppState.Api.IsDemo ? Loc.T("Settings.DemoConnection") : Loc.T("Login.ConnectedTo") + " " + AppState.Api.Endpoint;

        Content = Ui.Scroll(Ui.Stack(16,
            account,
            Ui.Card(new VerticalStackLayout { Spacing = 10, Children = { Ui.H2(Loc.T("Settings.Language")), language } }),
            Ui.Card(new VerticalStackLayout { Spacing = 10, Children = { Ui.H2(Loc.T("Settings.Theme")), theme } }),
            Ui.Card(new VerticalStackLayout
            {
                Spacing = 10,
                Children =
                {
                    Ui.H2(Loc.T("Settings.Password")),
                    Ui.Muted(Loc.T("Mobile.PasswordText")),
                    Ui.Secondary(Loc.T("Password.Save"), async () => await Navigation.PushAsync(new ChangePasswordPage(forced: false)))
                }
            }),
            Ui.Card(new VerticalStackLayout { Spacing = 6, Children = { Ui.H2(Loc.T("Settings.Connection")), Ui.Muted(connection) } }),
            Ui.Danger(Loc.T("Shell.Logout"), LogoutAsync),
            new Label { Text = "ExamDesk 1.0.0 · Android", FontSize = 12, HorizontalOptions = LayoutOptions.Center }.Tint(Label.TextColorProperty, Ui.Dim)));
    }

    private static string Initials(string name) =>
        string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpperInvariant(p[0])));

    private async Task LogoutAsync()
    {
        if (!await DisplayAlertAsync(Loc.T("Shell.Logout"), Loc.T("Mobile.LogoutConfirm"), Loc.T("Shell.Logout"), Loc.T("Common.Cancel"))) return;
        try { await AppState.Api.LogoutAsync(); } catch { /* the session is dropped locally anyway */ }
        App.ShowLogin();
    }
}

/// <summary>Change the password; "forced" when the administrator requires a new password before using the app.</summary>
public sealed class ChangePasswordPage : ContentPage
{
    public ChangePasswordPage(bool forced)
    {
        Title = Loc.T(forced ? "Password.ForcedTitle" : "Password.Save");
        this.Themed();
        var (curBox, current) = Ui.PasswordInput("");
        var (newBox, newPass) = Ui.PasswordInput("");
        var (confBox, confirm) = Ui.PasswordInput("");
        var rules = new VerticalStackLayout { Spacing = 4 };
        var error = Ui.Message(Ui.Bad);

        void UpdateRules()
        {
            rules.Clear();
            var problems = PasswordPolicy.Validate(newPass.Text);
            foreach (var key in new[] { "Password.Rule.Length", "Password.Rule.Upper", "Password.Rule.Lower", "Password.Rule.Digit", "Password.Rule.Special" })
            {
                var ok = !problems.Contains(key) && !string.IsNullOrEmpty(newPass.Text);
                rules.Add(new Label { Text = (ok ? "✓  " : "○  ") + Loc.T(key), FontSize = 13 }.Tint(Label.TextColorProperty, ok ? Ui.Success : Ui.Dim));
            }
        }
        newPass.TextChanged += (_, _) => UpdateRules();
        UpdateRules();

        async Task SaveAsync()
        {
            error.IsVisible = false;
            if (newPass.Text != confirm.Text) { error.Text = Loc.T("Password.Mismatch"); error.IsVisible = true; return; }
            try
            {
                await AppState.Api.ChangePasswordAsync(new ChangePasswordRequest { CurrentPassword = current.Text ?? "", NewPassword = newPass.Text ?? "" });
                await DisplayAlertAsync(Title, Loc.T("Password.Changed"), Loc.T("Common.OK"));
                if (forced) App.ShowHome(); else await Navigation.PopAsync();
            }
            catch (ApiException ex) when (ex.Code is ApiErrorCode.SessionExpired or ApiErrorCode.Unauthorized)
            {
                App.ShowLogin(Loc.T("Login.SessionExpired"));
            }
            catch (Exception ex)
            {
                error.Text = Loc.Error(ex);
                error.IsVisible = true;
            }
        }

        var stack = Ui.Stack(14);
        if (forced) stack.Add(Ui.Muted(Loc.T("Password.ForcedText")));
        stack.Add(Ui.Card(new VerticalStackLayout
        {
            Spacing = 14,
            Children =
            {
                Ui.Field(Loc.T("Password.Current"), curBox),
                Ui.Field(Loc.T("Password.New"), newBox),
                rules,
                Ui.Field(Loc.T("Password.Confirm"), confBox),
                error,
                Ui.Primary(Loc.T("Password.Save"), SaveAsync)
            }
        }));
        if (forced) stack.Add(Ui.Secondary(Loc.T("Shell.Logout"), async () => { try { await AppState.Api.LogoutAsync(); } catch { } App.ShowLogin(); }));
        Content = Ui.Scroll(stack);
    }
}
