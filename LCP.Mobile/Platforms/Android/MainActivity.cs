using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;

namespace LCP.Mobile;

/// <summary>
/// Activity principal Android de LCP.Mobile.
/// SoftInput.AdjustResize redimensiona automáticamente el WebView cuando se abre el teclado virtual
/// para evitar que cubra campos de formularios y modales.
/// </summary>
[Activity(
    Theme = "@style/Maui.SplashTheme",
    MainLauncher = true,
    WindowSoftInputMode = SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
}
