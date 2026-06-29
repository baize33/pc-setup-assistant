using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace NewPcControlPanel;

public partial class App : Application
{
    private static readonly string LogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PcSetupAssistant",
        "run.log");

    private void App_Startup(object sender, StartupEventArgs e)
    {
        Log("startup");
        var window = new MainWindow();
        MainWindow = window;
        window.SourceInitialized += (_, _) => Log($"source initialized hwnd={new System.Windows.Interop.WindowInteropHelper(window).Handle}");
        window.Loaded += (_, _) => Log("main window loaded");
        window.Activated += (_, _) => Log("main window activated");
        window.Closed += (_, _) => Log("main window closed");
        window.Show();
        Log("main window show called");
    }

    private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log(e.Exception.ToString());
        MessageBox.Show(e.Exception.ToString(), "PC 设置助手 error", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    private static void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            File.AppendAllText(LogPath, $"{DateTime.Now:O} {message}{Environment.NewLine}");
        }
        catch
        {
            // Logging must never prevent the setup panel from opening.
        }
    }
}
