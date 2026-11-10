using Microsoft.Maui.Handlers;
using ZXing.Net.Maui.Controls;

namespace ExamDesk.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>().UseBarcodeReader();

#if ANDROID
        // Fields are drawn inside rounded boxes: hide Android's own underline.
        EntryHandler.Mapper.AppendToMapping("NoUnderline", (handler, _) =>
            handler.PlatformView.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent));
#endif
        return builder.Build();
    }
}
