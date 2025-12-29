using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace AutoShareQR.Models;

public class ShareSession : INotifyPropertyChanged
{
    private string _filePath = string.Empty;
    private string _fileName = string.Empty;
    private long _fileSize;
    private bool _isFolder;
    private string _token = string.Empty;
    private string _publicUrl = string.Empty;
    private DateTime _startTime;
    private DateTime _expiryTime;
    private int _downloadCount;
    private bool _isActive;
    private string _statusMessage = "Initializing...";

    public string FilePath
    {
        get => _filePath;
        set => SetField(ref _filePath, value);
    }

    public string FileName
    {
        get => _fileName;
        set => SetField(ref _fileName, value);
    }

    public long FileSize
    {
        get => _fileSize;
        set
        {
            if (SetField(ref _fileSize, value))
            {
                OnPropertyChanged(nameof(FileSizeFormatted));
            }
        }
    }

    public bool IsFolder
    {
        get => _isFolder;
        set => SetField(ref _isFolder, value);
    }

    public string Token
    {
        get => _token;
        set => SetField(ref _token, value);
    }

    public string PublicUrl
    {
        get => _publicUrl;
        set => SetField(ref _publicUrl, value);
    }

    public DateTime StartTime
    {
        get => _startTime;
        set => SetField(ref _startTime, value);
    }

    public DateTime ExpiryTime
    {
        get => _expiryTime;
        set => SetField(ref _expiryTime, value);
    }

    public int DownloadCount
    {
        get => _downloadCount;
        set => SetField(ref _downloadCount, value);
    }

    public bool IsActive
    {
        get => _isActive;
        set => SetField(ref _isActive, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetField(ref _statusMessage, value);
    }

    public TimeSpan TimeRemaining => ExpiryTime > DateTime.Now ? ExpiryTime - DateTime.Now : TimeSpan.Zero;

    public string FileSizeFormatted
    {
        get
        {
            string[] sizes = { "B", "KB", "MB", "GB", "TB" };
            double len = FileSize;
            int order = 0;
            while (len >= 1024 && order < sizes.Length - 1)
            {
                order++;
                len /= 1024;
            }
            return $"{len:0.##} {sizes[order]}";
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    public void NotifyTimeRemainingChanged()
    {
        OnPropertyChanged(nameof(TimeRemaining));
    }
}
