using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using PatreonArchiver.Models;
using PatreonArchiver.Services;
using L = PatreonArchiver.Services.LocalizationService;

namespace PatreonArchiver.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly DispatcherQueue _dispatcher;
    private readonly DispatcherTimer _progressTimer;
    private readonly Stopwatch _downloadStopwatch = new();
    private long _lastTickBytes;
    private long _lastTickSpeed; // bytes/sec, smoothed

    public MainViewModel()
    {
        _dispatcher = DispatcherQueue.GetForCurrentThread();

        App.Settings.Load();
        App.DownloadMgr.MaxConcurrency = App.Settings.MaxConcurrency;

        // Refresh fields from loaded settings (field initializers run before Load())
        DownloadPath = App.Settings.DownloadBasePath;
        MaxConcurrency = App.Settings.MaxConcurrency;
        IncludeImages = App.Settings.IncludeImages;
        IncludeVideos = App.Settings.IncludeVideos;
        IncludeAudio = App.Settings.IncludeAudio;
        IncludeAttachments = App.Settings.IncludeAttachments;
        MegaEmail = App.Settings.MegaEmail;
        MegaPassword = App.Settings.MegaPassword;
        DropboxCookies = App.Settings.DropboxCookies;
        DeselectCoverPhoto = App.Settings.DeselectCoverPhoto;
        ProxyMode = SettingsService.NormalizeProxyMode(App.Settings.ProxyMode);
        ProxyServer = App.Settings.ProxyServer;
        ProxyUsername = App.Settings.ProxyUsername;
        ProxyPassword = App.Settings.ProxyPassword;
        ProxyBypassLocal = App.Settings.ProxyBypassLocal;

        DownloadItems.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsDownloadListEmpty));

        App.DownloadMgr.ItemStatusChanged += item =>
        {
            _dispatcher.TryEnqueue(() =>
            {
                // Properties were set on background thread; now fire PropertyChanged on UI thread
                item.NotifyAllChanged();
            });
        };

        // Timer that updates overall progress / speed every second while downloading
        _progressTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _progressTimer.Tick += ProgressTimer_Tick;

        // Restore previous session (login + creators) asynchronously
        _ = RestoreSessionAsync();
    }

    /// <summary>
    /// Restores saved Patreon cookies and creator list from settings on startup.
    /// </summary>
    private async Task RestoreSessionAsync()
    {
        try
        {
            App.Log.Log("Auth", "Starting session restore from local settings.");

            // Restore creators
            if (App.Settings.SavedCreators is { Count: > 0 } saved)
            {
                foreach (var c in saved)
                    Creators.Add(c);
                App.Log.Log("Auth", $"Restored {saved.Count} creator(s) from session cache.");
            }

            // Restore selected creator (triggers OnSelectedCreatorChanged → loads cached items)
            if (!string.IsNullOrEmpty(App.Settings.SelectedCreatorCampaignId))
            {
                SelectedCreator = Creators.FirstOrDefault(
                    c => c.CampaignId == App.Settings.SelectedCreatorCampaignId);
            }

            // Restore login
            if (!string.IsNullOrEmpty(App.Settings.PatreonCookies))
            {
                App.AuthService.InjectCookieHeader(App.Settings.PatreonCookies);
                StatusMessage = L.Get(L.RestoringSession);
                App.Log.Log("Auth", "Found persisted Patreon cookies. Verifying session.");

                var userName = await App.AuthService.VerifyIdentityAsync();
                if (userName is not null)
                {
                    IsLoggedIn = true;
                    LoggedInUserName = userName;
                    LoggedInUserAvatarUrl = App.AuthService.UserAvatarUrl;
                    StatusMessage = string.Format(L.Get(L.WelcomeBackUser), userName);
                    App.Log.Log("Auth", $"Session restore succeeded. User={userName}");
                }
                else
                {
                    IsLoggedIn = false;
                    LoggedInUserName = string.Empty;
                    LoggedInUserAvatarUrl = null;
                    App.AuthService.Logout();
                    ClearPersistedAuthSession();
                    StatusMessage = L.Get(L.SessionExpiredPleaseLogin);
                    App.Log.Log("Auth", "Session restore failed. Persisted cookies were cleared.");
                }
            }
        }
        catch (Exception ex)
        {
            App.Log.Log("Auth", $"Session restore exception: {ex.GetType().Name}: {ex.Message}");
            StatusMessage = L.Get(L.Ready);
        }
    }

    // ───────────────────── Auth ─────────────────────

    [ObservableProperty]
    public partial bool IsLoggedIn { get; set; }

    [ObservableProperty]
    public partial string LoggedInUserName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string? LoggedInUserAvatarUrl { get; set; }

    [ObservableProperty]
    public partial bool IsLoggingIn { get; set; }

    // ───────────────────── Creators ─────────────────────

    public ObservableCollection<Creator> Creators { get; } = [];

    [ObservableProperty]
    public partial Creator? SelectedCreator { get; set; }

    partial void OnSelectedCreatorChanged(Creator? value)
    {
        if (value is not null)
            LoadCachedDownloadItems(value.CampaignId);
        else
            DownloadItems.Clear();
    }

    [ObservableProperty]
    public partial string ManualCreatorUrl { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsLoadingCreators { get; set; }

    // ───────────────────── Posts / Downloads ─────────────────────

    public ObservableCollection<DownloadItem> DownloadItems { get; } = [];

    public bool IsDownloadListEmpty => DownloadItems.Count == 0;

    [ObservableProperty]
    public partial bool IsLoadingPosts { get; set; }

    [ObservableProperty]
    public partial bool IsDownloading { get; set; }

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = L.Get(L.Ready);

    // Filters
    [ObservableProperty]
    public partial DateTimeOffset? FromDate { get; set; }

    [ObservableProperty]
    public partial DateTimeOffset? ToDate { get; set; }

    [ObservableProperty]
    public partial bool IncludeImages { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeVideos { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeAudio { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeAttachments { get; set; } = true;

    [ObservableProperty]
    public partial bool DeselectCoverPhoto { get; set; }

    // Settings
    [ObservableProperty]
    public partial string DownloadPath { get; set; } = App.Settings.DownloadBasePath;

    [ObservableProperty]
    public partial int MaxConcurrency { get; set; } = App.Settings.MaxConcurrency;

    [ObservableProperty]
    public partial string? MegaEmail { get; set; } = App.Settings.MegaEmail;

    [ObservableProperty]
    public partial string? MegaPassword { get; set; } = App.Settings.MegaPassword;

    /// <summary>
    /// Cookie header string for Dropbox, extracted from WebView2 login.
    /// </summary>
    [ObservableProperty]
    public partial string? DropboxCookies { get; set; } = App.Settings.DropboxCookies;

    public bool IsDropboxLoggedIn => !string.IsNullOrEmpty(DropboxCookies);

    partial void OnDropboxCookiesChanged(string? value)
    {
        OnPropertyChanged(nameof(IsDropboxLoggedIn));
    }

    [ObservableProperty]
    public partial string ProxyMode { get; set; } = SettingsService.NormalizeProxyMode(App.Settings.ProxyMode);

    [ObservableProperty]
    public partial string? ProxyServer { get; set; } = App.Settings.ProxyServer;

    [ObservableProperty]
    public partial string? ProxyUsername { get; set; } = App.Settings.ProxyUsername;

    [ObservableProperty]
    public partial string? ProxyPassword { get; set; } = App.Settings.ProxyPassword;

    [ObservableProperty]
    public partial bool ProxyBypassLocal { get; set; } = App.Settings.ProxyBypassLocal;

    public bool IsManualProxyMode =>
        string.Equals(ProxyMode, SettingsService.ProxyModeManual, StringComparison.OrdinalIgnoreCase);

    partial void OnProxyModeChanged(string value)
    {
        OnPropertyChanged(nameof(IsManualProxyMode));
    }

    // ───────────────────── Overall download progress ─────────────────────

    [ObservableProperty]
    public partial double OverallProgressPercent { get; set; }

    [ObservableProperty]
    public partial string DownloadSpeedText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DownloadElapsedText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DownloadSummaryText { get; set; } = string.Empty;

    // ───────────────────── Fetch progress ─────────────────────

    [ObservableProperty]
    public partial double FetchProgressPercent { get; set; }

    [ObservableProperty]
    public partial string FetchProgressText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsFetchIndeterminate { get; set; }

    private void ProgressTimer_Tick(object? sender, object e)
    {
        if (!IsDownloading)
            return;

        var total = DownloadItems.Count;
        var completed = DownloadItems.Count(i => i.Status == DownloadStatus.Completed);
        var failed = DownloadItems.Count(i => i.Status == DownloadStatus.Failed);
        var active = DownloadItems.Count(i => i.Status == DownloadStatus.Downloading);
        var finished = completed + failed;

        // Overall progress based on item count
        OverallProgressPercent = total > 0 ? (double)finished / total * 100 : 0;

        // Speed: sum all BytesDownloaded across all items, compute delta
        long currentTotalBytes = 0;
        foreach (var item in DownloadItems)
            currentTotalBytes += item.BytesDownloaded;

        var deltaBytes = currentTotalBytes - _lastTickBytes;
        _lastTickBytes = currentTotalBytes;

        // Exponential moving average to smooth speed display
        if (_lastTickSpeed == 0)
            _lastTickSpeed = deltaBytes;
        else
            _lastTickSpeed = (long)(_lastTickSpeed * 0.6 + deltaBytes * 0.4);

        DownloadSpeedText = $"{FormatBytes(_lastTickSpeed)}/s";

        // Elapsed time
        var elapsed = _downloadStopwatch.Elapsed;
        DownloadElapsedText = elapsed.TotalHours >= 1
            ? elapsed.ToString(@"h\:mm\:ss")
            : elapsed.ToString(@"mm\:ss");

        // Summary
        DownloadSummaryText = string.Format(L.Get(L.CompletedSlashTotal), completed, total) +
                              (active > 0 ? $" • {string.Format(L.Get(L.Active), active)}" : "") +
                              (failed > 0 ? $" • {string.Format(L.Get(L.Failed), failed)}" : "");
    }

    private void StartProgressTracking()
    {
        _lastTickBytes = 0;
        _lastTickSpeed = 0;
        _downloadStopwatch.Restart();
        OverallProgressPercent = 0;
        DownloadSpeedText = string.Empty;
        DownloadElapsedText = "00:00";
        DownloadSummaryText = string.Format(L.Get(L.CompletedSlashTotal), 0, DownloadItems.Count);
        _progressTimer.Start();
    }

    private void StopProgressTracking()
    {
        _progressTimer.Stop();
        _downloadStopwatch.Stop();
        // Fire one last update
        ProgressTimer_Tick(null, null!);
    }

    private static string FormatBytes(long bytes)
    {
        string[] sizes = ["B", "KB", "MB", "GB"];
        double len = bytes;
        int order = 0;
        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len /= 1024;
        }
        return $"{len:0.##} {sizes[order]}";
    }

    // ───────────────────── Session persistence ─────────────────────

    /// <summary>
    /// Persists login cookies and creator list to settings.
    /// </summary>
    public void SaveSession()
    {
        App.Settings.PatreonCookies = App.AuthService.CookieHeaderValue;
        App.Settings.LoggedInUserName = LoggedInUserName;
        App.Settings.LoggedInUserAvatarUrl = LoggedInUserAvatarUrl ?? App.AuthService.UserAvatarUrl;
        App.Settings.SelectedCreatorCampaignId = SelectedCreator?.CampaignId;
        App.Settings.SavedCreators = Creators.ToList();
        App.Settings.Save();
        App.Log.Log(
            "Auth",
            $"Session saved. hasCookies={!string.IsNullOrWhiteSpace(App.Settings.PatreonCookies)}, creators={Creators.Count}");
    }

    private static void ClearPersistedAuthSession()
    {
        App.Settings.PatreonCookies = null;
        App.Settings.LoggedInUserName = null;
        App.Settings.LoggedInUserAvatarUrl = null;
        App.Settings.Save();
        App.Log.Log("Auth", "Persisted auth session was removed from local settings.");
    }

    // ───────────────────── Commands ─────────────────────

    [RelayCommand]
    private async Task LoadCreatorsAsync()
    {
        if (!IsLoggedIn) return;

        IsLoadingCreators = true;
        StatusMessage = L.Get(L.LoadingCreators);

        try
        {
            var creators = await App.ApiService.GetPledgedCreatorsAsync();
            Creators.Clear();
            foreach (var c in creators)
                Creators.Add(c);

            StatusMessage = string.Format(L.Get(L.FoundCreators), creators.Count);
            SaveSession();
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format(L.Get(L.ErrorLoadingCreators), ex.Message);
        }
        finally
        {
            IsLoadingCreators = false;
        }
    }

    [RelayCommand]
    private async Task AddCreatorFromUrlAsync()
    {
        if (string.IsNullOrWhiteSpace(ManualCreatorUrl)) return;

        IsLoadingCreators = true;
        StatusMessage = L.Get(L.ResolvingCreator);

        try
        {
            var creator = await App.ApiService.GetCreatorFromUrlAsync(ManualCreatorUrl.Trim());
            if (creator is not null)
            {
                if (!Creators.Any(c => c.CampaignId == creator.CampaignId))
                    Creators.Add(creator);

                SelectedCreator = creator;
                StatusMessage = string.Format(L.Get(L.AddedCreator), creator.Name);
                SaveSession();
            }
            else
            {
                StatusMessage = L.Get(L.CouldNotResolve);
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error: {ex.Message}";
        }
        finally
        {
            IsLoadingCreators = false;
        }
    }

    [RelayCommand]
    private async Task FetchPostsAsync()
    {
        if (SelectedCreator is null) return;

        IsLoadingPosts = true;
        IsFetchIndeterminate = true;
        FetchProgressPercent = 0;
        FetchProgressText = L.Get(L.FetchingPosts).Replace("{0}", SelectedCreator.Name);
        DownloadItems.Clear();
        StatusMessage = string.Format(L.Get(L.FetchingPosts), SelectedCreator.Name);
        App.Log.Log("Fetch", $"Fetching posts for \"{SelectedCreator.Name}\" (campaign {SelectedCreator.CampaignId}), DownloadPath={DownloadPath}");

        try
        {
            var basePath = Path.Combine(DownloadPath, ExternalLinkHandler.SanitizePath(SelectedCreator.Name));
            int totalProcessed = 0;

            var posts = await App.ApiService.GetPostsAsync(
                SelectedCreator.CampaignId, FromDate, ToDate,
                onPageReady: (pagePosts, pageNum, totalCount) =>
                {
                    foreach (var post in pagePosts)
                        ProcessPostToDownloadItems(post, basePath);

                    totalProcessed += pagePosts.Count;

                    if (totalCount.HasValue && totalCount.Value > 0)
                    {
                        IsFetchIndeterminate = false;
                        FetchProgressPercent = (double)totalProcessed / totalCount.Value * 100;
                        FetchProgressText = string.Format(L.Get(L.FetchedPostsProgress), totalProcessed, totalCount.Value);
                    }
                    else
                    {
                        FetchProgressText = string.Format(L.Get(L.FetchedPostsPage), totalProcessed, pageNum);
                    }
                    StatusMessage = FetchProgressText;
                });

            App.Log.Log("Fetch", $"Total queued: {DownloadItems.Count} file(s)");

            // Sort: pending items first, already-downloaded last
            var sorted = DownloadItems.OrderBy(i => i.Status == DownloadStatus.Completed ? 1 : 0).ToList();
            DownloadItems.Clear();
            foreach (var item in sorted)
                DownloadItems.Add(item);

            var alreadyDownloaded = sorted.Count(i => i.Status == DownloadStatus.Completed);
            var pending = sorted.Count - alreadyDownloaded;

            // Save fetched items to cache
            SaveDownloadItemsCache(SelectedCreator.CampaignId);

            StatusMessage = alreadyDownloaded > 0
                ? string.Format(L.Get(L.FoundFilesAlreadyDownloaded), sorted.Count, posts.Count, alreadyDownloaded)
                : string.Format(L.Get(L.FoundFilesFromPosts), sorted.Count, posts.Count);
        }
        catch (Exception ex)
        {
            App.Log.Log("Fetch", $"ERROR: {ex}");
            StatusMessage = string.Format(L.Get(L.ErrorFetchingPosts), ex.Message);
        }
        finally
        {
            IsLoadingPosts = false;
            IsFetchIndeterminate = false;
            FetchProgressPercent = 0;
            FetchProgressText = string.Empty;
        }
    }

    private void ProcessPostToDownloadItems(PatreonPost post, string basePath)
    {
        var postDir = Path.Combine(basePath, ExternalLinkHandler.SanitizePath(post.Title));
        var hasItemsForPost = false;

        // Keep existing post folders aligned with real publish time.
        if (Directory.Exists(postDir))
            TryApplyPostTimestamp(postDir, post.PublishedAt);

        App.Log.Log("Fetch", $"Post \"{post.Title}\"  media={post.Media.Count}  attach={post.Attachments.Count}  embed={post.EmbedUrl ?? "(none)"}  button={post.ButtonUrl ?? "(none)"}");

        // Track destinations within this post to avoid duplicates
        var seenDests = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // Also check already-queued items
        foreach (var existing in DownloadItems)
        {
            if (existing.DestinationPath is not null)
                seenDests.Add(existing.DestinationPath);
        }
        // Native media
        foreach (var media in post.Media)
        {
            var rawName = ResolvePreferredMediaName(media);
            var cat = CategorizeMedia(media.MediaType, rawName);
            if (!ShouldInclude(cat)) continue;

            var downloadUrl = media.DownloadUrl ?? media.ImageUrl;
            if (downloadUrl is null) continue;

            var safeFileName = ExternalLinkHandler.SanitizePath($"{media.Id}-{rawName}");
            var destPath = Path.Combine(postDir, safeFileName);
            if (!seenDests.Add(destPath)) continue;
            var item = new DownloadItem
            {
                FileName = safeFileName,
                Url = downloadUrl,
                SourcePostTitle = post.Title,
                SourcePostId = post.Id,
                Category = cat,
                DestinationPath = destPath
            };
            MarkIfAlreadyDownloaded(item);
            DownloadItems.Add(item);
            hasItemsForPost = true;
        }

        // Native attachments
        if (IncludeAttachments)
        {
            foreach (var att in post.Attachments)
            {
                if (string.IsNullOrEmpty(att.Url)) continue;
                var safeAttName = ExternalLinkHandler.SanitizePath($"{att.Id}-{att.Name}");
                var attDest = Path.Combine(postDir, safeAttName);
                if (!seenDests.Add(attDest)) continue;
                var item = new DownloadItem
                {
                    FileName = safeAttName,
                    Url = att.Url,
                    SourcePostTitle = post.Title,
                    SourcePostId = post.Id,
                    Category = FileCategory.Attachment,
                    DestinationPath = attDest
                };
                MarkIfAlreadyDownloaded(item);
                DownloadItems.Add(item);
                hasItemsForPost = true;
            }
        }

        // Post cover image
        if (IncludeImages && !DeselectCoverPhoto && !string.IsNullOrEmpty(post.ImageUrl))
        {
            var imgName = ExternalLinkHandler.SanitizePath($"cover_{post.Id}.jpg");
            var imgDest = Path.Combine(postDir, imgName);
            if (seenDests.Add(imgDest))
            {
                var item = new DownloadItem
                {
                    FileName = imgName,
                    Url = post.ImageUrl,
                    SourcePostTitle = post.Title,
                    SourcePostId = post.Id,
                    Category = FileCategory.Image,
                    DestinationPath = imgDest
                };
                MarkIfAlreadyDownloaded(item);
                DownloadItems.Add(item);
                hasItemsForPost = true;
            }
        }

        // HTML body items (inline images, Mega, Dropbox links)
        var externalItems = ExternalLinkHandler.ExtractFromPostHtml(post, basePath);
        foreach (var ext in externalItems)
        {
            if (!ShouldInclude(ext.Category)) continue;
            if (ext.DestinationPath is not null && !seenDests.Add(ext.DestinationPath))
            {
                App.Log.Log("Fetch", $"  External link (duplicate, skipped): \"{ext.FileName}\" URL={ext.Url}");
                continue;
            }
            App.Log.Log("Fetch", $"  External link: {ext.Category} \"{ext.FileName}\" URL={ext.Url}");
            MarkIfAlreadyDownloaded(ext);
            DownloadItems.Add(ext);
            hasItemsForPost = true;
        }

        if (hasItemsForPost)
            TryApplyPostTimestamp(postDir, post.PublishedAt);
    }

    private static void MarkIfAlreadyDownloaded(DownloadItem item)
    {
        if (!string.IsNullOrEmpty(item.DestinationPath) && File.Exists(item.DestinationPath))
        {
            item.Status = DownloadStatus.Completed;
            item.StatusText = L.Get(L.AlreadyDownloaded);
            item.ProgressPercent = 100;
        }
    }

    private static readonly Dictionary<string, string> MimeToExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/jpg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp",
        ["image/gif"] = ".gif",
        ["image/bmp"] = ".bmp",
        ["image/tiff"] = ".tiff",
        ["video/mp4"] = ".mp4",
        ["video/webm"] = ".webm",
        ["video/quicktime"] = ".mov",
        ["video/x-msvideo"] = ".avi",
        ["audio/mpeg"] = ".mp3",
        ["audio/mp3"] = ".mp3",
        ["audio/wav"] = ".wav",
        ["audio/flac"] = ".flac",
        ["audio/ogg"] = ".ogg",
        ["audio/aac"] = ".aac",
        ["application/pdf"] = ".pdf",
        ["application/zip"] = ".zip",
        ["application/x-zip-compressed"] = ".zip",
        ["application/x-rar-compressed"] = ".rar",
        ["application/vnd.rar"] = ".rar"
    };

    private static string ResolvePreferredMediaName(PatreonMedia media)
    {
        var fileName = string.IsNullOrWhiteSpace(media.FileName) ? media.Id : media.FileName;
        var ext = Path.GetExtension(fileName);

        if (!string.IsNullOrEmpty(ext) && !ext.Equals(".bin", StringComparison.OrdinalIgnoreCase))
            return fileName;

        var guessedExt = GuessMediaExtension(media);
        if (string.IsNullOrEmpty(guessedExt))
            return fileName;

        var baseName = Path.GetFileNameWithoutExtension(fileName);
        if (string.IsNullOrWhiteSpace(baseName))
            baseName = media.Id;

        return $"{baseName}{guessedExt}";
    }

    private static string? GuessMediaExtension(PatreonMedia media)
    {
        var extFromMime = GuessExtensionFromMimeType(media.MediaType);
        if (!string.IsNullOrEmpty(extFromMime))
            return extFromMime;

        var extFromDownloadUrl = GuessExtensionFromUrl(media.DownloadUrl);
        if (!string.IsNullOrEmpty(extFromDownloadUrl))
            return extFromDownloadUrl;

        return GuessExtensionFromUrl(media.ImageUrl);
    }

    private static string? GuessExtensionFromMimeType(string? mimeType)
    {
        if (string.IsNullOrWhiteSpace(mimeType))
            return null;

        var normalized = mimeType.Split(';', 2)[0].Trim();
        return MimeToExtension.TryGetValue(normalized, out var ext) ? ext : null;
    }

    private static string? GuessExtensionFromUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return null;

        var ext = Path.GetExtension(uri.AbsolutePath);
        if (string.IsNullOrWhiteSpace(ext))
            return null;

        return ext.Equals(".bin", StringComparison.OrdinalIgnoreCase) ? null : ext;
    }

    private static void TryApplyPostTimestamp(string postDir, DateTimeOffset? publishedAt)
    {
        if (publishedAt is null)
            return;

        try
        {
            Directory.CreateDirectory(postDir);
            var utc = publishedAt.Value.UtcDateTime;
            Directory.SetCreationTimeUtc(postDir, utc);
            Directory.SetLastWriteTimeUtc(postDir, utc);
        }
        catch
        {
            // Ignore filesystem timestamp errors.
        }
    }

    [RelayCommand]
    private async Task StartDownloadAsync()
    {
        if (DownloadItems.Count == 0) return;

        // Only download items that are not already completed
        var itemsToDownload = DownloadItems.Where(i => i.Status != DownloadStatus.Completed).ToList();
        if (itemsToDownload.Count == 0)
        {
            StatusMessage = L.Get(L.AllFilesAlreadyDownloaded);
            return;
        }

        IsDownloading = true;
        StatusMessage = L.Get(L.Downloading);
        StartProgressTracking();

        try
        {
            var megaItems = itemsToDownload.Where(i => i.Category == FileCategory.External && i.Url.Contains("mega.nz")).ToList();
            var dropboxItems = itemsToDownload.Where(i => i.Category == FileCategory.External &&
                (i.Url.Contains("dropbox.com", StringComparison.OrdinalIgnoreCase) ||
                 i.Url.Contains("dropboxusercontent.com", StringComparison.OrdinalIgnoreCase))).ToList();
            var normalItems = itemsToDownload.Except(megaItems).Except(dropboxItems).ToList();

            App.Log.Log("Download", $"Starting downloads: {normalItems.Count} normal, {megaItems.Count} Mega, {dropboxItems.Count} Dropbox");

            // Queue normal downloads
            App.DownloadMgr.EnqueueRange(normalItems);
            var normalTask = App.DownloadMgr.ProcessAsync();

            // Handle Mega links
            var megaTask = Task.Run(async () =>
            {
                foreach (var item in megaItems)
                {
                    try
                    {
                        App.Log.Log("Mega", $"START  \"{item.FileName}\"  URL={item.Url}");
                        await ExternalLinkHandler.DownloadMegaLinkAsync(
                            item.Url,
                            item.DestinationPath!,
                            item,
                            MegaEmail, MegaPassword);
                        App.Log.Log("Mega", $"OK  \"{item.FileName}\"");
                    }
                    catch (Exception ex)
                    {
                        App.Log.Log("Mega", $"ERROR  \"{item.FileName}\"  {ex.GetType().Name}: {ex.Message}");
                        item.Status = DownloadStatus.Failed;
                        item.StatusText = $"Mega error: {ex.Message}";
                    }
                }
            });

            // Handle Dropbox links
            var dropboxTask = Task.Run(async () =>
            {
                foreach (var item in dropboxItems)
                {
                    App.Log.Log("Dropbox", $"START  \"{item.FileName}\"  URL={item.Url}  HasCookies={!string.IsNullOrEmpty(DropboxCookies)}");
                    var ok = await ExternalLinkHandler.TryDownloadDropboxAsync(
                        item.Url, item.DestinationPath!, item, DropboxCookies);
                    if (!ok)
                    {
                        App.Log.Log("Dropbox", $"FAILED  \"{item.FileName}\"");
                        item.Status = DownloadStatus.Failed;
                        item.StatusText = L.Get(L.DropboxFailed);
                    }
                    else
                    {
                        App.Log.Log("Dropbox", $"OK  \"{item.FileName}\"");
                    }
                }
            });

            await Task.WhenAll(normalTask, megaTask, dropboxTask);

            var completed = DownloadItems.Count(i => i.Status == DownloadStatus.Completed);
            var failed = DownloadItems.Count(i => i.Status == DownloadStatus.Failed);
            var pending = DownloadItems.Count(i => i.Status == DownloadStatus.Pending);
            App.Log.Log("Download", $"Finished. {completed} completed, {failed} failed, {pending} still pending");
            StatusMessage = string.Format(L.Get(L.DoneDownload), completed, failed);
        }
        catch (Exception ex)
        {
            App.Log.Log("Download", $"FATAL: {ex}");
            StatusMessage = string.Format(L.Get(L.DownloadError), ex.Message);
        }
        finally
        {
            StopProgressTracking();
            IsDownloading = false;
        }
    }

    [RelayCommand]
    private void CancelDownload()
    {
        App.DownloadMgr.CancelAll();
        StatusMessage = L.Get(L.DownloadCancelled);
        IsDownloading = false;
    }

    [RelayCommand]
    private void SaveSettings()
    {
        App.Settings.DownloadBasePath = DownloadPath;
        App.Settings.MaxConcurrency = MaxConcurrency;
        App.Settings.IncludeImages = IncludeImages;
        App.Settings.IncludeVideos = IncludeVideos;
        App.Settings.IncludeAudio = IncludeAudio;
        App.Settings.IncludeAttachments = IncludeAttachments;
        App.Settings.MegaEmail = MegaEmail;
        App.Settings.MegaPassword = MegaPassword;
        App.Settings.DropboxCookies = DropboxCookies;
        App.Settings.DeselectCoverPhoto = DeselectCoverPhoto;
        App.Settings.ProxyMode = SettingsService.NormalizeProxyMode(ProxyMode);
        App.Settings.ProxyServer = string.IsNullOrWhiteSpace(ProxyServer) ? null : ProxyServer.Trim();
        App.Settings.ProxyUsername = string.IsNullOrWhiteSpace(ProxyUsername) ? null : ProxyUsername.Trim();
        App.Settings.ProxyPassword = string.IsNullOrWhiteSpace(ProxyPassword) ? null : ProxyPassword;
        App.Settings.ProxyBypassLocal = ProxyBypassLocal;
        App.Settings.Save();
        App.DownloadMgr.MaxConcurrency = MaxConcurrency;
        App.AuthService.RefreshHttpClient("network settings changed");
        App.Log.Log(
            "Network",
            $"Settings saved. mode={App.Settings.ProxyMode}, manualProxyConfigured={!string.IsNullOrWhiteSpace(App.Settings.ProxyServer)}");
        OnPropertyChanged(nameof(IsDropboxLoggedIn));
        OnPropertyChanged(nameof(IsManualProxyMode));
        StatusMessage = L.Get(L.SettingsSaved);
    }

    // ───────────────────── Helpers ─────────────────────

    private static string GetCacheFilePath(string campaignId)
    {
        var cacheDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PatreonArchiver", "cache");
        Directory.CreateDirectory(cacheDir);
        return Path.Combine(cacheDir, $"{campaignId}_items.json");
    }

    private void SaveDownloadItemsCache(string campaignId)
    {
        try
        {
            var items = DownloadItems.Select(i => new
            {
                i.FileName,
                i.Url,
                i.SourcePostTitle,
                i.SourcePostId,
                Category = (int)i.Category,
                i.DestinationPath
            }).ToList();
            var json = JsonSerializer.Serialize(items, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(GetCacheFilePath(campaignId), json);
        }
        catch (Exception ex)
        {
            App.Log.Log("Cache", $"Failed to save cache: {ex.Message}");
        }
    }

    private void LoadCachedDownloadItems(string campaignId)
    {
        DownloadItems.Clear();
        var path = GetCacheFilePath(campaignId);
        if (!File.Exists(path)) return;

        try
        {
            var json = File.ReadAllText(path);
            using var doc = JsonDocument.Parse(json);
            var seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var el in doc.RootElement.EnumerateArray())
            {
                var item = new DownloadItem
                {
                    FileName = el.TryGetProperty("FileName", out var fn) ? fn.GetString() ?? "" : "",
                    Url = el.TryGetProperty("Url", out var u) ? u.GetString() ?? "" : "",
                    SourcePostTitle = el.TryGetProperty("SourcePostTitle", out var spt) ? spt.GetString() ?? "" : "",
                    SourcePostId = el.TryGetProperty("SourcePostId", out var spi) ? spi.GetString() ?? "" : "",
                    Category = el.TryGetProperty("Category", out var cat) ? (FileCategory)cat.GetInt32() : FileCategory.Attachment,
                    DestinationPath = el.TryGetProperty("DestinationPath", out var dp) ? dp.GetString() : null
                };

                // Clean cached URLs: strip HTML artifacts from external links
                if (item.Category == FileCategory.External && !string.IsNullOrEmpty(item.Url))
                {
                    item.Url = ExternalLinkHandler.CleanCachedUrl(item.Url);
                    // Also clean the filename which may contain the URL
                    if (item.FileName.StartsWith("[MEGA]"))
                        item.FileName = $"[MEGA] {item.Url}";
                }

                // Deduplicate by URL (cleaned URLs that were previously different may now match)
                if (!seenUrls.Add(item.Url))
                {
                    App.Log.Log("Cache", $"Skipped duplicate cached item: \"{item.FileName}\"");
                    continue;
                }

                // Re-sanitize cached paths to pick up sanitization improvements
                if (item.DestinationPath is not null)
                {
                    var dir = Path.GetDirectoryName(item.DestinationPath);
                    var file = Path.GetFileName(item.DestinationPath);
                    if (dir is not null && file.Length > 0)
                    {
                        var safeFile = ExternalLinkHandler.SanitizePath(file);
                        // Also sanitize each directory component
                        var parts = dir.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                        for (int i = 0; i < parts.Length; i++)
                        {
                            // Skip root/drive components like "E:"
                            if (parts[i].Length > 0 && !parts[i].Contains(':'))
                                parts[i] = ExternalLinkHandler.SanitizePath(parts[i]);
                        }
                        item.DestinationPath = Path.Combine(Path.Combine(parts), safeFile);
                    }
                    item.FileName = ExternalLinkHandler.SanitizePath(item.FileName);
                }

                MarkIfAlreadyDownloaded(item);
                DownloadItems.Add(item);
            }

            // Sort: pending first, already-downloaded last
            var sorted = DownloadItems.OrderBy(i => i.Status == DownloadStatus.Completed ? 1 : 0).ToList();
            DownloadItems.Clear();
            foreach (var item in sorted)
                DownloadItems.Add(item);

            var alreadyDownloaded = sorted.Count(i => i.Status == DownloadStatus.Completed);
            StatusMessage = string.Format(L.Get(L.LoadedCachedFiles), sorted.Count, alreadyDownloaded);
        }
        catch (Exception ex)
        {
            App.Log.Log("Cache", $"Failed to load cache: {ex.Message}");
        }
    }

    private static FileCategory CategorizeMedia(string mimeType, string fileName)
    {
        if (mimeType.StartsWith("image", StringComparison.OrdinalIgnoreCase))
            return FileCategory.Image;
        if (mimeType.StartsWith("video", StringComparison.OrdinalIgnoreCase))
            return FileCategory.Video;
        if (mimeType.StartsWith("audio", StringComparison.OrdinalIgnoreCase))
            return FileCategory.Audio;

        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext switch
        {
            ".jpg" or ".jpeg" or ".png" or ".gif" or ".webp" or ".bmp" => FileCategory.Image,
            ".mp4" or ".mkv" or ".avi" or ".mov" or ".webm" => FileCategory.Video,
            ".mp3" or ".wav" or ".flac" or ".ogg" or ".aac" => FileCategory.Audio,
            _ => FileCategory.Attachment
        };
    }

    private bool ShouldInclude(FileCategory cat) => cat switch
    {
        FileCategory.Image => IncludeImages,
        FileCategory.Video => IncludeVideos,
        FileCategory.Audio => IncludeAudio,
        FileCategory.Attachment => IncludeAttachments,
        FileCategory.External => true,
        _ => true
    };
}
