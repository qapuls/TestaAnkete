using ExamDesk.Core.Contracts;
using Microsoft.Maui.Controls.Shapes;

namespace ExamDesk.Mobile.Services;

/// <summary>Light / dark color pair (follows the phone theme or the choice in Settings).</summary>
public readonly record struct Tone(Color Light, Color Dark)
{
    public Tone(string light, string dark) : this(Color.FromArgb(light), Color.FromArgb(dark)) { }
    public Color Current => Application.Current?.RequestedTheme == AppTheme.Dark ? Dark : Light;
}

/// <summary>The design kit: same blue palette as the desktop app, big touch targets, rounded cards.</summary>
public static class Ui
{
    public static readonly Tone Bg = new("#F3F6FC", "#0A1120");
    public static readonly Tone Surface = new("#FFFFFF", "#111A2E");
    public static readonly Tone SurfaceAlt = new("#EEF2F9", "#18233B");
    public static readonly Tone Line = new("#E2E8F0", "#24324F");
    public static readonly Tone Text = new("#0F172A", "#E8EEF9");
    public static readonly Tone Dim = new("#64748B", "#94A3C2");
    public static readonly Tone Accent = new("#2563EB", "#3B82F6");
    public static readonly Tone AccentSoft = new("#DBEAFE", "#1B2B4D");
    public static readonly Tone AccentText = new("#1D4ED8", "#9DBEFF");
    public static readonly Tone Success = new("#16A34A", "#22C55E");
    public static readonly Tone SuccessSoft = new("#DCFCE7", "#11301F");
    public static readonly Tone Bad = new("#DC2626", "#F87171");
    public static readonly Tone DangerSoft = new("#FEE2E2", "#3A1717");
    public static readonly Tone Warning = new("#B45309", "#FBBF24");
    public static readonly Color Hero1 = Color.FromArgb("#0B1530");
    public static readonly Color Hero2 = Color.FromArgb("#1E3A8A");

    public static T Tint<T>(this T view, BindableProperty property, Tone tone) where T : BindableObject
    {
        view.SetAppThemeColor(property, tone.Light, tone.Dark);
        return view;
    }

    public static ContentPage Themed(this ContentPage page)
    {
        page.Tint(VisualElement.BackgroundColorProperty, Bg);
        return page;
    }

    // ---------- text ----------

    public static Label H1(string text) => new Label { Text = text, FontSize = 26, FontAttributes = FontAttributes.Bold }.Tint(Label.TextColorProperty, Text);
    public static Label H2(string text) => new Label { Text = text, FontSize = 19, FontAttributes = FontAttributes.Bold }.Tint(Label.TextColorProperty, Text);
    public static Label Body(string text, double size = 16) => new Label { Text = text, FontSize = size, LineBreakMode = LineBreakMode.WordWrap }.Tint(Label.TextColorProperty, Text);
    public static Label Muted(string text, double size = 14) => new Label { Text = text, FontSize = size, LineBreakMode = LineBreakMode.WordWrap }.Tint(Label.TextColorProperty, Dim);
    public static Label FieldLabel(string text) => new Label { Text = text, FontSize = 14, FontAttributes = FontAttributes.Bold, Margin = new Thickness(2, 0, 0, 6) }.Tint(Label.TextColorProperty, Dim);

    // ---------- containers ----------

    public static Border Card(View content, double padding = 18) => new Border
    {
        Content = content,
        Padding = padding,
        StrokeThickness = 1,
        StrokeShape = new RoundRectangle { CornerRadius = 18 }
    }.Tint(VisualElement.BackgroundColorProperty, Surface).Tint(Border.StrokeProperty, Line);

    public static Border Pill(string text, Tone background, Tone foreground) => new Border
    {
        Padding = new Thickness(10, 4),
        StrokeThickness = 0,
        HorizontalOptions = LayoutOptions.Start,
        VerticalOptions = LayoutOptions.Start,
        StrokeShape = new RoundRectangle { CornerRadius = 12 },
        Content = new Label { Text = text, FontSize = 13, FontAttributes = FontAttributes.Bold }.Tint(Label.TextColorProperty, foreground)
    }.Tint(VisualElement.BackgroundColorProperty, background);

    public static ScrollView Scroll(View content) => new() { Content = content };

    public static VerticalStackLayout Stack(double spacing = 14, params IView[] children)
    {
        var s = new VerticalStackLayout { Spacing = spacing, Padding = new Thickness(18, 16, 18, 28) };
        foreach (var c in children) s.Add(c);
        return s;
    }

    // ---------- buttons ----------

    public static Button Primary(string text, Func<Task> action)
    {
        var b = new Button { Text = text, HeightRequest = 54, CornerRadius = 14, FontSize = 17, FontAttributes = FontAttributes.Bold, TextColor = Colors.White }
            .Tint(VisualElement.BackgroundColorProperty, Accent);
        b.Clicked += async (_, _) => await Guard(b, action);
        return b;
    }

    public static Button Secondary(string text, Func<Task> action)
    {
        var b = new Button { Text = text, HeightRequest = 50, CornerRadius = 14, FontSize = 16, BorderWidth = 1 }
            .Tint(VisualElement.BackgroundColorProperty, Surface).Tint(Button.TextColorProperty, AccentText).Tint(Button.BorderColorProperty, Line);
        b.Clicked += async (_, _) => await Guard(b, action);
        return b;
    }

    public static Button Soft(string text, Func<Task> action)
    {
        var b = new Button { Text = text, HeightRequest = 46, CornerRadius = 12, FontSize = 15, FontAttributes = FontAttributes.Bold, Padding = new Thickness(16, 0) }
            .Tint(VisualElement.BackgroundColorProperty, AccentSoft).Tint(Button.TextColorProperty, AccentText);
        b.Clicked += async (_, _) => await Guard(b, action);
        return b;
    }

