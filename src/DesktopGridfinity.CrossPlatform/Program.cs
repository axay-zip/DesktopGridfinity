using Avalonia;
using DesktopGridfinity.Core.Platform;

namespace DesktopGridfinity.CrossPlatform;

internal static class Program
{
    private const string MutexName = "DesktopGridfinity.SingleInstance";

    /// <summary>True when started with --minimized (for example from start-at-login).</summary>
    public static bool StartMinimized { get; private set; }

    [STAThread]
    public static int Main(string[] args)
    {
        StartMinimized = args.Contains("--minimized", StringComparer.OrdinalIgnoreCase);

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex)
                CrashLog.Write("AppDomain", ex);
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            CrashLog.Write("Task", e.Exception);
            e.SetObserved();
        };

        using var mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        if (!createdNew)
        {
            Console.Error.WriteLine("DesktopGridfinity is already running.");
            return 0;
        }

        try
        {
            return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            CrashLog.Write("Main", ex);
            throw;
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    // Also used by the Avalonia previewer.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            // Menu-bar-only app on macOS: no Dock icon even when run outside the .app bundle (LSUIElement covers the bundle).
            .With(new MacOSPlatformOptions { ShowInDock = false })
            .WithInterFont()
            .LogToTrace();
}

/// <summary>Appends unhandled exceptions to {data root}/logs/app-errors.log.</summary>
internal static class CrashLog
{
    public static void Write(string source, Exception ex)
    {
        try
        {
            var dir = Path.Combine(AppPaths.DataRoot, "logs");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "app-errors.log"), $"[{DateTimeOffset.Now:O}] [{source}] {ex}{Environment.NewLine}");
        }
        catch
        {
            // Never let logging crash the app.
        }
    }
}
