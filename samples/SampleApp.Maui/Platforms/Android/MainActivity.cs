using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;

namespace SampleApp.Maui;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, WindowSoftInputMode = SoftInput.AdjustResize, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = TestedChanges | ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
// AdjustResize shrinks the window above the soft keyboard so the cell being edited stays visible (docs/TEXT-INPUT.md#android).
public class MainActivity : MauiAppCompatActivity
{
#if KUMIKO_DEVFLOW
	// The device tests change the text size while a grid is on the screen; without this Android starts the activity again.
	private const ConfigChanges TestedChanges = ConfigChanges.FontScale;
#else
    private const ConfigChanges TestedChanges = 0;
#endif
}
