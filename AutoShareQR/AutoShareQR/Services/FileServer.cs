using System.IO.Compression;
using System.IO;
using System.Net;
using System.Text;
using System.Web;
using AutoShareQR.Models;

namespace AutoShareQR.Services;

public class FileServer : IDisposable
{
    private readonly HttpListener _listener;
    private readonly ShareSession _session;
    private readonly CancellationTokenSource _cts;
    private Task? _serverTask;
    private bool _disposed;
    private string? _tempZipPath;

    public int Port { get; }
    public event Action? OnDownloadStarted;
    public event Action? OnDownloadCompleted;

    public FileServer(ShareSession session, int port = 0)
    {
        _session = session;
        _cts = new CancellationTokenSource();

        // Find available port if not specified
        Port = port == 0 ? FindAvailablePort() : port;

        _listener = new HttpListener();
        _listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
    }

    private static int FindAvailablePort()
    {
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    public void Start()
    {
        _listener.Start();
        _serverTask = Task.Run(ListenAsync, _cts.Token);
    }

    private async Task ListenAsync()
    {
        while (!_cts.Token.IsCancellationRequested)
        {
            try
            {
                var context = await _listener.GetContextAsync();
                _ = Task.Run(() => HandleRequest(context));
            }
            catch (HttpListenerException) when (_cts.Token.IsCancellationRequested)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Server error: {ex.Message}");
            }
        }
    }

    private async Task HandleRequest(HttpListenerContext context)
    {
        var request = context.Request;
        var response = context.Response;

        try
        {
            // Add CORS headers for cloudflared tunnel
            response.Headers.Add("Access-Control-Allow-Origin", "*");
            response.Headers.Add("Access-Control-Allow-Methods", "GET, HEAD, OPTIONS");
            response.Headers.Add("Access-Control-Allow-Headers", "Content-Type");

            // Handle preflight
            if (request.HttpMethod == "OPTIONS")
            {
                response.StatusCode = 204;
                response.Close();
                return;
            }

            // Check if session has expired
            if (DateTime.Now > _session.ExpiryTime)
            {
                await SendErrorResponse(response, 410, "Link Expired", "This share link has expired after 24 hours.");
                return;
            }

            var path = request.Url?.AbsolutePath ?? "/";

            // Handle any path - cloudflared might strip the path
            if (path == "/" || path.StartsWith("/download") || path.Contains(_session.Token))
            {
                OnDownloadStarted?.Invoke();
                await ServeFile(response);
                OnDownloadCompleted?.Invoke();
            }
            else
            {
                // Accept any request as a download request for simplicity
                OnDownloadStarted?.Invoke();
                await ServeFile(response);
                OnDownloadCompleted?.Invoke();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Request handling error: {ex.Message}");
            try
            {
                await SendErrorResponse(response, 500, "Server Error", $"An error occurred: {ex.Message}");
            }
            catch { }
        }
        finally
        {
            try { response.Close(); } catch { }
        }
    }

    private async Task ServeFile(HttpListenerResponse response)
    {
        string fileName;
        Stream contentStream;
        long contentLength;

        if (_session.IsFolder)
        {
            // Create temp ZIP file for folder
            if (_tempZipPath == null || !File.Exists(_tempZipPath))
            {
                _tempZipPath = Path.Combine(Path.GetTempPath(), $"autoshareqr_{_session.Token}.zip");
                if (File.Exists(_tempZipPath))
                    File.Delete(_tempZipPath);
                ZipFile.CreateFromDirectory(_session.FilePath, _tempZipPath, CompressionLevel.Fastest, false);
            }

            fileName = $"{_session.FileName}.zip";
            var fileInfo = new FileInfo(_tempZipPath);
            contentStream = new FileStream(_tempZipPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            contentLength = fileInfo.Length;
            response.ContentType = "application/zip";
        }
        else
        {
            // Serve single file
            fileName = _session.FileName;
            var fileInfo = new FileInfo(_session.FilePath);
            contentStream = new FileStream(_session.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            contentLength = fileInfo.Length;
            response.ContentType = GetMimeType(fileName);
        }

        try
        {
            response.ContentLength64 = contentLength;
            // Encode filename for Content-Disposition header
            var encodedFileName = HttpUtility.UrlEncode(fileName);
            response.AddHeader("Content-Disposition", $"attachment; filename=\"{fileName}\"; filename*=UTF-8''{encodedFileName}");
            response.StatusCode = 200;

            await contentStream.CopyToAsync(response.OutputStream);
        }
        finally
        {
            await contentStream.DisposeAsync();
        }
    }

    private static async Task SendErrorResponse(HttpListenerResponse response, int statusCode, string title, string message)
    {
        response.StatusCode = statusCode;
        response.ContentType = "text/html; charset=utf-8";

        var html = $@"<!DOCTYPE html>
<html>
<head>
    <title>{title}</title>
    <style>
        body {{ font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif;
               display: flex; justify-content: center; align-items: center; height: 100vh;
               margin: 0; background: #f5f5f5; color: #333; }}
        .container {{ text-align: center; padding: 40px; background: white; border-radius: 8px; box-shadow: 0 2px 8px rgba(0,0,0,0.1); }}
        h1 {{ color: #c42b1c; margin-bottom: 10px; }}
        p {{ color: #666; }}
    </style>
</head>
<body>
    <div class='container'>
        <h1>{statusCode} - {title}</h1>
        <p>{message}</p>
    </div>
</body>
</html>";

        var bytes = Encoding.UTF8.GetBytes(html);
        response.ContentLength64 = bytes.Length;
        await response.OutputStream.WriteAsync(bytes);
    }

    private static string GetMimeType(string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext switch
        {
            ".txt" => "text/plain",
            ".html" or ".htm" => "text/html",
            ".css" => "text/css",
            ".js" => "application/javascript",
            ".json" => "application/json",
            ".xml" => "application/xml",
            ".pdf" => "application/pdf",
            ".zip" => "application/zip",
            ".gz" => "application/gzip",
            ".tar" => "application/x-tar",
            ".rar" => "application/vnd.rar",
            ".7z" => "application/x-7z-compressed",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xls" => "application/vnd.ms-excel",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ".ppt" => "application/vnd.ms-powerpoint",
            ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".svg" => "image/svg+xml",
            ".ico" => "image/x-icon",
            ".webp" => "image/webp",
            ".mp3" => "audio/mpeg",
            ".wav" => "audio/wav",
            ".mp4" => "video/mp4",
            ".webm" => "video/webm",
            ".avi" => "video/x-msvideo",
            ".mkv" => "video/x-matroska",
            ".exe" => "application/x-msdownload",
            ".msi" => "application/x-msi",
            _ => "application/octet-stream"
        };
    }

    public void Stop()
    {
        _cts.Cancel();
        _listener.Stop();
        CleanupTempFiles();
    }

    private void CleanupTempFiles()
    {
        if (_tempZipPath != null && File.Exists(_tempZipPath))
        {
            try { File.Delete(_tempZipPath); } catch { }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _cts.Cancel();
        _listener.Stop();
        _listener.Close();
        _cts.Dispose();
        CleanupTempFiles();

        GC.SuppressFinalize(this);
    }
}
