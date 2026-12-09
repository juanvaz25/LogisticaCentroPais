using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using AndroidX.Core.View;

namespace LCP.Mobile;

/// <summary>
/// Activity principal Android de LCP.Mobile.
/// - SoftInput.AdjustResize redimensiona automáticamente el WebView cuando se abre el teclado virtual.
/// - SystemBarsInsetsListener aplica el padding exacto de la barra de estado superior (status bar / cutout),
///   la barra de navegación inferior del teléfono y el teclado virtual (IME) sobre el contenedor raíz,
///   evitando que textos superiores o el navbar inferior queden tapados en Android API 34/35.
/// </summary>
[Activity(
    Theme = "@style/Maui.SplashTheme",
    MainLauncher = true,
    WindowSoftInputMode = SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        if (Window?.DecorView is { } decorView)
        {
            decorView.SetBackgroundColor(Android.Graphics.Color.ParseColor("#EFECE6"));

            if (OperatingSystem.IsAndroidVersionAtLeast(23) && !OperatingSystem.IsAndroidVersionAtLeast(35))
            {
#pragma warning disable CA1422
                Window.SetStatusBarColor(Android.Graphics.Color.ParseColor("#EFECE6"));
                Window.SetNavigationBarColor(Android.Graphics.Color.ParseColor("#FAF8F5"));
#pragma warning restore CA1422
            }

            var controller = WindowCompat.GetInsetsController(Window, decorView);
            if (controller != null)
            {
                controller.AppearanceLightStatusBars = true;
                controller.AppearanceLightNavigationBars = true;
            }

            var contentView = FindViewById(Android.Resource.Id.Content);
            if (contentView != null)
            {
                ViewCompat.SetOnApplyWindowInsetsListener(contentView, new SystemBarsInsetsListener());
                ViewCompat.RequestApplyInsets(contentView);
            }
        }
    }

    private sealed class SystemBarsInsetsListener : Java.Lang.Object, IOnApplyWindowInsetsListener
    {
        public WindowInsetsCompat OnApplyWindowInsets(Android.Views.View v, WindowInsetsCompat insets)
        {
            var systemBars = insets.GetInsets(WindowInsetsCompat.Type.SystemBars() | WindowInsetsCompat.Type.DisplayCutout());
            var ime = insets.GetInsets(WindowInsetsCompat.Type.Ime());

            int left = systemBars?.Left ?? 0;
            int top = systemBars?.Top ?? 0;
            int right = systemBars?.Right ?? 0;
            int bottom = Math.Max(systemBars?.Bottom ?? 0, ime?.Bottom ?? 0);

            v.SetPadding(left, top, right, bottom);
            return WindowInsetsCompat.Consumed;
        }
    }
}
