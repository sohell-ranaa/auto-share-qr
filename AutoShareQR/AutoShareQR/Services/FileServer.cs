using System.IO.Compression;
using System.Net;
using System.Text;
using AutoShareQR.Models;

namespace AutoShareQR.Services;

public class FileServer : IDisposable
{
    private readonly HttpListener _listener;
    private readonly ShareSession _session;
    private readonly CancellationTokenSource _cts;
    private Task? _serverTask;
    private bool _disposed;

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
        _listener.Prefixes.Add($"http://localhost:{Port}/");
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
            // Check if session has expired
            if (DateTime.Now > _session.ExpiryTime)
            {
                await SendErrorResponse(response, 410, "Link Expired", "This share link has expired after 24 hours.");
                return;
            }

            var path = request.Url?.AbsolutePath ?? "/";

            // Handle download request
            if (path.StartsWith($"/download/{_session.Token}") || path == "/download" || path == "/")
            {
                OnDownloadStarted?.Invoke();
                await ServeFile(response);
                OnDownloadCompleted?.Invoke();
                _session.DownloadCount++;
            }
            else
            {
                await SendErrorResponse(response, 404, "Not Found", "The requested resource was not found.");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Request handling error: {ex.Message}");
            try
            {
                await SendErrorResponse(response, 500, "Server Error", "An error occurred while processing your request.");
            }
            catch { }
        }
        finally
        {
            response.Close();
        }
    }

    private async Task ServeFile(HttpListenerResponse response)
    {
        string fileName;
        Stream contentStream;
        long contentLength;

        if (_session.IsFolder)
        {
            // Serve folder as ZIP
            fileName = $"{_session.FileName}.zip";
            var zipStream = new MemoryStream();
            ZipFile.CreateFromDirectory(_session.FilePath, zipStream, CompressionLevel.Fastest, false);
            zipStream.Position = 0;
            contentStream = zipStream;
            contentLength = zipStream.Length;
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
            response.AddHeader("Content-Disposition", $"attachment; filename=\"{fileName}\"");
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
               margin: 0; background: #1a1a2e; color: #eee; }}
        .container {{ text-align: center; padding: 40px; }}
        h1 {{ color: #e94560; margin-bottom: 10px; }}
        p {{ color: #aaa; }}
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
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _cts.Cancel();
        _listener.Stop();
        _listener.Close();
        _cts.Dispose();

        GC.SuppressFinalize(this);
    }
}
