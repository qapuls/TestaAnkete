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
        StateChanged += (_, _) => UpdateMaximizedLayout();
        UpdateMaximizedLayout();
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
