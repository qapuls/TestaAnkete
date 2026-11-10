using ExamDesk.Core.Qr;
using ExamDesk.Mobile.Services;
using Microsoft.Maui.Controls.Shapes;
using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;

namespace ExamDesk.Mobile.Pages;

/// <summary>Camera view that reads the teacher's QR code (examdesk://join/CODE) and returns it.</summary>
public sealed class ScanPage : ContentPage
{
    private readonly TaskCompletionSource<string?> _result = new();
    private readonly CameraBarcodeReaderView _camera;
    private bool _done;

    public Task<string?> Result => _result.Task;

    public ScanPage()
    {
        Title = Loc.T("Mobile.ScanQr");
        BackgroundColor = Colors.Black;

        _camera = new CameraBarcodeReaderView
        {
            Options = new BarcodeReaderOptions { Formats = BarcodeFormat.QrCode, AutoRotate = true, Multiple = false, TryHarder = true },
            CameraLocation = CameraLocation.Rear
        };
        _camera.BarcodesDetected += OnDetected;

        // Viewfinder frame + hint
        var frame = new Border
        {
            WidthRequest = 250, HeightRequest = 250, StrokeThickness = 4, Stroke = Colors.White, BackgroundColor = Colors.Transparent,
            StrokeShape = new RoundRectangle { CornerRadius = 26 }, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
            InputTransparent = true
        };
        var hint = new Border
        {
            Margin = new Thickness(24, 0, 24, 40), Padding = new Thickness(16, 12), StrokeThickness = 0, BackgroundColor = Color.FromArgb("#B30B1530"),
            StrokeShape = new RoundRectangle { CornerRadius = 14 }, VerticalOptions = LayoutOptions.End,
            Content = new Label { Text = Loc.T("Mobile.ScanHint"), TextColor = Colors.White, FontSize = 15, HorizontalTextAlignment = TextAlignment.Center }
        };
        var torch = new Button { Text = "🔦", FontSize = 22, WidthRequest = 56, HeightRequest = 56, CornerRadius = 28, BackgroundColor = Color.FromArgb("#B30B1530"), TextColor = Colors.White, HorizontalOptions = LayoutOptions.End, VerticalOptions = LayoutOptions.Start, Margin = 18 };
        torch.Clicked += (_, _) => _camera.IsTorchOn = !_camera.IsTorchOn;

        var grid = new Grid();
        grid.Add(_camera);
        grid.Add(frame);
        grid.Add(hint);
        grid.Add(torch);
        Content = grid;
    }

    private void OnDetected(object? sender, BarcodeDetectionEventArgs e)
    {
        var value = e.Results?.FirstOrDefault()?.Value;
        if (_done || string.IsNullOrWhiteSpace(value) || QrCodeService.ExtractCode(value) is null) return;
        _done = true;
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            _camera.IsDetecting = false;
            try { HapticFeedback.Default.Perform(HapticFeedbackType.Click); } catch { /* no vibration motor */ }
            _result.TrySetResult(value);
            await Navigation.PopAsync();
        });
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _camera.IsDetecting = false;
        _result.TrySetResult(null);
    }
}
