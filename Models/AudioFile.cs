// Models/AudioFile.cs
using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Id3BatchEditor.Infrastructure;

namespace Id3BatchEditor.Models;

public class AudioFile : ViewModelBase
{
    private string _filePath = string.Empty;
    public string FilePath
    {
        get => _filePath;
        set
        {
            if (_filePath == value) return;
            _filePath = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(FileName));
        }
    }

    public string FileName => Path.GetFileName(FilePath);

    private string? _title;
    public string? Title
    {
        get => _title;
        set { _title = value; OnPropertyChanged(); }
    }

    private string? _artist;
    public string? Artist
    {
        get => _artist;
        set { _artist = value; OnPropertyChanged(); }
    }

    private string? _album;
    public string? Album
    {
        get => _album;
        set { _album = value; OnPropertyChanged(); }
    }

    private uint _track;
    public uint Track
    {
        get => _track;
        set { _track = value; OnPropertyChanged(); }
    }

    private uint _discNumber;
    public uint DiscNumber
    {
        get => _discNumber;
        set { _discNumber = value; OnPropertyChanged(); }
    }

    private uint _year;
    public uint Year
    {
        get => _year;
        set { _year = value; OnPropertyChanged(); }
    }

    private string? _genre;
    public string? Genre
    {
        get => _genre;
        set { _genre = value; OnPropertyChanged(); }
    }

    private string? _error;
    public string? Error
    {
        get => _error;
        set { _error = value; OnPropertyChanged(); }
    }

    // Estado visual
    private string _status = "Pendiente";
    public string Status
    {
        get => _status;
        set { _status = value; OnPropertyChanged(); }
    }

    private Brush _statusColor = Brushes.Gray;
    public Brush StatusColor
    {
        get => _statusColor;
        set { _statusColor = value; OnPropertyChanged(); }
    }

    private string? _coverPath;
    public string? CoverPath
    {
        get => _coverPath;
        set { _coverPath = value; OnPropertyChanged(); }
    }

    // Portada recibida desde la API (base64 + mime)
    private BitmapSource? _apiCoverBitmapSource;

    private string? _apiCoverMimeType;
    public string? ApiCoverMimeType
    {
        get => _apiCoverMimeType;
        set { _apiCoverMimeType = value; OnPropertyChanged(); }
    }

    private string? _apiCoverBase64;
    public string? ApiCoverBase64
    {
        get => _apiCoverBase64;
        set
        {
            _apiCoverBase64 = value;
            _apiCoverBitmapSource = null;
            if (!string.IsNullOrEmpty(value))
            {
                try
                {
                    var bytes = Convert.FromBase64String(value);
                    using var ms = new MemoryStream(bytes);
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.StreamSource = ms;
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    bmp.Freeze();
                    _apiCoverBitmapSource = bmp;
                }
                catch { }
            }
            OnPropertyChanged();
            OnPropertyChanged(nameof(ApiCoverBitmapSource));
        }
    }

    public BitmapSource? ApiCoverBitmapSource => _apiCoverBitmapSource;
}
