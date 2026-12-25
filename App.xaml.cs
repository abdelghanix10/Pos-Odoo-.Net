using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace OdooPosLogin;

public partial class App : Application
{
    private const long MaxLogBytes = 256 * 1024;

    private static void AppendCappedLog(string path, string message)
    {
        try
        {
            var info = new FileInfo(path);
            if (info.Exists && info.Length + message.Length > MaxLogBytes)
            {
                // Overwrite instead of appending so logs never fill a small disk
                File.WriteAllText(path, message);
            }
            else
            {
                File.AppendAllText(path, message);
            }
        }
        catch { }
    }

    private static void LogError(string source, Exception? ex)
    {
        string message = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{source}] {ex?.ToString() ?? "Unknown exception"}\n";
        Console.Error.WriteLine(message);
        AppendCappedLog(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app_crash.log"), message);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Apply the embedded Arabic font (Assets/SFProAR_semibold.ttf) before any
        // window is created, so every control and receipt picks it up.
        PosFontUtils.ApplyApplicationFonts(Resources);

        // Prevent Windows touch over-scroll from dragging/bouncing the entire window
        EventManager.RegisterClassHandler(
            typeof(UIElement),
            UIElement.ManipulationBoundaryFeedbackEvent,
            new EventHandler<ManipulationBoundaryFeedbackEventArgs>((_, args) => args.Handled = true));

        AppendCappedLog(
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup.log"),
            $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] OnStartup entered\n");

        // Catch unhandled exceptions on the UI thread
        DispatcherUnhandledException += App_DispatcherUnhandledException;

        // Catch unhandled exceptions on non-UI threads
        AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;

        // Catch unobserved task exceptions
        TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;
    }

    private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogError("DispatcherUnhandledException", e.Exception);
        try
        {
            MessageBox.Show($"Application Error:\n\n{e.Exception.Message}\n\n{e.Exception.StackTrace}", "Pos Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch { }

        // If the main window hasn't even loaded yet, do not keep a zombie process alive
        if (MainWindow == null || !MainWindow.IsLoaded)
        {
            e.Handled = false;
        }
        else
        {
            e.Handled = true;
        }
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
