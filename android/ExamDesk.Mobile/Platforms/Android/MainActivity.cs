using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;

namespace ExamDesk.Mobile;

/// <summary>
/// examdesk://join/CODE links (the QR codes made by ExamDesk) open the app directly,
/// also when scanned with the phone's normal camera app.
/// </summary>
[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTask,
    ScreenOrientation = ScreenOrientation.Portrait,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode |
                           ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
[IntentFilter(new[] { Intent.ActionView },
    Categories = new[] { Intent.CategoryDefault, Intent.CategoryBrowsable },
    DataScheme = "examdesk", DataHost = "join")]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Forward(Intent);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        Forward(intent);
    }

    private static void Forward(Intent? intent)
    {
        var data = intent?.DataString;
        if (!string.IsNullOrEmpty(data)) App.HandleJoinLink(data);
    }
}
