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
        var (pinBox, pin) = Ui.Input(Loc.T("Login.CertPinHint"));
        pin.Text = AppState.ServerPin is { Length: 64 } p ? RemoteBackend.FormatPin(p) : "";
        pin.FontSize = 13;
        var serverField = new VerticalStackLayout { Spacing = 12, Children = { Ui.Field(Loc.T("Login.ServerUrl"), urlBox), Ui.Field(Loc.T("Login.CertPin"), pinBox) } };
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
                var address = url.Text!.Trim();
                var pinned = RemoteBackend.NormalizePin(pin.Text);
                // An own (self-signed) school certificate has to be confirmed once by comparing its fingerprint.
                var cert = await RemoteBackend.InspectCertificateAsync(address);
                if (pinned is not null && !string.Equals(pinned, cert.Fingerprint, StringComparison.OrdinalIgnoreCase))
                {
                    error.Text = Loc.F("Login.CertMismatch", RemoteBackend.FormatPin(cert.Fingerprint));
                    error.IsVisible = true;
                    return;
                }
                if (pinned is null && !cert.IsTrusted)
                {
                    if (!await DisplayAlertAsync(Loc.T("Login.TrustCertTitle"),
                            Loc.F("Login.TrustCertText", cert.Subject, RemoteBackend.FormatPin(cert.Fingerprint)), Loc.T("Login.TrustCert"), Loc.T("Common.Cancel")))
                    {
                        error.Text = Loc.T("Login.CertNotTrusted");
                        error.IsVisible = true;
                        return;
                    }
                    pinned = cert.Fingerprint;
                    pin.Text = RemoteBackend.FormatPin(pinned);
                }
                using var probe = new RemoteBackend(address, null, pinned);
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
            if (useServer)
            {
                try { AppState.ServerPin = RemoteBackend.NormalizePin(pin.Text); }
                catch (ArgumentException ex) { error.Text = ex.Message; error.IsVisible = true; return; }
                AppState.ServerUrl = url.Text!.Trim().TrimEnd('/');
            }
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
