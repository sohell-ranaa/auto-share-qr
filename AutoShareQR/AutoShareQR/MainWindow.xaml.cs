using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using AutoShareQR.Models;
using AutoShareQR.Services;

namespace AutoShareQR;

public partial class MainWindow : Window
{
    private readonly ShareSession _session;
    private FileServer? _fileServer;
    private CloudflareTunnel? _tunnel;
    private DispatcherTimer? _countdownTimer;
    private readonly string _filePath;

    public MainWindow(string filePath)
    {
        InitializeComponent();

        _filePath = filePath;
        _session = new ShareSession
        {
            Token = Guid.NewGuid().ToString("N")[..12],
            StartTime = DateTime.Now,
            ExpiryTime = DateTime.Now.AddHours(24)
        };

        DataContext = _session;

        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        await InitializeShareAsync();
    }

    private async Task InitializeShareAsync()
    {
        try
        {
            // Validate file/folder
            if (!File.Exists(_filePath) && !Directory.Exists(_filePath))
            {
                _session.StatusMessage = "Error: File or folder not found.";
                MessageBox.Show($"The specified path does not exist:\n{_filePath}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                Close();
                return;
            }

            // Set file info
            var isFolder = Directory.Exists(_filePath);
            _session.IsFolder = isFolder;
            _session.FilePath = _filePath;
            _session.FileName = Path.GetFileName(_filePath);

            if (isFolder)
            {
                _session.FileSize = GetDirectorySize(_filePath);
            }
            else
            {
                _session.FileSize = new FileInfo(_filePath).Length;
            }

            _session.StatusMessage = "Starting local server...";

            // Start file server
            _fileServer = new FileServer(_session);
            _fileServer.OnDownloadCompleted += () =>
            {
                Dispatcher.Invoke(() => _session.DownloadCount++);
            };
            _fileServer.Start();

            _session.StatusMessage = "Starting Cloudflare Tunnel...";

            // Start tunnel
            _tunnel = new CloudflareTunnel(_fileServer.Port);
            _tunnel.OnStatusChanged += status =>
            {
                Dispatcher.Invoke(() => _session.StatusMessage = status);
            };
            _tunnel.OnError += error =>
            {
                Dispatcher.Invoke(() =>
                {
                    _session.StatusMessage = $"Error: {error}";
                    MessageBox.Show(error, "Tunnel Error", MessageBoxButton.OK, MessageBoxImage.Error);
                });
            };

            var tunnelStarted = await _tunnel.StartAsync();

            if (!tunnelStarted || string.IsNullOrEmpty(_tunnel.PublicUrl))
            {
                _session.StatusMessage = "Failed to establish tunnel.";
                return;
            }

            // Set the public URL
            _session.PublicUrl = _tunnel.PublicUrl;

            // Generate QR code
            var qrImage = QRCodeGenerator.GenerateQRCode(_session.PublicUrl, 8);
            QRCodeImage.Source = qrImage;

            // Mark as active
            _session.IsActive = true;
            _session.StatusMessage = "Sharing active!";

            // Start countdown timer
            StartCountdownTimer();
        }
        catch (Exception ex)
        {
            _session.StatusMessage = $"Error: {ex.Message}";
            Debug.WriteLine($"Initialization error: {ex}");
        }
    }

    private void StartCountdownTimer()
    {
        _countdownTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };

        _countdownTimer.Tick += (s, e) =>
        {
            _session.NotifyTimeRemainingChanged();

            // Check if expired
            if (_session.TimeRemaining <= TimeSpan.Zero)
            {
                _countdownTimer?.Stop();
                _session.StatusMessage = "Share link has expired.";
                StopSharing();
            }
        };

        _countdownTimer.Start();
    }

    private static long GetDirectorySize(string path)
    {
        try
        {
            return new DirectoryInfo(path)
                .EnumerateFiles("*", SearchOption.AllDirectories)
                .Sum(f => f.Length);
        }
        catch
        {
            return 0;
        }
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            // Double-click: do nothing (no maximize for this window)
            return;
        }
        DragMove();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void CopyUrl_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(_session.PublicUrl))
        {
            Clipboard.SetText(_session.PublicUrl);

            // Show brief feedback
            var originalContent = ((System.Windows.Controls.Button)sender).Content;
            ((System.Windows.Controls.Button)sender).Content = "Copied!";

            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            timer.Tick += (s, args) =>
            {
                ((System.Windows.Controls.Button)sender).Content = originalContent;
                timer.Stop();
            };
            timer.Start();
        }
    }

    private void Url_Click(object sender, MouseButtonEventArgs e)
    {
        if (!string.IsNullOrEmpty(_session.PublicUrl))
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = _session.PublicUrl,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to open URL: {ex.Message}");
            }
        }
    }

    private void StopSharing_Click(object sender, RoutedEventArgs e)
    {
        StopSharing();
        Close();
    }

    private void StopSharing()
    {
        _countdownTimer?.Stop();
        _tunnel?.Stop();
        _fileServer?.Stop();
        _session.IsActive = false;
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        StopSharing();
        _tunnel?.Dispose();
        _fileServer?.Dispose();
    }
}
