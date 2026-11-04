using System.ComponentModel;
using System.Windows;
using ExamDesk.Desktop.Services;
using ExamDesk.Desktop.ViewModels;

namespace ExamDesk.Desktop;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        RestoreSize();
        StateChanged += (_, _) =>
        {
            UpdateMaximizedLayout();
            if (WindowState == WindowState.Normal) EnsureOnScreen();
        };
        Loaded += (_, _) => EnsureOnScreen();
        UpdateMaximizedLayout();
    }

    /// <summary>Keeps the whole window (including the bottom buttons) inside the visible work area.</summary>
    private void EnsureOnScreen()
    {
        if (WindowState != WindowState.Normal) return;
        var work = SystemParameters.WorkArea;
        if (Width > work.Width) Width = work.Width;
        if (Height > work.Height) Height = work.Height;
        if (Left + Width > work.Right) Left = work.Right - Width;
        if (Top + Height > work.Bottom) Top = work.Bottom - Height;
        if (Left < work.Left) Left = work.Left;
        if (Top < work.Top) Top = work.Top;
    }

    private void RestoreSize()
    {
        var s = AppServices.Settings;
        var work = SystemParameters.WorkArea;
        if (s.WindowWidth >= MinWidth && s.WindowHeight >= MinHeight)
        {
            Width = Math.Min(s.WindowWidth, work.Width);
            Height = Math.Min(s.WindowHeight, work.Height);
        }
        else
        {
            Width = Math.Min(Width, work.Width - 40);
            Height = Math.Min(Height, work.Height - 40);
        }
        // Small screens (e.g. 1366×768 laptops) start maximized.
        if (s.WindowMaximized || work.Width < 1300 || work.Height < 760) WindowState = WindowState.Maximized;
    }

    private void UpdateMaximizedLayout()
    {
        // A maximized chrome-less window extends past the screen edges by the resize border.
        Root.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
        MaxButton.Content = WindowState == WindowState.Maximized ? "" : "";
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Maximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(CancelEventArgs e)
    {
        if (DataContext is MainViewModel vm && !vm.ConfirmClose())
        {
            e.Cancel = true;
            return;
        }
        var s = AppServices.Settings;
        s.WindowMaximized = WindowState == WindowState.Maximized;
        if (WindowState == WindowState.Normal)
        {
            s.WindowWidth = ActualWidth;
            s.WindowHeight = ActualHeight;
        }
        s.Save();
        base.OnClosing(e);
    }
}
