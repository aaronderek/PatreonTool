using CommunityToolkit.Mvvm.ComponentModel;

namespace PatreonArchiver.Models;

public enum DownloadStatus
{
    Pending,
    Downloading,
    Completed,
    Failed,
    Cancelled
}

public enum FileCategory
{
    Image,
    Video,
    Audio,
    Attachment,
    External
}

/// <summary>
/// Mutable properties (Status, ProgressPercent, etc.) are set from background threads.
/// <see cref="NotifyAllChanged"/> must be called on the UI thread to update bindings.
/// </summary>
public partial class DownloadItem : ObservableObject
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string FileName { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string SourcePostTitle { get; set; } = string.Empty;
    public string SourcePostId { get; set; } = string.Empty;
    public FileCategory Category { get; set; } = FileCategory.Attachment;
    public string? DestinationPath { get; set; }

    // Plain auto-properties — safe to set from any thread (no PropertyChanged fired).
    public DownloadStatus Status { get; set; } = DownloadStatus.Pending;
    public double ProgressPercent { get; set; }
    public string StatusText { get; set; } = "Pending";
    public long BytesDownloaded { get; set; }
    public long TotalBytes { get; set; }

    /// <summary>
    /// Fire PropertyChanged for all mutable fields. Must be called on the UI thread.
    /// </summary>
    public void NotifyAllChanged()
    {
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(ProgressPercent));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(BytesDownloaded));
        OnPropertyChanged(nameof(TotalBytes));
    }
}
