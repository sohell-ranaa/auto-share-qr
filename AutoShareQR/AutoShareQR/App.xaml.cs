using System.Windows;

namespace AutoShareQR;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Check command line arguments
        if (e.Args.Length == 0)
        {
            MessageBox.Show(
                "AutoShareQR - Share files via QR code\n\n" +
                "Usage: AutoShareQR.exe <file_or_folder_path>\n\n" +
                "To use:\n" +
                "1. Run install.bat as Administrator to add context menu\n" +
                "2. Right-click any file or folder\n" +
                "3. Select 'Share via QR'",
                "AutoShareQR",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        var filePath = e.Args[0];

        // Handle paths with quotes
        filePath = filePath.Trim('"');

        var mainWindow = new MainWindow(filePath);
        mainWindow.Show();
    }
}
