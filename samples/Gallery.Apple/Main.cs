using Foundation;
using UIKit;

namespace GalleryApple;

/// <summary>
/// The gallery on iOS, tvOS and Mac Catalyst. Tap the right or left half (on tvOS, swipe) to switch pages; --page N
/// starts on page N.
/// </summary>
static class Program
{
    static void Main(string[] args) => UIApplication.Main(args, null, typeof(AppDelegate));
}

[Register("AppDelegate")]
public class AppDelegate : UIApplicationDelegate
{
    public override bool FinishedLaunching(UIApplication application, NSDictionary? launchOptions) => true;
}

/// <summary>Creates the window of the scene that Info.plist configures (UIApplicationSceneManifest).</summary>
[Register("SceneDelegate")]
public class SceneDelegate : UIResponder, IUIWindowSceneDelegate
{
    [Export("window")]
    public UIWindow? Window { get; set; }

    [Export("scene:willConnectToSession:options:")]
    public void WillConnect(UIScene scene, UISceneSession session, UISceneConnectionOptions connectionOptions)
    {
        if (scene is not UIWindowScene windowScene) return;
        Window = new UIWindow(windowScene) { RootViewController = new UIViewController { View = new GalleryView() } };
        Window.MakeKeyAndVisible();
    }
}
