using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Collections.Specialized;

namespace PatreonArchiver.ViewModels;

public partial class FlipViewImageItem : ObservableObject
{
    [ObservableProperty]
    public partial BitmapImage? Bitmap { get; set; }

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    public string FilePath { get; set; } = "";
    public int Index { get; set; }
}

public enum ImageSortMode
{
    FileName = 0,
    DownloadTime = 1,
    PostTime = 2
}

public enum ImageSortDirection
{
    Ascending = 0,
    Descending = 1
}

public partial class ImageBrowserViewModel : ObservableObject
{
    private static readonly HashSet<string> ImageExts = new(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp", ".tiff" };

    private readonly DispatcherTimer _slideshowTimer;
    private readonly Random _rng = new();
    private readonly Dictionary<int, byte[]> _bytesCache = new();
    private CancellationTokenSource? _bufferCts;
    private const int CacheRadius = 3;
    private List<BrowseImage> _allImages = [];

    public ImageBrowserViewModel()
    {
        _slideshowTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _slideshowTimer.Tick += SlideshowTimer_Tick;
        Folders.CollectionChanged += CollectionStateChanged;
        Images.CollectionChanged += CollectionStateChanged;
    }

    [ObservableProperty]
    public partial string RootPath { get; set; } = "";

    [ObservableProperty]
    public partial string CurrentFolderName { get; set; } = "Downloads";

    [ObservableProperty]
    public partial string CurrentFolderPath { get; set; } = "";

    [ObservableProperty]
    public partial bool ShowingFolders { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowingGrid { get; set; }

    [ObservableProperty]
    public partial bool ShowingViewer { get; set; }

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial ImageSortMode SortMode { get; set; } = ImageSortMode.FileName;

    [ObservableProperty]
    public partial ImageSortDirection SortDirection { get; set; } = ImageSortDirection.Ascending;

    [ObservableProperty]
    public partial int ViewerIndex { get; set; }

    [ObservableProperty]
    public partial string ViewerPositionText { get; set; } = "";

    [ObservableProperty]
    public partial string ViewerFileName { get; set; } = "";

    [ObservableProperty]
    public partial bool IsViewerUiVisible { get; set; } = true;

    public string? CurrentImagePath =>
        ViewerIndex >= 0 && ViewerIndex < _allImages.Count
            ? _allImages[ViewerIndex].FilePath
            : null;

    [ObservableProperty]
    public partial bool IsSlideshowPlaying { get; set; }

    [ObservableProperty]
    public partial int SlideshowIntervalSeconds { get; set; } = 3;

    [ObservableProperty]
    public partial bool SlideshowRandom { get; set; }

    public ObservableCollection<BrowseFolder> Folders { get; } = [];
    public ObservableCollection<BrowseImage> Images { get; } = [];
    public ObservableCollection<FlipViewImageItem> FlipViewImages { get; } = [];

    public bool ShowEmptyFoldersState => ShowingFolders && !IsLoading && Folders.Count == 0;
    public bool ShowEmptyImagesState => ShowingGrid && !IsLoading && Images.Count == 0;

    public async Task OpenAsync(string rootPath)
    {
        RootPath = rootPath;
        StopSlideshow();
        ClearImageCaches();
        ShowingViewer = false;
        ShowingGrid = false;
        ShowingFolders = true;
        await LoadFoldersAsync(rootPath);
    }

    public void SuspendInteractiveState()
    {
        StopSlideshow();
        IsViewerUiVisible = true;
    }

    private async Task LoadFoldersAsync(string path)
    {
        Folders.Clear();
        CurrentFolderName = Path.GetFileName(path);
        if (string.IsNullOrEmpty(CurrentFolderName))
            CurrentFolderName = path;
        CurrentFolderPath = path;

        if (!Directory.Exists(path))
            return;

        IsLoading = true;
        try
        {
            var folders = await Task.Run(() =>
            {
                var result = new List<BrowseFolder>();
                foreach (var dir in Directory.GetDirectories(path).OrderBy(d => d))
                {
                    var images = GetAllImages(dir);
                    if (images.Count == 0)
                        continue;

                    result.Add(new BrowseFolder
                    {
                        Name = Path.GetFileName(dir) ?? dir,
                        FolderPath = dir,
                        ImageCount = images.Count,
                        CoverImagePath = images.FirstOrDefault()
                    });
                }

                return result;
            });

            foreach (var folder in folders)
                Folders.Add(folder);
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task NavigateToFolderAsync(BrowseFolder folder)
    {
        IsLoading = true;
        try
        {
            _allImages = await Task.Run(() => BuildBrowseImages(GetAllImages(folder.FolderPath), folder.FolderPath));
            ClearImageCaches();
            ApplySortAndRefreshImages();

            CurrentFolderName = folder.Name;
            CurrentFolderPath = folder.FolderPath;
            ShowingFolders = false;
            ShowingGrid = true;
        }
        finally
        {
            IsLoading = false;
        }
    }

    public bool GoBack()
    {
        if (ShowingViewer)
        {
            CloseViewer();
            return true;
        }

        if (ShowingGrid)
        {
            ShowingGrid = false;
            ShowingFolders = true;
            CurrentFolderName = Path.GetFileName(RootPath) ?? "Downloads";
            CurrentFolderPath = RootPath;
            RaiseCollectionStateProperties();
            return true;
        }

        return false;
    }

    public void OpenImage(int index)
    {
        if (index < 0 || index >= _allImages.Count)
            return;

        ViewerIndex = index;
        UpdateViewerInfo(index);
        ShowingViewer = true;
        _ = EnsureImageLoadedAsync(index);
        _ = PreBufferAroundAsync(index);
    }

    public void OnFlipViewIndexChanged(int newIndex)
    {
        if (newIndex < 0 || newIndex >= _allImages.Count)
            return;

        ViewerIndex = newIndex;
        UpdateViewerInfo(newIndex);
        _ = EnsureImageLoadedAsync(newIndex);
        _ = PreBufferAroundAsync(newIndex);
    }

    private void UpdateViewerInfo(int index)
    {
        ViewerPositionText = $"{index + 1} / {_allImages.Count}";
        ViewerFileName = _allImages[index].FileName;
        OnPropertyChanged(nameof(CurrentImagePath));
    }

    public void NextImage()
    {
        if (_allImages.Count == 0)
            return;

        ViewerIndex = (ViewerIndex + 1) % _allImages.Count;
    }

    public void PrevImage()
    {
        if (_allImages.Count == 0)
            return;

        ViewerIndex = (ViewerIndex - 1 + _allImages.Count) % _allImages.Count;
    }

    public void CloseViewer()
    {
        StopSlideshow();
        ShowingViewer = false;
        IsViewerUiVisible = true;
    }

    private async Task EnsureImageLoadedAsync(int index)
    {
        if (index < 0 || index >= FlipViewImages.Count)
            return;

        var item = FlipViewImages[index];
        if (item.Bitmap != null)
            return;

        item.IsLoading = true;
        try
        {
            var bmp = await LoadBitmapAsync(index);
            if (bmp != null)
                item.Bitmap = bmp;
        }
        finally
        {
            item.IsLoading = false;
        }
    }

    private async Task<BitmapImage?> LoadBitmapAsync(int index)
    {
        try
        {
            if (!_bytesCache.TryGetValue(index, out var bytes))
            {
                var path = _allImages[index].FilePath;
                bytes = await Task.Run(() => File.ReadAllBytes(path));
                _bytesCache[index] = bytes;
            }

            var bmp = new BitmapImage
            {
                DecodePixelHeight = 2000
            };

            using var ms = new MemoryStream(bytes);
            using var stream = ms.AsRandomAccessStream();
            await bmp.SetSourceAsync(stream);
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    private async Task PreBufferAroundAsync(int center)
    {
        if (_allImages.Count == 0)
            return;

        _bufferCts?.Cancel();
        var cts = new CancellationTokenSource();
        _bufferCts = cts;

        try
        {
            var indices = new List<int>();
            for (int i = 1; i <= CacheRadius; i++)
            {
                indices.Add((center + i) % _allImages.Count);
                indices.Add((center - i + _allImages.Count) % _allImages.Count);
            }

            var unique = indices.Distinct().ToList();

            var toRead = unique
                .Where(i => !_bytesCache.ContainsKey(i) && (i >= FlipViewImages.Count || FlipViewImages[i].Bitmap == null))
                .ToList();

            if (toRead.Count > 0)
            {
                var readTasks = toRead.Select(i => Task.Run(() =>
                {
                    cts.Token.ThrowIfCancellationRequested();
                    return (i, bytes: File.ReadAllBytes(_allImages[i].FilePath));
                }, cts.Token)).ToList();

                foreach (var task in readTasks)
                {
                    cts.Token.ThrowIfCancellationRequested();
                    var (idx, bytes) = await task;
                    _bytesCache[idx] = bytes;
                }
            }

            foreach (var idx in unique)
            {
                cts.Token.ThrowIfCancellationRequested();
                if (idx < FlipViewImages.Count && FlipViewImages[idx].Bitmap == null)
                    await EnsureImageLoadedAsync(idx);
            }

            EvictDistantCache(center);
        }
        catch (OperationCanceledException)
        {
            // Ignore cancellation when switching images quickly.
        }
    }

    private void EvictDistantCache(int center)
    {
        if (_allImages.Count == 0)
            return;

        var threshold = CacheRadius * 2;
        for (int i = 0; i < FlipViewImages.Count; i++)
        {
            var delta = Math.Abs(i - center);
            var distance = Math.Min(delta, _allImages.Count - delta);
            if (distance > threshold && FlipViewImages[i].Bitmap != null)
            {
                FlipViewImages[i].Bitmap = null;
                _bytesCache.Remove(i);
            }
        }

        var bytesOnly = _bytesCache.Keys
            .Where(k =>
            {
                var delta = Math.Abs(k - center);
                return Math.Min(delta, _allImages.Count - delta) > threshold;
            })
            .ToList();

        foreach (var key in bytesOnly)
            _bytesCache.Remove(key);
    }

    private void ClearImageCaches()
    {
        _bufferCts?.Cancel();
        _bytesCache.Clear();
    }

    public void ToggleSlideshow()
    {
        if (IsSlideshowPlaying)
            StopSlideshow();
        else
            StartSlideshow();
    }

    private void StartSlideshow()
    {
        if (!ShowingViewer && _allImages.Count > 0)
            OpenImage(0);

        _slideshowTimer.Interval = TimeSpan.FromSeconds(Math.Max(1, SlideshowIntervalSeconds));
        _slideshowTimer.Start();
        IsSlideshowPlaying = true;
    }

    private void StopSlideshow()
    {
        _slideshowTimer.Stop();
        IsSlideshowPlaying = false;
    }

    private void SlideshowTimer_Tick(object? sender, object e)
    {
        if (SlideshowRandom && _allImages.Count > 1)
        {
            int next;
            do
            {
                next = _rng.Next(_allImages.Count);
            }
            while (next == ViewerIndex);

            ViewerIndex = next;
            OnFlipViewIndexChanged(next);
        }
        else
        {
            NextImage();
        }
    }

    partial void OnSlideshowIntervalSecondsChanged(int value)
    {
        if (IsSlideshowPlaying)
            _slideshowTimer.Interval = TimeSpan.FromSeconds(Math.Max(1, value));
    }

    partial void OnSortModeChanged(ImageSortMode value)
    {
        if (_allImages.Count == 0)
            return;

        ApplySortAndRefreshImages();
    }

    partial void OnSortDirectionChanged(ImageSortDirection value)
    {
        if (_allImages.Count == 0)
            return;

        ApplySortAndRefreshImages();
    }

    partial void OnShowingFoldersChanged(bool value) => RaiseCollectionStateProperties();

    partial void OnShowingGridChanged(bool value) => RaiseCollectionStateProperties();

    partial void OnIsLoadingChanged(bool value) => RaiseCollectionStateProperties();

    private static List<string> GetAllImages(string folderPath)
    {
        try
        {
            return Directory.GetFiles(folderPath, "*.*", SearchOption.AllDirectories)
                .Where(f => ImageExts.Contains(Path.GetExtension(f)))
                .OrderBy(f => f)
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    private static List<BrowseImage> BuildBrowseImages(IReadOnlyCollection<string> imagePaths, string folderRootPath)
    {
        var images = new List<BrowseImage>(imagePaths.Count);
        foreach (var path in imagePaths)
        {
            images.Add(new BrowseImage
            {
                FilePath = path,
                FileName = Path.GetFileName(path),
                DownloadedAt = GetDownloadedTime(path),
                PostTime = GetPostTime(path, folderRootPath)
            });
        }

        return images;
    }

    private void ApplySortAndRefreshImages()
    {
        if (_allImages.Count == 0)
        {
            Images.Clear();
            FlipViewImages.Clear();
            OnPropertyChanged(nameof(CurrentImagePath));
            return;
        }

        // Cache keys are index-based, so any reordering must invalidate cached bytes/bitmaps.
        ClearImageCaches();
        var currentPath = CurrentImagePath;
        _allImages = SortImageEntries(_allImages, SortMode, SortDirection).ToList();

        Images.Clear();
        foreach (var image in _allImages)
            Images.Add(image);

        FlipViewImages.Clear();
        for (int i = 0; i < _allImages.Count; i++)
        {
            FlipViewImages.Add(new FlipViewImageItem
            {
                FilePath = _allImages[i].FilePath,
                Index = i
            });
        }

        if (ShowingViewer)
        {
            var newIndex = string.IsNullOrEmpty(currentPath)
                ? 0
                : _allImages.FindIndex(i => i.FilePath.Equals(currentPath, StringComparison.OrdinalIgnoreCase));

            if (newIndex < 0)
                newIndex = Math.Clamp(ViewerIndex, 0, _allImages.Count - 1);

            ViewerIndex = newIndex;
            UpdateViewerInfo(newIndex);
        }
        else
        {
            OnPropertyChanged(nameof(CurrentImagePath));
        }
    }

    private static IEnumerable<BrowseImage> SortImageEntries(
        IEnumerable<BrowseImage> images,
        ImageSortMode sortMode,
        ImageSortDirection sortDirection)
    {
        var ascending = sortMode switch
        {
            ImageSortMode.DownloadTime => images
                .OrderBy(i => i.DownloadedAt)
                .ThenBy(i => i.FileName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(i => i.FilePath, StringComparer.OrdinalIgnoreCase),
            ImageSortMode.PostTime => images
                .OrderBy(i => i.PostTime)
                .ThenBy(i => i.FileName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(i => i.FilePath, StringComparer.OrdinalIgnoreCase),
            _ => images
                .OrderBy(i => i.FileName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(i => i.FilePath, StringComparer.OrdinalIgnoreCase),
        };

        return sortDirection == ImageSortDirection.Descending
            ? ascending.Reverse()
            : ascending;
    }

    private static DateTimeOffset GetDownloadedTime(string filePath)
    {
        try
        {
            var info = new FileInfo(filePath);
            if (info.CreationTimeUtc > DateTime.MinValue)
                return new DateTimeOffset(info.CreationTimeUtc);
            if (info.LastWriteTimeUtc > DateTime.MinValue)
                return new DateTimeOffset(info.LastWriteTimeUtc);
        }
        catch
        {
            // Ignore metadata failures.
        }

        return DateTimeOffset.MinValue;
    }

    private static DateTimeOffset GetPostTime(string filePath, string folderRootPath)
    {
        try
        {
            var folderPath = ResolvePostFolderPath(filePath, folderRootPath);
            if (string.IsNullOrEmpty(folderPath))
                return DateTimeOffset.MinValue;

            var folderName = Path.GetFileName(folderPath);
            if (TryParseDateFromFolderName(folderName, out var parsed))
                return parsed;

            var dirInfo = new DirectoryInfo(folderPath);
            if (dirInfo.CreationTimeUtc > DateTime.MinValue)
                return new DateTimeOffset(dirInfo.CreationTimeUtc);
            if (dirInfo.LastWriteTimeUtc > DateTime.MinValue)
                return new DateTimeOffset(dirInfo.LastWriteTimeUtc);
        }
        catch
        {
            // Ignore metadata failures.
        }

        return DateTimeOffset.MinValue;
    }

    private static string? ResolvePostFolderPath(string filePath, string folderRootPath)
    {
        var directFolder = Path.GetDirectoryName(filePath);
        if (string.IsNullOrWhiteSpace(folderRootPath))
            return directFolder;

        try
        {
            var relative = Path.GetRelativePath(folderRootPath, filePath);
            if (relative.StartsWith("..", StringComparison.Ordinal))
                return directFolder;

            var segments = relative.Split(
                [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                StringSplitOptions.RemoveEmptyEntries);

            // Expected layout under creator folder: <post folder>/<optional subfolders>/<file>
            if (segments.Length >= 2)
            {
                var topFolder = Path.Combine(folderRootPath, segments[0]);
                if (Directory.Exists(topFolder))
                    return topFolder;
            }
        }
        catch
        {
            // Fall back to the immediate parent folder.
        }

        return directFolder;
    }

    private static bool TryParseDateFromFolderName(string folderName, out DateTimeOffset result)
    {
        result = default;

        if (DateTimeOffset.TryParse(folderName, out result))
            return true;

        var tokens = folderName.Split([' ', '_', '-', '.'], StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i + 2 < tokens.Length; i++)
        {
            var candidate = $"{tokens[i]}-{tokens[i + 1]}-{tokens[i + 2]}";
            if (DateTimeOffset.TryParse(candidate, out result))
                return true;
        }

        return false;
    }

    private void CollectionStateChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RaiseCollectionStateProperties();
    }

    private void RaiseCollectionStateProperties()
    {
        OnPropertyChanged(nameof(ShowEmptyFoldersState));
        OnPropertyChanged(nameof(ShowEmptyImagesState));
    }
}

public class BrowseFolder
{
    public string Name { get; set; } = "";
    public string FolderPath { get; set; } = "";
    public int ImageCount { get; set; }
    public string ImageCountText => $"{ImageCount} images";
    public string? CoverImagePath { get; set; }
}

public class BrowseImage
{
    public string FilePath { get; set; } = "";
    public string FileName { get; set; } = "";
    public DateTimeOffset DownloadedAt { get; set; }
    public DateTimeOffset PostTime { get; set; }
}
