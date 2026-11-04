using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ExamDesk.Desktop.Controls;

/// <summary>Attached properties used by the control templates in Themes/Styles.xaml.</summary>
public static class Ui
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.RegisterAttached(
        "Icon", typeof(string), typeof(Ui), new FrameworkPropertyMetadata(null));
    public static string? GetIcon(DependencyObject d) => (string?)d.GetValue(IconProperty);
    public static void SetIcon(DependencyObject d, string? v) => d.SetValue(IconProperty, v);

    public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.RegisterAttached(
        "Placeholder", typeof(string), typeof(Ui), new FrameworkPropertyMetadata(""));
    public static string GetPlaceholder(DependencyObject d) => (string)d.GetValue(PlaceholderProperty);
    public static void SetPlaceholder(DependencyObject d, string v) => d.SetValue(PlaceholderProperty, v);

    public static readonly DependencyProperty HoverBackgroundProperty = DependencyProperty.RegisterAttached(
        "HoverBackground", typeof(Brush), typeof(Ui), new FrameworkPropertyMetadata(null));
    public static Brush? GetHoverBackground(DependencyObject d) => (Brush?)d.GetValue(HoverBackgroundProperty);
    public static void SetHoverBackground(DependencyObject d, Brush? v) => d.SetValue(HoverBackgroundProperty, v);

    public static readonly DependencyProperty PressedBackgroundProperty = DependencyProperty.RegisterAttached(
        "PressedBackground", typeof(Brush), typeof(Ui), new FrameworkPropertyMetadata(null));
    public static Brush? GetPressedBackground(DependencyObject d) => (Brush?)d.GetValue(PressedBackgroundProperty);
    public static void SetPressedBackground(DependencyObject d, Brush? v) => d.SetValue(PressedBackgroundProperty, v);

    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.RegisterAttached(
        "CornerRadius", typeof(CornerRadius), typeof(Ui), new FrameworkPropertyMetadata(new CornerRadius(8)));
    public static CornerRadius GetCornerRadius(DependencyObject d) => (CornerRadius)d.GetValue(CornerRadiusProperty);
    public static void SetCornerRadius(DependencyObject d, CornerRadius v) => d.SetValue(CornerRadiusProperty, v);
}

/// <summary>PasswordBox.Password is not bindable by design; this helper bridges it to view models.</summary>
public static class PasswordHelper
{
    public static readonly DependencyProperty BoundPasswordProperty = DependencyProperty.RegisterAttached(
        "BoundPassword", typeof(string), typeof(PasswordHelper),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnBoundPasswordChanged)); // null default: the first bound value ("") still triggers the hook-up

    public static readonly DependencyProperty PlaceholderVisibilityProperty = DependencyProperty.RegisterAttached(
        "PlaceholderVisibility", typeof(Visibility), typeof(PasswordHelper), new FrameworkPropertyMetadata(Visibility.Visible));

    private static readonly DependencyProperty IsUpdatingProperty = DependencyProperty.RegisterAttached(
        "IsUpdating", typeof(bool), typeof(PasswordHelper));

    public static string? GetBoundPassword(DependencyObject d) => (string?)d.GetValue(BoundPasswordProperty);
    public static void SetBoundPassword(DependencyObject d, string v) => d.SetValue(BoundPasswordProperty, v);
    public static Visibility GetPlaceholderVisibility(DependencyObject d) => (Visibility)d.GetValue(PlaceholderVisibilityProperty);
    public static void SetPlaceholderVisibility(DependencyObject d, Visibility v) => d.SetValue(PlaceholderVisibilityProperty, v);

    private static void OnBoundPasswordChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not PasswordBox box) return;
        box.PasswordChanged -= OnPasswordChanged;
        if (!(bool)box.GetValue(IsUpdatingProperty)) box.Password = (string?)e.NewValue ?? "";
        box.SetValue(PlaceholderVisibilityProperty, box.Password.Length == 0 ? Visibility.Visible : Visibility.Collapsed);
        box.PasswordChanged += OnPasswordChanged;
    }

    private static void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        var box = (PasswordBox)sender;
        box.SetValue(IsUpdatingProperty, true);
        SetBoundPassword(box, box.Password);
        box.SetValue(IsUpdatingProperty, false);
        box.SetValue(PlaceholderVisibilityProperty, box.Password.Length == 0 ? Visibility.Visible : Visibility.Collapsed);
    }
}

