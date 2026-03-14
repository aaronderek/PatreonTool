using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using PatreonArchiver.Models;

namespace PatreonArchiver.Services;

/// <summary>
/// Manages a concurrent download queue, supporting progress reporting and cancellation.
/// </summary>
public sealed class DownloadManager
{
    private readonly ConcurrentQueue<DownloadItem> _queue = new();
    private readonly SemaphoreSlim _semaphore = new(3, 20);
    private readonly ConcurrentDictionary<string, byte> _activeDownloads = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _cts;
    private int _maxConcurrency = 3;

    public event Action<DownloadItem>? ItemStatusChanged;

    public int MaxConcurrency
    {
        get => _maxConcurrency;
        set
        {
            _maxConcurrency = Math.Clamp(value, 1, 20);
            // Re-create the semaphore only when idle.
        }
    }

    /// <summary>
    /// Enqueues a single download item.
    /// </summary>
    public void Enqueue(DownloadItem item)
    {
        item.Status = DownloadStatus.Pending;
        item.StatusText = "Pending";
        _queue.Enqueue(item);
    }

    /// <summary>
    /// Enqueues many items.
    /// </summary>
    public void EnqueueRange(IEnumerable<DownloadItem> items)
    {
        foreach (var item in items)
            Enqueue(item);
    }

