using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

namespace OdooPosLogin;

public partial class App : Application
{
    // Reuses the installer AppId GUID from setup.iss so the lock name is unique
    private const string MutexName = @"Local\OdooPOS_SingleInstance_Mutex_8F4B9A21-5C7E-4D3A-9B12-6E8A4F102938";
    private const string ActivateEventName = @"Local\OdooPOS_Activate_Event_8F4B9A21-5C7E-4D3A-9B12-6E8A4F102938";
    private const int SwRestore = 9;

    private static Mutex? _singleInstanceMutex;
    private static bool _ownsMutex;
    private EventWaitHandle? _activateEvent;
    private RegisteredWaitHandle? _activateWaitHandle;

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int dwProcessId);

    private static void LogError(string source, Exception? ex)
    {
        string message = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{source}] {ex?.ToString() ?? "Unknown exception"}\n";
        Console.Error.WriteLine(message);
        try
        {
            string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app_crash.log");
            if (File.Exists(logPath) && new FileInfo(logPath).Length > 256 * 1024)
                File.WriteAllText(logPath, message);
            else
                File.AppendAllText(logPath, message);
        }
        catch { }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        // 1. Acquire single-instance mutex BEFORE doing any UI or DB work
        _singleInstanceMutex = new Mutex(false, MutexName);
        try
        {
            _ownsMutex = _singleInstanceMutex.WaitOne(0, false);
        }
        catch (AbandonedMutexException)
        {
            // Previous instance crashed hard while holding the mutex; take ownership safely
            _ownsMutex = true;
        }

        if (!_ownsMutex)
        {
            ActivateExistingInstance();
            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
            Shutdown(0);
            return;
        }

        base.OnStartup(e);

        // 2. Listen for activation signals from any future launch attempt
        _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        _activateWaitHandle = ThreadPool.RegisterWaitForSingleObject(
            _activateEvent,
            (_, _) => Dispatcher.BeginInvoke(BringMainWindowToFront),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);

        // 3. Apply fonts, touch settings, and global exception handlers BEFORE creating MainWindow
        PosFontUtils.ApplyApplicationFonts(Resources);

        EventManager.RegisterClassHandler(
            typeof(UIElement),
            UIElement.ManipulationBoundaryFeedbackEvent,
            new EventHandler<ManipulationBoundaryFeedbackEventArgs>((_, args) => args.Handled = true));

        DispatcherUnhandledException += App_DispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
        TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;

        // 4. Manually create and show the single MainWindow
        var mainWindow = new MainWindow();
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { _activateWaitHandle?.Unregister(null); } catch { }
        try { _activateEvent?.Dispose(); } catch { }

        if (_ownsMutex && _singleInstanceMutex != null)
        {
            try { _singleInstanceMutex.ReleaseMutex(); } catch (ApplicationException) { }
        }
        _singleInstanceMutex?.Dispose();
        _singleInstanceMutex = null;

        base.OnExit(e);
    }

    private static void ActivateExistingInstance()
    {
        try
        {
            using var current = Process.GetCurrentProcess();
            foreach (var proc in Process.GetProcessesByName(current.ProcessName))
            {
                using (proc)
                {
                    if (proc.Id == current.Id) continue;

                    // Allow the existing instance to take foreground focus
                    AllowSetForegroundWindow(proc.Id);

                    IntPtr hwnd = proc.MainWindowHandle;
                    if (hwnd != IntPtr.Zero)
                    {
                        if (IsIconic(hwnd))
                            ShowWindow(hwnd, SwRestore);
                        SetForegroundWindow(hwnd);
                    }
                    break;
                }
            }

            if (EventWaitHandle.TryOpenExisting(ActivateEventName, out var existingEvent))
            {
                using (existingEvent)
                {
                    existingEvent.Set();
                }
            }
        }
        catch { }
    }

    private void BringMainWindowToFront()
    {
        if (MainWindow == null) return;

        if (!MainWindow.IsVisible)
            MainWindow.Show();

        IntPtr hwnd = new WindowInteropHelper(MainWindow).Handle;
        if (hwnd != IntPtr.Zero && IsIconic(hwnd))
        {
            ShowWindow(hwnd, SwRestore); // Only restore if minimized (preserves Maximized/Fullscreen)
        }

        MainWindow.Activate();
        MainWindow.Focus();
    }

    private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogError("DispatcherUnhandledException", e.Exception);
        try
        {
            MessageBox.Show(
                $"Application Error:\n\n{e.Exception.Message}\n\n{e.Exception.StackTrace}",
                "Pos Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        catch { }

        e.Handled = MainWindow != null && MainWindow.IsLoaded;
    }

    private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        LogError("AppDomain_UnhandledException", e.ExceptionObject as Exception);
    }

    private void TaskScheduler_UnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        LogError("TaskScheduler_UnobservedTaskException", e.Exception);
        e.SetObserved();
    }
}