/// <summary>Circular score indicator for the result screen.</summary>
public sealed class ScoreRing : Grid
{
    public static readonly DependencyProperty PercentProperty = DependencyProperty.Register(
        nameof(Percent), typeof(double), typeof(ScoreRing), new FrameworkPropertyMetadata(0.0, (d, _) => ((ScoreRing)d).Redraw()));
    public static readonly DependencyProperty RingBrushProperty = DependencyProperty.Register(
        nameof(RingBrush), typeof(Brush), typeof(ScoreRing), new FrameworkPropertyMetadata(Brushes.DodgerBlue, (d, _) => ((ScoreRing)d).Redraw()));
    public static readonly DependencyProperty TrackBrushProperty = DependencyProperty.Register(
        nameof(TrackBrush), typeof(Brush), typeof(ScoreRing), new FrameworkPropertyMetadata(Brushes.LightGray, (d, _) => ((ScoreRing)d).Redraw()));
    public static readonly DependencyProperty ThicknessProperty = DependencyProperty.Register(
        nameof(Thickness), typeof(double), typeof(ScoreRing), new FrameworkPropertyMetadata(14.0, (d, _) => ((ScoreRing)d).Redraw()));

    private readonly Ellipse _track = new();
    private readonly Path _arc = new() { StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };

    public ScoreRing()
    {
        Children.Add(_track);
        Children.Add(_arc);
        SizeChanged += (_, _) => Redraw();
    }

    public double Percent { get => (double)GetValue(PercentProperty); set => SetValue(PercentProperty, value); }
    public Brush RingBrush { get => (Brush)GetValue(RingBrushProperty); set => SetValue(RingBrushProperty, value); }
    public Brush TrackBrush { get => (Brush)GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }
    public double Thickness { get => (double)GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }

    private void Redraw()
    {
        var size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 0) return;
        _track.Stroke = TrackBrush;
        _track.StrokeThickness = Thickness;
        _track.Width = _track.Height = size;
        _arc.Stroke = RingBrush;
        _arc.StrokeThickness = Thickness;

        var p = Math.Clamp(Percent, 0, 100) / 100.0;
        if (p <= 0) { _arc.Data = null; return; }
        if (p >= 0.9999) p = 0.9999;
        var r = (size - Thickness) / 2;
        var c = new Point(ActualWidth / 2, ActualHeight / 2);
        var angle = p * 2 * Math.PI;
        var start = new Point(c.X, c.Y - r);
        var end = new Point(c.X + r * Math.Sin(angle), c.Y - r * Math.Cos(angle));
        var figure = new PathFigure { StartPoint = start, IsClosed = false };
        figure.Segments.Add(new ArcSegment(end, new Size(r, r), 0, p > 0.5, SweepDirection.Clockwise, true));
        _arc.Data = new PathGeometry(new[] { figure });
    }
}

/// <summary>Lets a DatePicker show a clear (×) button while it has a date.</summary>
public static class DatePickerHelper
{
    public static readonly DependencyProperty HasDateProperty = DependencyProperty.RegisterAttached(
        "HasDate", typeof(bool), typeof(DatePickerHelper), new FrameworkPropertyMetadata(false));
    public static bool GetHasDate(DependencyObject d) => (bool)d.GetValue(HasDateProperty);
    public static void SetHasDate(DependencyObject d, bool v) => d.SetValue(HasDateProperty, v);

    public static readonly System.Windows.Input.ICommand ClearCommand =
        new CommunityToolkit.Mvvm.Input.RelayCommand<DatePicker>(p => { if (p is not null) p.SelectedDate = null; });

    static DatePickerHelper()
    {
        EventManager.RegisterClassHandler(typeof(DatePicker), DatePicker.SelectedDateChangedEvent,
            new EventHandler<SelectionChangedEventArgs>((s, _) => Update((DatePicker)s)));
        EventManager.RegisterClassHandler(typeof(DatePicker), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((s, _) => Update((DatePicker)s)));
    }

    /// <summary>Forces the static registration; called once at start-up.</summary>
    public static void Init() { }

    private static void Update(DatePicker p) => SetHasDate(p, p.SelectedDate is not null);
}