    public static Button Danger(string text, Func<Task> action)
    {
        var b = new Button { Text = text, HeightRequest = 50, CornerRadius = 14, FontSize = 16, FontAttributes = FontAttributes.Bold }
            .Tint(VisualElement.BackgroundColorProperty, DangerSoft).Tint(Button.TextColorProperty, Bad);
        b.Clicked += async (_, _) => await Guard(b, action);
        return b;
    }

    /// <summary>Disables the button while the action runs (no double taps).</summary>
    private static async Task Guard(Button b, Func<Task> action)
    {
        if (!b.IsEnabled) return;
        b.IsEnabled = false;
        try { await action(); }
        finally { b.IsEnabled = true; }
    }

    // ---------- inputs ----------

    public static (Border Box, Entry Entry) Input(string placeholder, Keyboard? keyboard = null)
    {
        var entry = new Entry { Placeholder = placeholder, FontSize = 17, Keyboard = keyboard ?? Keyboard.Default, ClearButtonVisibility = ClearButtonVisibility.WhileEditing }
            .Tint(Entry.TextColorProperty, Text).Tint(Entry.PlaceholderColorProperty, Dim);
        var box = new Border { Content = entry, Padding = new Thickness(12, 2), StrokeThickness = 1, StrokeShape = new RoundRectangle { CornerRadius = 14 } }
            .Tint(VisualElement.BackgroundColorProperty, SurfaceAlt).Tint(Border.StrokeProperty, Line);
        entry.Focused += (_, _) => box.Tint(Border.StrokeProperty, Accent);
        entry.Unfocused += (_, _) => box.Tint(Border.StrokeProperty, Line);
        return (box, entry);
    }

    /// <summary>Password field with an eye button that shows / hides the text.</summary>
    public static (View Box, Entry Entry) PasswordInput(string placeholder)
    {
        var (box, entry) = Input(placeholder);
        entry.IsPassword = true;
        entry.ClearButtonVisibility = ClearButtonVisibility.Never;
        var eye = new Button
        {
            Text = "👁", FontSize = 18, WidthRequest = 48, HeightRequest = 44, Padding = 0, BackgroundColor = Colors.Transparent,
            CornerRadius = 10
        }.Tint(Button.TextColorProperty, Dim);
        SemanticProperties.SetDescription(eye, Loc.T("Password.Show"));
        eye.Clicked += (_, _) =>
        {
            entry.IsPassword = !entry.IsPassword;
            eye.Text = entry.IsPassword ? "👁" : "🙈";
            SemanticProperties.SetDescription(eye, Loc.T(entry.IsPassword ? "Password.Show" : "Password.Hide"));
        };
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        grid.Add(entry, 0);
        grid.Add(eye, 1);
        box.Content = grid;
        box.Padding = new Thickness(12, 2, 2, 2);
        return (box, entry);
    }

    public static View Field(string label, View input) => new VerticalStackLayout { Spacing = 0, Children = { FieldLabel(label), input } };

    /// <summary>Segmented control (language, theme, …).</summary>
    public static View Segments(IReadOnlyList<(string Key, string Text)> items, string selected, Action<string> onSelect)
    {
        var grid = new Grid { ColumnSpacing = 4, Padding = 4 };
        var buttons = new List<Button>();
        void Paint(string key)
        {
            for (var i = 0; i < items.Count; i++)
            {
                var on = items[i].Key == key;
                buttons[i].Tint(VisualElement.BackgroundColorProperty, on ? Accent : SurfaceAlt);
                if (on) buttons[i].TextColor = Colors.White; else buttons[i].Tint(Button.TextColorProperty, Text);
            }
        }
        for (var i = 0; i < items.Count; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var key = items[i].Key;
            var b = new Button { Text = items[i].Text, HeightRequest = 44, CornerRadius = 11, FontSize = 14, FontAttributes = FontAttributes.Bold, Padding = new Thickness(4, 0) };
            b.Clicked += (_, _) => { Paint(key); onSelect(key); };
            buttons.Add(b);
            grid.Add(b, i);
        }
        Paint(selected);
        return new Border { Content = grid, Padding = 0, StrokeThickness = 1, StrokeShape = new RoundRectangle { CornerRadius = 14 } }
            .Tint(VisualElement.BackgroundColorProperty, SurfaceAlt).Tint(Border.StrokeProperty, Line);
    }

    public static Label Message(Tone fg) => new Label { FontSize = 14, IsVisible = false, LineBreakMode = LineBreakMode.WordWrap }.Tint(Label.TextColorProperty, fg);

    // ---------- errors ----------

    /// <summary>Runs a backend call; errors are shown as a dialog, an expired session returns to sign-in.</summary>
    public static async Task<bool> Run(Page page, Func<Task> action)
    {
        try
        {
            await action();
            return true;
        }
        catch (ApiException ex) when (ex.Code is ApiErrorCode.SessionExpired or ApiErrorCode.Unauthorized)
        {
            App.ShowLogin(Loc.T("Login.SessionExpired"));
            return false;
        }
        catch (Exception ex)
        {
            await page.DisplayAlertAsync(Loc.T("Mobile.Error"), Loc.Error(ex), Loc.T("Common.OK"));
            return false;
        }
    }

    public static string Pct(double? value) => value is null ? "—" : string.Format(Loc.Culture, "{0:0.#} %", value);
    public static string Local(DateTime utc, string format = "g") => utc.ToLocalTime().ToString(format, Loc.Culture);
}
