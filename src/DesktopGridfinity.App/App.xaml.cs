using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using DesktopGridfinity.App.Services;

namespace DesktopGridfinity.App;

public partial class App : System.Windows.Application
{
    private const string MutexName = @"Local\DesktopGridfinity_SingleInstance_Mutex";
    private const string ShowSettingsEventName = @"Local\DesktopGridfinity_ShowSettings_Event";

    private Mutex? _instanceMutex;
    private bool _ownsMutex;
    private EventWaitHandle? _showSettingsEvent;
    private RegisteredWaitHandle? _waitRegistration;
    private GridfinityCoordinator? _coordinator;

    public static string AppVersion =>
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "2.0.0";

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        RegisterExceptionHandlers();

        _instanceMutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        _ownsMutex = createdNew;
        if (!createdNew)
        {
            if (EventWaitHandle.TryOpenExisting(ShowSettingsEventName, out var existingEvent))
            {
                existingEvent.Set();
                existingEvent.Dispose();
            }
            Shutdown();
            return;
        }

        _showSettingsEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSettingsEventName);
        _waitRegistration = ThreadPool.RegisterWaitForSingleObject(
            _showSettingsEvent,
            (_, _) => Dispatcher.BeginInvoke(() => _coordinator?.ShowSettings()),
            state: null,
            millisecondsTimeOutInterval: -1,
            executeOnlyOnce: false);

        var startMinimized = e.Args.Any(a =>
            string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a, "-m", StringComparison.OrdinalIgnoreCase));

        _coordinator = new GridfinityCoordinator();
        _coordinator.Initialize(startMinimized);
    }

    private void RegisterExceptionHandlers()
    {
        DispatcherUnhandledException += (_, args) =>
        {
            LogException("DispatcherUnhandledException", args.Exception);
            args.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
                LogException("AppDomainUnhandledException", ex);
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogException("UnobservedTaskException", args.Exception);
            args.SetObserved();
        };
    }

    internal static void LogException(string source, Exception ex)
    {
        try
        {
            var logDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "DesktopGridfinity",
                "logs");
            Directory.CreateDirectory(logDir);
            var logFile = Path.Combine(logDir, "app-errors.log");
            var entry = $"[{DateTimeOffset.Now:O}] [{source}] {ex}{Environment.NewLine}";
            File.AppendAllText(logFile, entry);
        }
        catch
        {
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _waitRegistration?.Unregister(null);
        _showSettingsEvent?.Dispose();
        _coordinator?.Dispose();
        if (_ownsMutex)
        {
            try { _instanceMutex?.ReleaseMutex(); } catch { }
            _ownsMutex = false;
        }
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }
}
