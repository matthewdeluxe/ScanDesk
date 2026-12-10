using System.IO;
using System.Threading;
using System.Windows;

namespace ScanDesk;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    private const string MutexName = @"Local\ScanDesk.SingleInstance";
    private const string ActivateName = @"Local\ScanDesk.Activate";

    private static Mutex? _instanceMutex;
    private static EventWaitHandle? _activate;

    public App()
    {
        // Show unexpected errors instead of closing silently, and keep a log for troubleshooting.
        DispatcherUnhandledException += (_, e) =>
        {
            try
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScanDesk");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "crash.log"),
                    $"{DateTime.Now:u}{Environment.NewLine}{e.Exception}{Environment.NewLine}{Environment.NewLine}");
            }
            catch { /* logging is best effort */ }
            MessageBox.Show(e.Exception.Message, "ScanDesk", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        };
    }

    private void App_Startup(object sender, StartupEventArgs e)
    {
        _activate = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateName);
        _instanceMutex = new Mutex(false, MutexName);
        try
        {
            if (!_instanceMutex.WaitOne(0))
            {
                try { _activate.Set(); } catch { /* the first window may already be gone */ }
                Shutdown();
                return;
            }
        }
        catch (AbandonedMutexException)
        {
            // The previous copy crashed while it held the mutex. This copy owns it now.
        }

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
        ThreadPool.RegisterWaitForSingleObject(_activate, (_, _) =>
        {
            window.Dispatcher.BeginInvoke(() =>
            {
                if (window.Dispatcher.HasShutdownStarted) return;
                if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
                window.Show();
                window.Activate();
                window.Topmost = true;
                window.Topmost = false;
            });
        }, null, Timeout.Infinite, false);
    }
}

