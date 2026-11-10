using ExamDesk.Client;
using ExamDesk.Mobile.Services;

namespace ExamDesk.Mobile.Pages;

/// <summary>Demo mode (database on the phone) or the central ExamDesk server.</summary>
public sealed class ConnectionPage : ContentPage
{
    public ConnectionPage(Action onSaved)
    {
        Title = Loc.T("Login.Connection");
        this.Themed();
        var useServer = AppState.UseServer;
        var (urlBox, url) = Ui.Input("https://exam.school.lv", Keyboard.Url);
        url.Text = AppState.ServerUrl;
        var serverField = Ui.Field(Loc.T("Login.ServerUrl"), urlBox);
        serverField.IsVisible = useServer;
        var status = Ui.Message(Ui.AccentText);
        var error = Ui.Message(Ui.Bad);

        var modes = Ui.Segments(new[] { ("demo", Loc.T("Login.ModeDemo")), ("server", Loc.T("Login.ModeServer")) }, useServer ? "server" : "demo", key =>
        {
            useServer = key == "server";
            serverField.IsVisible = useServer;
            status.IsVisible = error.IsVisible = false;
        });

        async Task TestAsync()
        {
            status.IsVisible = error.IsVisible = false;
            if (!useServer) { status.Text = Loc.T("Login.DemoReady"); status.IsVisible = true; return; }
            if (!Valid(url.Text)) { error.Text = Loc.T("Mobile.HttpsRequired"); error.IsVisible = true; return; }
            try
            {
                using var probe = new RemoteBackend(url.Text!.Trim());
                var info = await probe.PingAsync();
                status.Text = Loc.F("Login.ServerOk", info.Version);
                status.IsVisible = true;
            }
            catch (Exception ex)
            {
                error.Text = Loc.Error(ex);
                error.IsVisible = true;
            }
        }

        async Task SaveAsync()
        {
            if (useServer && !Valid(url.Text)) { error.Text = Loc.T("Mobile.HttpsRequired"); error.IsVisible = true; return; }
            AppState.UseServer = useServer;
            if (useServer) AppState.ServerUrl = url.Text!.Trim().TrimEnd('/');
            AppState.Reset();
            onSaved();
            await Navigation.PopModalAsync();
        }

        ToolbarItems.Add(new ToolbarItem(Loc.T("Common.Cancel"), null, async () => await Navigation.PopModalAsync()));

        Content = Ui.Scroll(Ui.Stack(16,
            Ui.Card(new VerticalStackLayout
            {
                Spacing = 14,
                Children =
                {
                    Ui.H2(Loc.T("Login.Mode")),
                    modes,
                    Ui.Muted(Loc.T("Mobile.ModeText")),
                    serverField,
                    status,
                    error,
                    Ui.Secondary(Loc.T("Login.TestConnection"), TestAsync),
                    Ui.Primary(Loc.T("Common.Save"), SaveAsync)
                }
            })));
    }

    private static bool Valid(string? url) =>
        Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps && !string.IsNullOrEmpty(u.Host);
}
