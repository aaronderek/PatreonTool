namespace PatreonArchiver.Models;

public class PatreonPost
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Content { get; set; }
    public string? Url { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public string? ImageUrl { get; set; }
    public string? EmbedUrl { get; set; }

    /// <summary>
    /// URL from post_metadata button (e.g. "Click here to stream / download").
    /// </summary>
    public string? ButtonUrl { get; set; }

    public List<PatreonAttachment> Attachments { get; set; } = [];
    public List<PatreonMedia> Media { get; set; } = [];
}

public class PatreonAttachment
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
}

public class PatreonMedia
{
    public string Id { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string? DownloadUrl { get; set; }
    public string? ImageUrl { get; set; }
    public string MediaType { get; set; } = string.Empty;
}
