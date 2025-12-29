using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace AutoShareQRSetup;

public partial class MainWindow : Window
{
    private const string AppName = "AutoShareQR";
    private const string InstallFolder = "AutoShareQR";
    private int _currentPage = 0;

    public MainWindow()
    {
        InitializeComponent();
        LoadIcon();
    }

    private void LoadIcon()
    {
        try
        {
            var assembly = Assembly.GetExecutingAssembly();
            using var stream = assembly.GetManifestResourceStream("icon.ico");
            if (stream != null)
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                bitmap.Freeze();
                AppIcon.Source = bitmap;
                Icon = bitmap;
            }
        }
        catch { }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private async void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPage == 0)
        {
            _currentPage = 1;
            ShowPage(1);
            await PerformInstallation();
        }
        else if (_currentPage == 2 || _currentPage == 3)
        {
            Close();
        }
    }

    private void ShowPage(int page)
    {
        WelcomePage.Visibility = page == 0 ? Visibility.Visible : Visibility.Collapsed;
        InstallingPage.Visibility = page == 1 ? Visibility.Visible : Visibility.Collapsed;
        CompletePage.Visibility = page == 2 ? Visibility.Visible : Visibility.Collapsed;
        ErrorPage.Visibility = page == 3 ? Visibility.Visible : Visibility.Collapsed;

        switch (page)
        {
            case 0:
                NextButton.Content = "Install";
                CancelButton.Visibility = Visibility.Visible;
                break;
            case 1:
                NextButton.Content = "Installing...";
                NextButton.IsEnabled = false;
                CancelButton.Visibility = Visibility.Collapsed;
                break;
            case 2:
                NextButton.Content = "Finish";
                NextButton.IsEnabled = true;
                CancelButton.Visibility = Visibility.Collapsed;
                break;
            case 3:
                NextButton.Content = "Close";
                NextButton.IsEnabled = true;
                CancelButton.Visibility = Visibility.Collapsed;
                break;
        }
    }

    private void KillExistingProcesses()
    {
        foreach (var process in Process.GetProcessesByName("AutoShareQR"))
        {
            try
            {
                process.Kill();
                process.WaitForExit(3000);
            }
            catch { }
        }

        foreach (var process in Process.GetProcessesByName("cloudflared"))
        {
            try
            {
                process.Kill();
                process.WaitForExit(3000);
            }
            catch { }
        }
    }

    private async Task PerformInstallation()
    {
        try
        {
            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var installPath = Path.Combine(programFiles, InstallFolder);
            var exePath = Path.Combine(installPath, "AutoShareQR.exe");
            var cloudflaredPath = Path.Combine(installPath, "cloudflared.exe");

            UpdateProgress(5, "Stopping existing processes...");
            await Task.Run(() => KillExistingProcesses());
            await Task.Delay(500);

            UpdateProgress(15, "Creating installation directory...");
            await Task.Delay(200);
            Directory.CreateDirectory(installPath);

            UpdateProgress(30, "Extracting AutoShareQR...");
            await Task.Delay(200);
            await ExtractResource("AutoShareQR.exe", exePath);

            UpdateProgress(55, "Extracting Cloudflare Tunnel...");
            await Task.Delay(200);
            await ExtractResource("cloudflared.exe", cloudflaredPath);

            UpdateProgress(75, "Adding context menu entries...");
            await Task.Delay(200);
            RegisterContextMenu(exePath);

            UpdateProgress(90, "Registering application...");
            await Task.Delay(200);
            RegisterUninstaller(installPath, exePath);

            UpdateProgress(100, "Installation complete!");
            await Task.Delay(500);

            _currentPage = 2;
            ShowPage(2);
        }
        catch (Exception ex)
        {
            _currentPage = 3;
            ErrorMessage.Text = "Error: " + ex.Message + "\n\nPlease close any running AutoShareQR windows and try again.";
            ShowPage(3);
        }
    }

    private void UpdateProgress(int value, string status)
    {
        Dispatcher.Invoke(() =>
        {
            InstallProgress.Value = value;
            InstallStatus.Text = status;
        });
    }

    private async Task ExtractResource(string resourceName, string destinationPath)
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream == null)
            throw new Exception("Could not find embedded resource: " + resourceName);

        if (File.Exists(destinationPath))
        {
            try
            {
                File.Delete(destinationPath);
            }
            catch (IOException)
            {
                await Task.Delay(1000);
                KillExistingProcesses();
                await Task.Delay(500);
                File.Delete(destinationPath);
            }
        }

        using var fileStream = new FileStream(destinationPath, FileMode.Create, FileAccess.Write);
        await stream.CopyToAsync(fileStream);
    }

    private void RegisterContextMenu(string exePath)
    {
        // Icon format: path,iconIndex - no quotes needed for Icon value
        var iconPath = exePath + ",0";

        using (var key = Registry.ClassesRoot.CreateSubKey(@"*\shell\ShareViaQR"))
        {
            key?.SetValue("", "Share via QR");
            key?.SetValue("Icon", iconPath);
        }
        using (var key = Registry.ClassesRoot.CreateSubKey(@"*\shell\ShareViaQR\command"))
        {
            key?.SetValue("", "\"" + exePath + "\" \"%1\"");
        }

        using (var key = Registry.ClassesRoot.CreateSubKey(@"Directory\shell\ShareViaQR"))
        {
            key?.SetValue("", "Share via QR");
            key?.SetValue("Icon", iconPath);
        }
        using (var key = Registry.ClassesRoot.CreateSubKey(@"Directory\shell\ShareViaQR\command"))
        {
            key?.SetValue("", "\"" + exePath + "\" \"%1\"");
        }

        using (var key = Registry.ClassesRoot.CreateSubKey(@"Directory\Background\shell\ShareViaQR"))
        {
            key?.SetValue("", "Share via QR");
            key?.SetValue("Icon", iconPath);
        }
        using (var key = Registry.ClassesRoot.CreateSubKey(@"Directory\Background\shell\ShareViaQR\command"))
        {
            key?.SetValue("", "\"" + exePath + "\" \"%V\"");
        }
    }

    private void RegisterUninstaller(string installPath, string exePath)
    {
        using var key = Registry.LocalMachine.CreateSubKey(
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\AutoShareQR");

        key?.SetValue("DisplayName", "AutoShareQR");
        key?.SetValue("DisplayVersion", "1.0.0");
        key?.SetValue("Publisher", "AutoShareQR");
        key?.SetValue("InstallLocation", installPath);
        key?.SetValue("DisplayIcon", exePath + ",0");
        key?.SetValue("UninstallString", "\"" + Environment.ProcessPath + "\" /uninstall");
        key?.SetValue("NoModify", 1);
        key?.SetValue("NoRepair", 1);
        key?.SetValue("EstimatedSize", 250000);
    }
}
