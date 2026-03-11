// ViewModels/MainViewModel.cs
using System;
using System.IO;
using System.Linq;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Diagnostics;
using Id3BatchEditor.Infrastructure;
using Id3BatchEditor.Models;

// 🔥 Alias para evitar conflicto entre System.IO.File y TagLib.File
using TagFile = TagLib.File;

namespace Id3BatchEditor.ViewModels;

public class MainViewModel : ViewModelBase
{
    private static readonly HttpClient _http = new()
    {
        BaseAddress = new Uri("http://localhost:3000")
    };

    // HttpClient sin BaseAddress para descargar portadas de URLs externas
    private static readonly HttpClient _coverHttp = new();

    private CancellationTokenSource? _operationCts;
    private volatile TaskCompletionSource<bool>? _pauseTcs;

    public ObservableCollection<AudioFile> Files { get; } = new();

    private bool _isFolderLoaded;
    public bool IsFolderLoaded
    {
        get => _isFolderLoaded;
        set
        {
            if (_isFolderLoaded == value)
                return;

            _isFolderLoaded = value;
            OnPropertyChanged();

            (GetTagsCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (SaveChangesCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    private bool _isLoading;
    public bool IsLoading
    {
        get => _isLoading;
        set
        {
            _isLoading = value;
            OnPropertyChanged();
            (PauseCommand  as RelayCommand)?.RaiseCanExecuteChanged();
            (ResumeCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    private bool _isPaused;
    public bool IsPaused
    {
        get => _isPaused;
        set
        {
            _isPaused = value;
            OnPropertyChanged();
        (PauseCommand  as RelayCommand)?.RaiseCanExecuteChanged();
            (ResumeCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (GetTagsForSelectionCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    private int _progress;
    public int Progress
    {
        get => _progress;
        set { _progress = value; OnPropertyChanged(); OnPropertyChanged(nameof(ProgressText)); }
    }

    public string ProgressText => $"{Progress}% completado";

    private string? _currentFolder;
    public string? CurrentFolder
    {
        get => _currentFolder;
        set { _currentFolder = value; OnPropertyChanged(); }
    }

    private string? _statusMessage;
    public string? StatusMessage
    {
        get => _statusMessage;
        set
        {
            _statusMessage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasStatusMessage));
            (CopyStatusMessageCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    public bool HasStatusMessage => !string.IsNullOrEmpty(_statusMessage);

    public ICommand LoadFolderCommand { get; }
    public ICommand GetTagsCommand { get; }
    public ICommand SaveChangesCommand { get; }
    public ICommand PauseCommand { get; }
    public ICommand ResumeCommand { get; }
    public ICommand CopyStatusMessageCommand { get; }
    public ICommand GetTagsForSelectionCommand { get; }
    public ICommand ClearCommand { get; }

    private readonly List<AudioFile> _selectedFiles = new();
    public void SetSelectedFiles(IEnumerable<AudioFile> files)
    {
        _selectedFiles.Clear();
        _selectedFiles.AddRange(files);
        (GetTagsForSelectionCommand as RelayCommand)?.RaiseCanExecuteChanged();
    }

    public MainViewModel()
    {
        LoadFolderCommand = new RelayCommand(LoadFolder);
        GetTagsCommand = new RelayCommand(async () => await GetTagsAsync(), () => IsFolderLoaded);
        SaveChangesCommand = new RelayCommand(async () => await SaveChangesAsync(), () => IsFolderLoaded);

        PauseCommand = new RelayCommand(() =>
        {
            _pauseTcs = new TaskCompletionSource<bool>();
            IsPaused = true;
        }, () => IsLoading && !IsPaused);

        ResumeCommand = new RelayCommand(() =>
        {
            var tcs = _pauseTcs;
            _pauseTcs = null;
            IsPaused = false;
            tcs?.TrySetResult(true);
        }, () => IsPaused);

        CopyStatusMessageCommand = new RelayCommand(() =>
        {
            if (!string.IsNullOrEmpty(StatusMessage))
                System.Windows.Clipboard.SetText(StatusMessage);
        }, () => HasStatusMessage);

        GetTagsForSelectionCommand = new RelayCommand(
            async () => await GetTagsAsync(_selectedFiles),
            () => _selectedFiles.Count > 0 && !IsLoading);

        ClearCommand = new RelayCommand(() =>
        {
            _operationCts?.Cancel();
            _selectedFiles.Clear();
            Files.Clear();
            IsFolderLoaded = false;
            Progress = 0;
            CurrentFolder = null;
            StatusMessage = null;
            (GetTagsForSelectionCommand as RelayCommand)?.RaiseCanExecuteChanged();
        });
    }

    private void LoadFolder()
    {
        using var dialog = new FolderBrowserDialog();

        if (dialog.ShowDialog() == DialogResult.OK)
        {
            CurrentFolder = dialog.SelectedPath;
            Files.Clear();

            var files = Directory
                .EnumerateFiles(dialog.SelectedPath, "*.*", SearchOption.TopDirectoryOnly)
                .Where(f => f.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)
                         || f.EndsWith(".flac", StringComparison.OrdinalIgnoreCase));

            foreach (var f in files)
            {
                var audio = new AudioFile
                {
                    FilePath = f,
                    Status = "Pendiente",
                    StatusColor = Brushes.Gray,
                    CoverPath = FindCoverFilePath(f)
                };

                try
                {
                    using var tagFile = TagFile.Create(f);
                    var tag = tagFile.Tag;
                    audio.Title = tag.Title;
                    audio.Artist = tag.FirstPerformer ?? tag.FirstAlbumArtist;
                    audio.Album = tag.Album;
                    audio.Track = tag.Track;
                    audio.DiscNumber = tag.Disc;
                    audio.Year = tag.Year;
                    audio.Genre = tag.FirstGenre;
                }
                catch { /* ignorar archivos corruptos */ }

                Files.Add(audio);
            }

            IsFolderLoaded = Files.Count > 0;
        }
    }

    private async Task GetTagsAsync(IEnumerable<AudioFile>? subset = null)
    {
        var filesToProcess = subset?.ToList() ?? Files.ToList();
        if (filesToProcess.Count == 0)
            return;

        _operationCts?.Cancel();
        _operationCts?.Dispose();
        _operationCts = new CancellationTokenSource();
        var ct = _operationCts.Token;

        IsLoading = true;
        Progress = 0;
        StatusMessage = null;

        var deserOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        deserOpts.Converters.Add(new NumberToStringConverter());
        var serOpts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        int total = filesToProcess.Count;
        int count = 0;
        int ok = 0, err = 0;

        try
        {
            foreach (var file in filesToProcess)
            {
                ct.ThrowIfCancellationRequested();

                // Saltar archivos que ya fueron enriquecidos exitosamente
                if (file.Status == "Tags cargados")
                {
                    count++;
                    Progress = (int)((count / (double)total) * 100);
                    ok++;
                    continue;
                }

                // Si está pausado, esperar hasta que se reanude (o se cancele)
                if (_pauseTcs is { } pauseTcs)
                    await pauseTcs.Task.WaitAsync(ct);

                var query   = BuildQuery(file);
                var reqBody = new { query, file = file.FilePath.Replace('\\', '/') };
                var json    = JsonSerializer.Serialize(reqBody, serOpts);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                Debug.WriteLine($"[Enrich] {file.FileName} query='{query}'");

                try
                {
                    var response     = await _http.PostAsync("/api/enrich", content, ct);
                    var responseJson = await response.Content.ReadAsStringAsync(ct);

                    if (!response.IsSuccessStatusCode)
                    {
                        file.Status     = $"Error {(int)response.StatusCode}";
                        file.StatusColor = Brushes.Red;
                        file.Error      = responseJson.Length > 200 ? responseJson[..200] : responseJson;
                        err++;
                    }
                    else
                    {
                        var enriched = JsonSerializer.Deserialize<ApiEnrichResponse>(responseJson, deserOpts);
                        if (enriched == null)
                        {
                            file.Status     = "Respuesta vacía";
                            file.StatusColor = Brushes.Orange;
                        }
                        else
                        {
                            ApplyEnrichedTags(file, enriched);

                            // Prioridad de portada: Spotify > Discogs > CoverArtArchive (MusicBrainz)
                            var coverUrl = GetBestCoverUrl(enriched) ?? enriched.Cover;
                            if (!string.IsNullOrEmpty(coverUrl))
                                await DownloadCoverAsync(file, coverUrl, ct);

                            file.Status     = "Tags cargados";
                            file.StatusColor = Brushes.LightGreen;
                            ok++;
                        }
                    }
                }
                catch (OperationCanceledException ex) when (ex.CancellationToken == ct)
                {
                    // Cancelación real del usuario → propagar para detener el loop
                    throw;
                }
                catch (OperationCanceledException)
                {
                    // Timeout de HttpClient u otra cancelación interna → solo marcar el archivo
                    file.Status     = "Timeout";
                    file.StatusColor = Brushes.Orange;
                    file.Error      = "Tiempo de espera agotado";
                    err++;
                }
                catch (Exception ex)
                {
                    file.Status     = "Error";
                    file.StatusColor = Brushes.Red;
                    file.Error      = ex.Message;
                    err++;
                    Debug.WriteLine($"[Enrich] Error en {file.FileName}: {ex.Message}");
                }

                count++;
                Progress = (int)((count / (double)total) * 100);
            }

            StatusMessage = $"Completado: {ok} OK · {err} con error";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Operación cancelada";
        }
        finally
        {
            // Liberar pausa si quedó activa (cancelación mientras estaba pausado)
            var pendingTcs = _pauseTcs;
            _pauseTcs = null;
            IsPaused = false;
            pendingTcs?.TrySetCanceled();

            IsLoading = false;
            _operationCts?.Dispose();
            _operationCts = null;
        }
    }

    /// Construye la query
    private static string BuildQuery(AudioFile file)
    {
        if (!string.IsNullOrWhiteSpace(file.Artist) && !string.IsNullOrWhiteSpace(file.Title))
            return $"{file.Artist.Trim()} {file.Title.Trim()}";

        // Parsear desde nombre de archivo: "Artista - Titulo.mp3" → "Artista Titulo"
        var name  = Path.GetFileNameWithoutExtension(file.FilePath);
        var parts = name.Split(new[] { " - " }, 2, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 ? $"{parts[0].Trim()} {parts[1].Trim()}" : name;
    }

    /// Convierte un JsonElement? (de cualquier forma) a ApiEnrichSource, o null si no es objeto
    private static ApiEnrichSource? ParseSourceElement(JsonElement? el)
    {
        if (el is null) return null;

        var val = el.Value;

        // Spotify y Discogs devuelven arrays → tomar el primer elemento
        if (val.ValueKind == JsonValueKind.Array)
        {
            var first = val.EnumerateArray().FirstOrDefault();
            if (first.ValueKind != JsonValueKind.Object) return null;
            val = first;
        }
        else if (val.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var obj = val;
        return new ApiEnrichSource
        {
            Title       = GetElStr(obj, "title"),
            Artist      = GetElStr(obj, "artist"),
            Album       = GetElStr(obj, "album"),
            Year        = GetElStr(obj, "year"),
            TrackNumber = GetElStr(obj, "trackNumber") ?? GetElStr(obj, "track_number"),
            DiscNumber  = GetElStr(obj, "discNumber")  ?? GetElStr(obj, "disc_number"),
            Genre       = GetElStr(obj, "genre"),
        };
    }

    private static string? GetElStr(JsonElement obj, string prop)
    {
        if (!obj.TryGetProperty(prop, out var el)) return null;
        return el.ValueKind switch
        {
            JsonValueKind.String => el.GetString(),
            JsonValueKind.Number => el.TryGetInt64(out var l)
                                        ? l.ToString()
                                        : el.GetDouble().ToString(System.Globalization.CultureInfo.InvariantCulture),
            JsonValueKind.True  => "true",
            JsonValueKind.False => "false",
            _                   => null
        };
    }

    /// Aplica los tags enriquecidos al AudioFile con prioridad: spotify > musicbrainz[0] > discogs > local
    private static void ApplyEnrichedTags(AudioFile file, ApiEnrichResponse enriched)
    {
        var sp    = ParseSourceElement(enriched.Spotify);
        var mb    = enriched.Musicbrainz?.FirstOrDefault();
        var dc    = ParseSourceElement(enriched.Discogs);
        var local = enriched.Local?.Tags;

        // Devuelve el primer valor no vacío de la lista de candidatos
        static string? Pick(params string?[] vals) =>
            vals.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

        var title  = Pick(sp?.Title,  mb?.Title,  dc?.Title,  local?.Title);
        var artist = Pick(sp?.Artist, mb?.Artist, dc?.Artist, local?.Artist);
        var album  = Pick(sp?.Album,  mb?.Album,  dc?.Album,  local?.Album);
        var year   = Pick(sp?.Year,   mb?.Year,   dc?.Year,   local?.Year);
        var track  = Pick(sp?.TrackNumber, mb?.TrackNumber, dc?.TrackNumber, local?.TrackNumber) ?? "1";
        var disc   = Pick(sp?.DiscNumber,  mb?.DiscNumber,  dc?.DiscNumber,  local?.DiscNumber)  ?? "1";
        var genre  = Pick(sp?.Genre,  dc?.Genre,  local?.Genre);

        // Solo sobrescribir campos que el archivo NO tenga ya
        if (string.IsNullOrWhiteSpace(file.Title)  && !string.IsNullOrWhiteSpace(title))  file.Title  = title;
        if (string.IsNullOrWhiteSpace(file.Artist) && !string.IsNullOrWhiteSpace(artist)) file.Artist = artist;
        if (string.IsNullOrWhiteSpace(file.Album)  && !string.IsNullOrWhiteSpace(album))  file.Album  = album;
        if (string.IsNullOrWhiteSpace(file.Genre))  file.Genre = !string.IsNullOrWhiteSpace(genre) ? genre : "Pop";
        if (file.Year       == 0 && uint.TryParse(year,  out var yr))  file.Year       = yr;
        if (file.Track      == 0) file.Track      = uint.TryParse(track, out var trk) ? trk : 1;
        if (file.DiscNumber == 0) file.DiscNumber = uint.TryParse(disc,  out var dsc) ? dsc : 1;
    }

    /// Devuelve la mejor URL de portada disponible: Spotify > Discogs (ambos devuelven arrays)
    private static string? GetBestCoverUrl(ApiEnrichResponse enriched)
    {
        var spCover = ExtractCoverFromJsonElement(enriched.Spotify);
        if (!string.IsNullOrEmpty(spCover)) return spCover;

        var dcCover = ExtractCoverFromJsonElement(enriched.Discogs);
        if (!string.IsNullOrEmpty(dcCover)) return dcCover;

        return null;
    }

    /// Extrae el campo "cover" del primer elemento de un JsonElement array u objeto
    private static string? ExtractCoverFromJsonElement(JsonElement? el)
    {
        if (el is null) return null;
        var val = el.Value;
        if (val.ValueKind == JsonValueKind.Array)
        {
            var first = val.EnumerateArray().FirstOrDefault();
            return first.ValueKind == JsonValueKind.Object ? GetElStr(first, "cover") : null;
        }
        return val.ValueKind == JsonValueKind.Object ? GetElStr(val, "cover") : null;
    }

    /// Descarga una portada desde una URL y la guarda en el AudioFile como base64
    private static async Task DownloadCoverAsync(AudioFile file, string url, CancellationToken ct)
    {
        try
        {
            var response = await _coverHttp.GetAsync(url, ct);
            if (response.IsSuccessStatusCode)
            {
                var bytes    = await response.Content.ReadAsByteArrayAsync(ct);
                var mimeType = response.Content.Headers.ContentType?.MediaType ?? "image/jpeg";
                file.ApiCoverBase64   = Convert.ToBase64String(bytes);
                file.ApiCoverMimeType = mimeType;
            }
        }
        catch { /* ignorar errores de descarga de portada */ }
    }

    private async Task SaveChangesAsync()
    {
        if (!IsFolderLoaded || Files.Count == 0)
            return;

        _operationCts?.Cancel();
        _operationCts?.Dispose();
        _operationCts = new CancellationTokenSource();
        var ct = _operationCts.Token;

        IsLoading = true;
        Progress = 0;

        try
        {
            int total = Files.Count;
            int count = 0;
            var notFound = new List<string>();

            foreach (var f in Files)
            {
                ct.ThrowIfCancellationRequested();

                try
                {
                    if (string.IsNullOrEmpty(f.FilePath) || !System.IO.File.Exists(f.FilePath))
                    {
                        f.Status = "Archivo no encontrado";
                        f.StatusColor = Brushes.Orange;
                        f.Error = "El archivo no existe en disco";
                        notFound.Add(f.FileName);
                    }
                    else
                    {
                        // 🔥 Aquí estaba el conflicto: ahora usamos TagFile.Create
                        using var tagFile = TagFile.Create(f.FilePath);
                        var tag = tagFile.Tag;

                        if (!string.IsNullOrWhiteSpace(f.Title))
                            tag.Title = f.Title;

                        if (!string.IsNullOrWhiteSpace(f.Artist))
                        {
                            tag.Performers   = new[] { f.Artist };
                            tag.AlbumArtists = new[] { f.Artist };
                        }

                        if (!string.IsNullOrWhiteSpace(f.Album))
                            tag.Album = f.Album;

                        if (f.Track > 0)
                            tag.Track = f.Track;

                        if (f.DiscNumber > 0)
                            tag.Disc = f.DiscNumber;

                        if (f.Year > 0)
                            tag.Year = f.Year;

                        if (!string.IsNullOrWhiteSpace(f.Genre))
                            tag.Genres = new[] { f.Genre };

                        // Usar portada de la API si está disponible; si no, buscar archivo local
                        if (!string.IsNullOrEmpty(f.ApiCoverBase64))
                        {
                            try
                            {
                                var bytes = Convert.FromBase64String(f.ApiCoverBase64);
                                var pic = new TagLib.Picture(new TagLib.ByteVector(bytes))
                                {
                                    Type        = TagLib.PictureType.FrontCover,
                                    Description = "Cover",
                                    MimeType    = f.ApiCoverMimeType ?? "image/jpeg"
                                };
                                tag.Pictures = new TagLib.IPicture[] { pic };
                            }
                            catch { /* ignorar error en portada API */ }
                        }
                        else
                        {
                            var coverPath = FindCoverFilePath(f.FilePath);
                            if (!string.IsNullOrEmpty(coverPath) && System.IO.File.Exists(coverPath))
                            {
                                var bytes = System.IO.File.ReadAllBytes(coverPath);
                                var pic = new TagLib.Picture(new TagLib.ByteVector(bytes))
                                {
                                    Type        = TagLib.PictureType.FrontCover,
                                    Description = "Cover",
                                    MimeType    = GetMediaTypeFromExtension(Path.GetExtension(coverPath))
                                };
                                tag.Pictures = new TagLib.IPicture[] { pic };
                            }
                        }

                        tagFile.Save();

                        f.Status = "Guardado";
                        f.StatusColor = Brushes.LightGreen;
                        f.Error = null;
                    }
                }
                catch (OperationCanceledException)
                {
                    f.Status = "Operación cancelada";
                    f.StatusColor = Brushes.Orange;
                }
                catch (Exception ex)
                {
                    f.Status = "Error al guardar";
                    f.StatusColor = Brushes.Red;
                    f.Error = ex.Message;
                    Debug.WriteLine($"[SaveChanges] Error saving {f.FilePath}: {ex}");
                }

                count++;
                Progress = (int)((count / (double)total) * 100);

                await Task.Delay(20, ct);
            }

            if (notFound.Count > 0)
                StatusMessage = $"Archivos no encontrados en disco ({notFound.Count}): {string.Join(", ", notFound)}";
        }
        catch (OperationCanceledException)
        {
            Debug.WriteLine("[SaveChanges] Operation cancelled.");
        }
        finally
        {
            IsLoading = false;
            _operationCts?.Dispose();
            _operationCts = null;
        }
    }

    private static string? FindCoverFilePath(string audioFilePath)
    {
        if (string.IsNullOrEmpty(audioFilePath))
            return null;

        var dir = Path.GetDirectoryName(audioFilePath);
        if (string.IsNullOrEmpty(dir))
            return null;

        var candidates = new[] { "cover.jpg", "cover.png", "folder.jpg", "album.jpg", "front.jpg" };
        foreach (var c in candidates)
        {
            var p = Path.Combine(dir, c);
            if (System.IO.File.Exists(p))
                return p;
        }

        return null;
    }

    private static string GetMediaTypeFromExtension(string? ext)
    {
        if (string.IsNullOrEmpty(ext))
            return "application/octet-stream";

        ext = ext.ToLowerInvariant();
        return ext switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            _ => "application/octet-stream"
        };
    }

    private void MarkAllFilesAsError(string message)
    {
        foreach (var file in Files)
        {
            file.Status = message;
            file.StatusColor = Brushes.Red;
        }
    }

    // ---- Clases para /api/enrich ----
    // Request: { "query": "Artista Titulo", "file": "D:/ruta/archivo.mp3" }
    // Response: { "local": {...}, "spotify": {...}|null, "musicbrainz": [{...}]|null, "discogs": {...}|null, "cover": "url"|null }

    private class ApiEnrichResponse
    {
        public ApiEnrichLocal?          Local       { get; set; }
        // Spotify y Discogs usan JsonElement para tolerar cualquier estructura que devuelva la API
        public JsonElement?             Spotify     { get; set; }
        public List<ApiEnrichMbResult>? Musicbrainz { get; set; }
        public JsonElement?             Discogs     { get; set; }
        public string?                  Cover       { get; set; }  // URL de portada
    }

    private class ApiEnrichLocal
    {
        public string?          File  { get; set; }
        public ApiEnrichSource? Tags  { get; set; }
        public string?          Cover { get; set; }
    }

    private class ApiEnrichSource
    {
        public string? Title       { get; set; }
        public string? Artist      { get; set; }
        public string? Album       { get; set; }
        public string? Year        { get; set; }
        public string? TrackNumber { get; set; }
        public string? DiscNumber  { get; set; }
        public string? Genre       { get; set; }
    }

    private class ApiEnrichMbResult
    {
        public string? Source      { get; set; }
        public string? Title       { get; set; }
        public string? Artist      { get; set; }
        public string? Album       { get; set; }
        public string? Year        { get; set; }
        public string? Mbid        { get; set; }
        public string? TrackNumber { get; set; }
        public string? DiscNumber  { get; set; }
    }

    private class NumberToStringConverter : System.Text.Json.Serialization.JsonConverter<string?>
    {
        public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            // Para objetos y arrays: avanzar el reader para no dejarlo en posición inválida
            if (reader.TokenType == JsonTokenType.StartObject ||
                reader.TokenType == JsonTokenType.StartArray)
            {
                reader.Skip();
                return null;
            }

            return reader.TokenType switch
            {
                JsonTokenType.String => reader.GetString(),
                JsonTokenType.Number => reader.TryGetInt64(out long l)
                                            ? l.ToString()
                                            : reader.GetDouble().ToString(System.Globalization.CultureInfo.InvariantCulture),
                JsonTokenType.True  => "true",
                JsonTokenType.False => "false",
                _                   => null
            };
        }

        public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
        {
            if (value is null)
                writer.WriteNullValue();
            else
                writer.WriteStringValue(value);
        }
    }

    private static bool TryMatchTagToFile(string? tagPath, string? filePath)
    {
        if (string.IsNullOrEmpty(tagPath) || string.IsNullOrEmpty(filePath))
            return false;

        try
        {
            var normalizedTag = Path.GetFullPath(tagPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var normalizedFile = Path.GetFullPath(filePath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (string.Equals(normalizedTag, normalizedFile, StringComparison.OrdinalIgnoreCase))
                return true;

            if (string.Equals(Path.GetFileName(normalizedTag), Path.GetFileName(normalizedFile), StringComparison.OrdinalIgnoreCase))
                return true;

            if (normalizedFile.EndsWith(normalizedTag, StringComparison.OrdinalIgnoreCase) ||
                normalizedTag.EndsWith(normalizedFile, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        catch
        {
            if (string.Equals(tagPath, filePath, StringComparison.OrdinalIgnoreCase))
                return true;

            if (string.Equals(Path.GetFileName(tagPath), Path.GetFileName(filePath), StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
