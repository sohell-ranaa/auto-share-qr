using System.Diagnostics;
using System.Text.RegularExpressions;

namespace AutoShareQR.Services;

public class CloudflareTunnel : IDisposable
{
    private Process? _tunnelProcess;
    private bool _disposed;
    private readonly int _localPort;

    public string? PublicUrl { get; private set; }
    public event Action<string>? OnStatusChanged;
    public event Action<string>? OnError;

    public CloudflareTunnel(int localPort)
    {
        _localPort = localPort;
    }

    public async Task<bool> StartAsync(CancellationToken cancellationToken = default)
    {
        var cloudflaredPath = await GetCloudflaredPath();
        if (cloudflaredPath == null)
        {
            OnError?.Invoke("cloudflared not found and could not be downloaded.");
            return false;
        }

        OnStatusChanged?.Invoke("Starting Cloudflare Tunnel...");

        var startInfo = new ProcessStartInfo
        {
            FileName = cloudflaredPath,
            Arguments = $"tunnel --url http://localhost:{_localPort}",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        _tunnelProcess = new Process { StartInfo = startInfo };

        var urlTcs = new TaskCompletionSource<string?>();
        var urlRegex = new Regex(@"https://[a-zA-Z0-9-]+\.trycloudflare\.com", RegexOptions.Compiled);

        _tunnelProcess.ErrorDataReceived += (sender, e) =>
        {
            if (string.IsNullOrEmpty(e.Data)) return;

            Debug.WriteLine($"[cloudflared] {e.Data}");

            var match = urlRegex.Match(e.Data);
            if (match.Success && !urlTcs.Task.IsCompleted)
            {
                urlTcs.TrySetResult(match.Value);
            }
        };

        _tunnelProcess.OutputDataReceived += (sender, e) =>
        {
            if (string.IsNullOrEmpty(e.Data)) return;

            Debug.WriteLine($"[cloudflared] {e.Data}");

            var match = urlRegex.Match(e.Data);
            if (match.Success && !urlTcs.Task.IsCompleted)
            {
                urlTcs.TrySetResult(match.Value);
            }
        };

        try
        {
            _tunnelProcess.Start();
            _tunnelProcess.BeginOutputReadLine();
            _tunnelProcess.BeginErrorReadLine();

            // Wait for URL with timeout
            using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

            try
            {
                var completedTask = await Task.WhenAny(
                    urlTcs.Task,
                    Task.Delay(Timeout.Infinite, linkedCts.Token)
                );

                if (completedTask == urlTcs.Task)
                {
                    PublicUrl = await urlTcs.Task;
                    if (PublicUrl != null)
                    {
                        OnStatusChanged?.Invoke("Tunnel established!");
                        return true;
                    }
                }
            }
            catch (OperationCanceledException) when (timeoutCts.Token.IsCancellationRequested)
            {
                OnError?.Invoke("Timeout waiting for tunnel URL");
            }
        }
        catch (Exception ex)
        {
            OnError?.Invoke($"Failed to start tunnel: {ex.Message}");
        }

        return false;
    }

    private async Task<string?> GetCloudflaredPath()
    {
        // Check in app directory first
        var appDir = AppDomain.CurrentDomain.BaseDirectory;
        var localPath = Path.Combine(appDir, "cloudflared.exe");

        if (File.Exists(localPath))
        {
            return localPath;
        }

        // Check if in PATH
        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var path in pathEnv.Split(Path.PathSeparator))
        {
            var fullPath = Path.Combine(path, "cloudflared.exe");
            if (File.Exists(fullPath))
            {
                return fullPath;
            }
        }

        // Check common installation locations
        var commonPaths = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "cloudflared", "cloudflared.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "cloudflared", "cloudflared.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cloudflared", "cloudflared.exe"),
        };

        foreach (var path in commonPaths)
        {
            if (File.Exists(path))
            {
                return path;
            }
        }

        // Try to download
        OnStatusChanged?.Invoke("Downloading cloudflared...");
        var downloader = new CloudflaredDownloader();
        var downloaded = await downloader.DownloadAsync(localPath);

        return downloaded ? localPath : null;
    }

    public void Stop()
    {
        if (_tunnelProcess != null && !_tunnelProcess.HasExited)
        {
            try
            {
                _tunnelProcess.Kill(entireProcessTree: true);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error stopping tunnel: {ex.Message}");
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        Stop();
        _tunnelProcess?.Dispose();

        GC.SuppressFinalize(this);
    }
}
