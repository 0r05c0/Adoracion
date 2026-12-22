using Avalonia;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Adoracion.App.Services;
using Adoracion.Infrastructure.Services;
using Adoracion.Infrastructure.Settings;

namespace Adoracion.App;

class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        TerminalConsole.AttachToParent();
        // The switch comes from --log or the app-data JSON, so a crash before settings.db opens is still logged.
        var loggingSwitch = new LoggingSwitch(
            UserSettingsFile.ForAppData().ReadLogging(),
            forced: args.Contains("--log", StringComparer.OrdinalIgnoreCase));
        var logger = new LoggingService(Path.Combine(AppDataLocation.GetDirectory(), "logs"), loggingSwitch);
        var errors = new UnhandledErrorReporter(logger);
        UnhandledErrorReporter.Shared = errors;
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            errors.ReportDomain(e.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, e) =>
            logger.Log("Unobserved task exception: " + e.Exception);
        logger.Log("Startup: Adoracion " + typeof(Program).Assembly.GetName().Version + " on " + Environment.OSVersion + ".");

        try
        {
            // The media flyout reads the process id from the first window. This has to run first.
            WindowsMediaIdentity.Prepare();
            // The native splash is up before Avalonia. Its bar follows SplashStartup from here through the operator window.
            EarlySplash.Show();
            logger.Log("Startup: splash shown.");
            EarlySplash.Report(SplashStartup.Avalonia);
            WindowsMediaIdentity.EnsureShortcut();
            logger.Log("Startup: starting Avalonia.");
            BuildAvaloniaApp(() => new App(logger, loggingSwitch)).StartWithClassicDesktopLifetime(args);
            logger.Log("Shutdown: Avalonia exited.");
        }
        catch (Exception ex)
        {
            errors.ReportStartup(ex);
            throw;
        }
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => Configure(AppBuilder.Configure<App>());

    private static AppBuilder BuildAvaloniaApp(Func<App> app)
        => Configure(AppBuilder.Configure(app));

    private static AppBuilder Configure(AppBuilder builder)
        => builder
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}
