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
        // The themed splash waits on Avalonia, the theme, and settings. This card is up before that.
        EarlySplash.Show();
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
