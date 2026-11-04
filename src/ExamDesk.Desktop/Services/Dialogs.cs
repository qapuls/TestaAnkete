using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ExamDesk.Desktop.Controls;
using Microsoft.Win32;

namespace ExamDesk.Desktop.Services;

public enum DialogKind { Info, Success, Warning, Error, Question }

/// <summary>Themed modal dialogs (consistent with the app design instead of the system MessageBox).</summary>
public static class Dialogs
{
    public static void Info(string message, string? title = null) => Show(DialogKind.Info, title ?? L.T("Dialog.Info"), message, L.T("Common.OK"));
    /// <summary>Success is confirmed with a toast; only falls back to a dialog before the main window exists.</summary>
    public static void Success(string message, string? title = null)
    {
        if (Application.Current.MainWindow?.IsVisible == true && AppServices.Main is not null) AppServices.Main.ShowToast(message);
        else Show(DialogKind.Success, title ?? L.T("Dialog.Done"), message, L.T("Common.OK"));
    }
    public static void Error(string message, string? title = null) => Show(DialogKind.Error, title ?? L.T("Dialog.Error"), message, L.T("Common.OK"));

    public static bool Confirm(string message, string? title = null, string? yes = null, bool danger = false) =>
        Show(danger ? DialogKind.Warning : DialogKind.Question, title ?? L.T("Dialog.Confirm"), message, yes ?? L.T("Common.Yes"), L.T("Common.Cancel"), danger);

    public static bool Show(DialogKind kind, string title, string message, string primary, string? secondary = null, bool danger = false) =>
        ShowContent(kind, title, new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 14,
            Foreground = (Brush)Application.Current.FindResource("Brush.Text"),
            MaxWidth = 460
        }, primary, secondary, danger);

    public static bool ShowContent(DialogKind kind, string title, FrameworkElement content, string primary, string? secondary = null,
        bool danger = false, double width = 520)
    {
        var owner = Application.Current.MainWindow;
        var (glyph, brushKey) = kind switch
        {
            DialogKind.Success => ("\uE73E", "Brush.Success"),
            DialogKind.Warning => ("\uE7BA", "Brush.Warning"),
            DialogKind.Error => ("\uEA39", "Brush.Danger"),
            DialogKind.Question => ("\uE9CE", "Brush.Accent"),
            _ => ("\uE946", "Brush.Accent")
        };

        var window = new Window
        {
            Owner = owner?.IsVisible == true ? owner : null,
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize,
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = owner?.IsVisible == true ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            ShowInTaskbar = owner?.IsVisible != true,
            Title = title,
            FontFamily = (FontFamily)Application.Current.FindResource("Font.Text"),
            Language = owner?.Language ?? System.Windows.Markup.XmlLanguage.GetLanguage("en-US")
        };

        var icon = new Border
        {
            Width = 40, Height = 40, CornerRadius = new CornerRadius(20), VerticalAlignment = VerticalAlignment.Top,
            Background = (Brush)Application.Current.FindResource(brushKey == "Brush.Accent" ? "Brush.AccentSoft" : brushKey == "Brush.Success" ? "Brush.SuccessSoft" : brushKey == "Brush.Danger" ? "Brush.DangerSoft" : "Brush.WarningSoft"),
            Child = new TextBlock { Text = glyph, Style = (Style)Application.Current.FindResource("Icon"), FontSize = 18, Foreground = (Brush)Application.Current.FindResource(brushKey) }
        };

        var header = new TextBlock { Text = title, Style = (Style)Application.Current.FindResource("Text.H3"), FontSize = 17, Margin = new Thickness(0, 0, 0, 8) };
        var body = new StackPanel { Margin = new Thickness(16, 2, 0, 0) };
        body.Children.Add(header);
        body.Children.Add(content);

        var top = new Grid();
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition());
        top.Children.Add(icon);
        Grid.SetColumn(body, 1);
        top.Children.Add(body);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 24, 0, 0) };
        bool result = false;
        if (secondary is not null)
        {
            var cancel = new Button { Content = secondary, IsCancel = true, MinWidth = 96, Margin = new Thickness(0, 0, 10, 0) };
            cancel.Click += (_, _) => window.Close();
            buttons.Children.Add(cancel);
        }
        var ok = new Button
        {
            Content = primary, IsDefault = true, MinWidth = 96,
            Style = (Style)Application.Current.FindResource(danger ? "Btn.Danger" : "Btn.Primary")
        };
        if (secondary is null) ok.IsCancel = true;
        ok.Click += (_, _) => { result = true; window.Close(); };
        buttons.Children.Add(ok);

        var root = new StackPanel();
        root.Children.Add(top);
        root.Children.Add(buttons);

        var card = new Border
        {
            Background = (Brush)Application.Current.FindResource("Brush.Surface"),
            BorderBrush = (Brush)Application.Current.FindResource("Brush.Border"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(24),
            Margin = new Thickness(24),
            Width = width,
            Effect = (System.Windows.Media.Effects.Effect)Application.Current.FindResource("Shadow.Popup"),
            Child = root
        };
        card.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) window.DragMove(); };
        window.Content = card;
        window.Loaded += (_, _) => ok.Focus();
        // Dim the main window while a modal dialog is open.
        var dimmed = window.Owner?.Content as UIElement;
        var previousOpacity = dimmed?.Opacity ?? 1;
        if (dimmed is not null) dimmed.Opacity = 0.45;
        try { window.ShowDialog(); }
        finally { if (dimmed is not null) dimmed.Opacity = previousOpacity; }
        return result;
    }

    public static string? OpenFile(string filter, string? title = null)
    {
        var dlg = new OpenFileDialog { Filter = filter, Title = title ?? "", CheckFileExists = true };
        return dlg.ShowDialog(Application.Current.MainWindow) == true ? dlg.FileName : null;
    }

    public static string? SaveFile(string filter, string fileName, string? title = null)
    {
        var dlg = new SaveFileDialog { Filter = filter, FileName = fileName, Title = title ?? "", AddExtension = true, OverwritePrompt = true };
        return dlg.ShowDialog(Application.Current.MainWindow) == true ? dlg.FileName : null;
    }

    public const string ExcelFilter = "Excel (*.xlsx)|*.xlsx";
    public const string CsvFilter = "CSV (*.csv)|*.csv";
    public const string PngFilter = "PNG (*.png)|*.png";
    public const string BackupFilter = "ExamDesk backup (*.db)|*.db";

    /// <summary>Makes a UI element for the dialog body with the icon styles available.</summary>
    public static TextBlock Text(string text, bool muted = false) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        FontSize = muted ? 13 : 14,
        Margin = new Thickness(0, 0, 0, 6),
        Foreground = (Brush)Application.Current.FindResource(muted ? "Brush.TextMuted" : "Brush.Text")
    };

}
