using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using ExamDesk.Desktop.ViewModels;

namespace ExamDesk.Desktop.Views;

// Views contain no logic; everything lives in the view models (only keyboard shortcuts are wired here).
public partial class LoginView : UserControl { public LoginView() => InitializeComponent(); }
public partial class ChangePasswordView : UserControl { public ChangePasswordView() => InitializeComponent(); }
/// <summary>Main frame. On narrow windows (small laptops, high DPI scaling) the sidebar collapses to icons only.</summary>
public partial class ShellView : UserControl
{
    public const double CompactBelow = 1200;

    public static readonly DependencyProperty IsCompactProperty =
        DependencyProperty.Register(nameof(IsCompact), typeof(bool), typeof(ShellView));

    public bool IsCompact { get => (bool)GetValue(IsCompactProperty); set => SetValue(IsCompactProperty, value); }

    public ShellView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => IsCompact = e.NewSize.Width < CompactBelow;
    }
}
public partial class StudentHomeView : UserControl { public StudentHomeView() => InitializeComponent(); }
public partial class StaffHomeView : UserControl { public StaffHomeView() => InitializeComponent(); }
public partial class ResultView : UserControl { public ResultView() => InitializeComponent(); }
public partial class ReviewView : UserControl { public ReviewView() => InitializeComponent(); }
public partial class MyResultsView : UserControl { public MyResultsView() => InitializeComponent(); }
public partial class TestsView : UserControl { public TestsView() => InitializeComponent(); }
public partial class AccessCodesView : UserControl { public AccessCodesView() => InitializeComponent(); }
public partial class ResultsView : UserControl { public ResultsView() => InitializeComponent(); }
public partial class UsersView : UserControl { public UsersView() => InitializeComponent(); }
public partial class AuditView : UserControl { public AuditView() => InitializeComponent(); }
public partial class SettingsView : UserControl { public SettingsView() => InitializeComponent(); }

/// <summary>Exam screen. Keys: 1-9 / A-I choose an answer, Left/Right move between questions (when allowed).</summary>
public partial class TakeTestView : UserControl
{
    public TakeTestView()
    {
        InitializeComponent();
        Focusable = true;
        FocusVisualStyle = null;
        Loaded += (_, _) => Keyboard.Focus(this);
        PreviewKeyDown += OnKey;
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (DataContext is not TakeTestViewModel vm || vm.IsFinished) return;
        if (Keyboard.Modifiers != ModifierKeys.None || e.OriginalSource is TextBoxBase) return;

        var index = e.Key switch
        {
            >= Key.D1 and <= Key.D9 => e.Key - Key.D1,
            >= Key.NumPad1 and <= Key.NumPad9 => e.Key - Key.NumPad1,
            >= Key.A and <= Key.I => e.Key - Key.A,
            _ => -1
        };
        if (index >= 0)
        {
            if (index < vm.Current.Options.Count) vm.ToggleOptionCommand.Execute(vm.Current.Options[index]);
            e.Handled = true;
            return;
        }
        switch (e.Key)
        {
            case Key.Right or Key.PageDown when vm.AllowNavigation && !vm.IsLast:
                vm.NextCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Left or Key.PageUp when vm.CanGoBack:
                vm.PreviousCommand.Execute(null);
                e.Handled = true;
                break;
        }
    }
}

/// <summary>Test editor. Ctrl+S saves (the field being edited is committed first).</summary>
public partial class TestEditorView : UserControl
{
    public TestEditorView()
    {
        InitializeComponent();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.S || Keyboard.Modifiers != ModifierKeys.Control || DataContext is not TestEditorViewModel vm) return;
            if (Keyboard.FocusedElement is TextBox tb) tb.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            if (vm.SaveCommand.CanExecute(null)) vm.SaveCommand.Execute(null);
            e.Handled = true;
        };
    }
}