    /// <summary>
    /// Starts processing the queue with the configured concurrency.
    /// </summary>
    public async Task ProcessAsync()
    {
        App.Log.Log("Queue", $"ProcessAsync started. Queue size={_queue.Count}, MaxConcurrency={_maxConcurrency}");

        _cts = new CancellationTokenSource();
        var sem = new SemaphoreSlim(_maxConcurrency, _maxConcurrency);
        var tasks = new List<Task>();
        int dequeued = 0;

        try
        {
            while (_queue.TryDequeue(out var item))
            {
                if (_cts.Token.IsCancellationRequested)
                    break;

                dequeued++;
                await sem.WaitAsync(_cts.Token);
                var captured = item;
                tasks.Add(Task.Run(async () =>
                {
                    try
                    {
                        await DownloadItemAsync(captured, _cts.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        App.Log.Log("Queue", $"Task cancelled: \"{captured.FileName}\"");
                        captured.Status = DownloadStatus.Cancelled;
                        captured.StatusText = "Cancelled";
                        ItemStatusChanged?.Invoke(captured);
                    }
                    catch (Exception ex)
                    {
                        App.Log.Log("Queue", $"Task exception: \"{captured.FileName}\" {ex.GetType().Name}: {ex.Message}");
                        captured.Status = DownloadStatus.Failed;
                        captured.StatusText = $"Failed: {ex.Message}";
                        ItemStatusChanged?.Invoke(captured);
                    }
                    finally
                    {
                        sem.Release();
                    }
                }));
            }

            App.Log.Log("Queue", $"All {dequeued} items dequeued, waiting for {tasks.Count} tasks to complete…");
            await Task.WhenAll(tasks);
            App.Log.Log("Queue", "All tasks completed.");
        }
        catch (Exception ex)
        {
            App.Log.Log("Queue", $"ProcessAsync ERROR: {ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>
    /// Cancels all running downloads.
    /// </summary>
    public void CancelAll()
    {
        _cts?.Cancel();
    }

    private async Task DownloadItemAsync(DownloadItem item, CancellationToken ct)
    {
        // Prevent concurrent downloads of the same file
        if (!string.IsNullOrEmpty(item.DestinationPath) &&
            !_activeDownloads.TryAdd(item.DestinationPath, 0))
        {
            App.Log.Log("Download", $"SKIP (already downloading)  \"{item.FileName}\"  Dest={item.DestinationPath}");
            item.Status = DownloadStatus.Completed;
            item.StatusText = "Completed (duplicate)";
            item.ProgressPercent = 100;
            ItemStatusChanged?.Invoke(item);
            return;
        }

        try
        {
            item.Status = DownloadStatus.Downloading;
            item.StatusText = "Downloading…";
            ItemStatusChanged?.Invoke(item);

            App.Log.Log("Download", $"START  \"{item.FileName}\"  URL={item.Url}  Dest={item.DestinationPath}");

            const int maxRetries = 3;
            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                try
                {
                    // Skip if file already exists (avoid "process cannot access" errors)
                    if (File.Exists(item.DestinationPath!))
                    {
                        App.Log.Log("Download", $"SKIP (exists)  \"{item.FileName}\"");
                        item.Status = DownloadStatus.Completed;
                        item.StatusText = "Completed (exists)";
                        item.ProgressPercent = 100;
                        ItemStatusChanged?.Invoke(item);
                        return;
                    }

                    var client = App.AuthService.GetHttpClient();
                    using var response = await client.GetAsync(item.Url, HttpCompletionOption.ResponseHeadersRead, ct);

                    App.Log.Log("Download", $"HTTP {(int)response.StatusCode} {response.StatusCode}  \"{item.FileName}\"  URL={item.Url}");

                    response.EnsureSuccessStatusCode();

                    var totalBytes = response.Content.Headers.ContentLength ?? -1;
                    item.TotalBytes = totalBytes;

                    var destDir = Path.GetDirectoryName(item.DestinationPath)!;
                    Directory.CreateDirectory(destDir);

                    // Use a temp file to avoid conflicts
                    var tempPath = item.DestinationPath! + ".tmp";
                    await using var contentStream = await response.Content.ReadAsStreamAsync(ct);
                    await using (var fileStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                    {
                        var buffer = new byte[81920];
                        long totalRead = 0;
                        int bytesRead;

                        while ((bytesRead = await contentStream.ReadAsync(buffer, ct)) > 0)
                        {
                            await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), ct);
                            totalRead += bytesRead;
                            item.BytesDownloaded = totalRead;

                            if (totalBytes > 0)
                                item.ProgressPercent = (double)totalRead / totalBytes * 100;

                            item.StatusText = $"{FormatBytes(totalRead)} / {(totalBytes > 0 ? FormatBytes(totalBytes) : "?")}";
                            ItemStatusChanged?.Invoke(item);
                        }
                    }

                    // Move temp to final destination
                    if (File.Exists(item.DestinationPath!))
                        File.Delete(item.DestinationPath!);
                    File.Move(tempPath, item.DestinationPath!);

                    App.Log.Log("Download", $"OK  \"{item.FileName}\"  {FormatBytes(item.BytesDownloaded)}");
                    item.Status = DownloadStatus.Completed;
                    item.StatusText = "Completed";
                    item.ProgressPercent = 100;
                    ItemStatusChanged?.Invoke(item);
                    return; // success
                }
                catch (OperationCanceledException)
                {
                    App.Log.Log("Download", $"CANCELLED  \"{item.FileName}\"");
                    item.Status = DownloadStatus.Cancelled;
                    item.StatusText = "Cancelled";
                    ItemStatusChanged?.Invoke(item);
                    return; // don't retry cancellations
                }
                catch (HttpRequestException httpEx) when (httpEx.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    // 404 is permanent — don't retry
                    App.Log.Log("Download", $"ERROR (404 - not retrying)  \"{item.FileName}\"  URL={item.Url}");
                    item.Status = DownloadStatus.Failed;
                    item.StatusText = "Failed: 404 Not Found (file removed from server)";
                    ItemStatusChanged?.Invoke(item);
                    return;
                }
                catch (HttpRequestException httpEx) when (httpEx.StatusCode == System.Net.HttpStatusCode.Forbidden ||
                                                          httpEx.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                {
                    // 401/403 are auth errors — don't retry
                    App.Log.Log("Download", $"ERROR ({(int?)httpEx.StatusCode} - not retrying)  \"{item.FileName}\"  URL={item.Url}");
                    item.Status = DownloadStatus.Failed;
                    item.StatusText = $"Failed: {(int?)httpEx.StatusCode} {httpEx.StatusCode} (access denied)";
                    ItemStatusChanged?.Invoke(item);
                    return;
                }
                catch (Exception ex)
                {
                    App.Log.Log("Download", $"ERROR (attempt {attempt}/{maxRetries})  \"{item.FileName}\"  {ex.GetType().Name}: {ex.Message}");
                    if (attempt < maxRetries)
                    {
                        item.StatusText = $"Retry {attempt}/{maxRetries}… ({ex.Message})";
                        item.BytesDownloaded = 0;
                        item.ProgressPercent = 0;
                        ItemStatusChanged?.Invoke(item);
                        await Task.Delay(1000 * attempt, ct);
                    }
                    else
                    {
                        item.Status = DownloadStatus.Failed;
                        item.StatusText = $"Failed: {ex.Message}";
                        ItemStatusChanged?.Invoke(item);
                    }
                }
            }
        }
        finally
        {
            if (!string.IsNullOrEmpty(item.DestinationPath))
                _activeDownloads.TryRemove(item.DestinationPath, out _);
        }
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
}
