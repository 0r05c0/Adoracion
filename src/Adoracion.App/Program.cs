using Avalonia;
using System;
using Adoracion.App.Services;

namespace Adoracion.App;

class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        // The media flyout reads the process id from the first window. This has to run first.
        WindowsMediaIdentity.Prepare();
        // The native splash is up before Avalonia. Its bar follows SplashStartup from here through the operator window.
        EarlySplash.Show();
        EarlySplash.Report(SplashStartup.Avalonia);
        WindowsMediaIdentity.EnsureShortcut();
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}
