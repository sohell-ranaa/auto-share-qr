using System.Diagnostics;
using System.Net.Http;
using System.IO;

namespace AutoShareQR.Services;

public class CloudflaredDownloader
{
    private const string DownloadUrl = "https://github.com/cloudflare/cloudflared/releases/latest/download/cloudflared-windows-amd64.exe";

    public event Action<int>? OnProgressChanged;
    public event Action<string>? OnStatusChanged;

    public async Task<bool> DownloadAsync(string destinationPath, CancellationToken cancellationToken = default)
    {
        try
        {
            OnStatusChanged?.Invoke("Downloading cloudflared...");

            using var httpClient = new HttpClient();
            httpClient.Timeout = TimeSpan.FromMinutes(5);

            using var response = await httpClient.GetAsync(DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();

            var totalBytes = response.Content.Headers.ContentLength ?? -1;
            var downloadedBytes = 0L;

            // Ensure directory exists
            var directory = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var fileStream = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true);

            var buffer = new byte[8192];
            int bytesRead;
            var lastProgressReport = DateTime.Now;

            while ((bytesRead = await contentStream.ReadAsync(buffer, cancellationToken)) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
                downloadedBytes += bytesRead;

                // Report progress every 100ms
                if (totalBytes > 0 && (DateTime.Now - lastProgressReport).TotalMilliseconds >= 100)
                {
                    var progress = (int)((downloadedBytes * 100) / totalBytes);
                    OnProgressChanged?.Invoke(progress);
                    OnStatusChanged?.Invoke($"Downloading cloudflared... {progress}%");
                    lastProgressReport = DateTime.Now;
                }
            }

            OnProgressChanged?.Invoke(100);
            OnStatusChanged?.Invoke("Download complete!");

            Debug.WriteLine($"cloudflared downloaded to: {destinationPath}");
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to download cloudflared: {ex.Message}");
            OnStatusChanged?.Invoke($"Download failed: {ex.Message}");
            return false;
        }
    }
}
