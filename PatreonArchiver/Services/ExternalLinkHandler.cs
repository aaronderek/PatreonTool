using System.Text.RegularExpressions;
using CG.Web.MegaApiClient;
using HtmlAgilityPack;
using PatreonArchiver.Models;

namespace PatreonArchiver.Services;

/// <summary>
/// Parses post HTML and handles external links (Mega.nz, Dropbox, generic images).
/// </summary>
public sealed partial class ExternalLinkHandler
{
    // Match Mega URLs but stop at HTML tags, quotes, and whitespace
    [GeneratedRegex(@"https?://mega\.nz/[^\s""'<>]+", RegexOptions.IgnoreCase)]
    private static partial Regex MegaLinkRegex();

    // Match Dropbox URLs but stop at HTML tags, quotes, and whitespace
    [GeneratedRegex(@"https?://(?:[\w-]+\.)*dropbox(?:usercontent)?\.com/[^\s""'<>]+", RegexOptions.IgnoreCase)]
    private static partial Regex DropboxLinkRegex();

    /// <summary>
    /// Parses the HTML body of a post and extracts downloadable items.
    /// Also checks EmbedUrl and ButtonUrl for external links.
    /// </summary>
    public static List<DownloadItem> ExtractFromPostHtml(PatreonPost post, string basePath)
    {
        var items = new List<DownloadItem>();
        var postDir = Path.Combine(basePath, SanitizePath(post.Title));

        // ── 0. Check EmbedUrl and ButtonUrl for external links ──
        foreach (var externalUrl in new[] { post.EmbedUrl, post.ButtonUrl })
        {
            if (string.IsNullOrWhiteSpace(externalUrl))
                continue;

            if (DropboxLinkRegex().IsMatch(externalUrl))
            {
                var directUrl = ToDropboxDirectUrl(externalUrl);
                var fileName = GetFileNameFromUrl(externalUrl) ?? $"dropbox_{Guid.NewGuid():N}";
                items.Add(new DownloadItem
                {
                    FileName = fileName,
                    Url = directUrl,
                    SourcePostTitle = post.Title,
                    SourcePostId = post.Id,
                    Category = FileCategory.External,
                    DestinationPath = Path.Combine(postDir, fileName)
                });
            }
            else if (MegaLinkRegex().IsMatch(externalUrl))
            {
                items.Add(new DownloadItem
                {
                    FileName = $"[MEGA] {externalUrl}",
                    Url = externalUrl,
                    SourcePostTitle = post.Title,
                    SourcePostId = post.Id,
                    Category = FileCategory.External,
                    DestinationPath = postDir
                });
            }
        }

        if (string.IsNullOrWhiteSpace(post.Content))
            return items;

        var doc = new HtmlDocument();
        doc.LoadHtml(post.Content);

        // 1. Extract <img> tags (high-res images)
        var imgNodes = doc.DocumentNode.SelectNodes("//img[@src]");
        if (imgNodes is not null)
        {
            foreach (var img in imgNodes)
            {
                var src = img.GetAttributeValue("src", "");
                if (string.IsNullOrWhiteSpace(src) || !Uri.IsWellFormedUriString(src, UriKind.Absolute))
                    continue;

                var fileName = GetFileNameFromUrl(src) ?? $"img_{Guid.NewGuid():N}.jpg";
                items.Add(new DownloadItem
                {
                    FileName = fileName,
                    Url = src,
                    SourcePostTitle = post.Title,
                    SourcePostId = post.Id,
                    Category = FileCategory.Image,
                    DestinationPath = Path.Combine(basePath, SanitizePath(post.Title), fileName)
                });
            }
        }

        // Deduplicate by base URL (without #fragment) so we keep the best version
        var seenMegaBaseUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenDropboxUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // Pre-populate from embed/button items already added
        foreach (var existing in items)
        {
            if (existing.Url.Contains("mega.nz", StringComparison.OrdinalIgnoreCase))
                seenMegaBaseUrls.Add(GetMegaBaseUrl(existing.Url));
            else
                seenDropboxUrls.Add(existing.Url);
        }

        // 2. Extract links from <a href> tags
        var anchorNodes = doc.DocumentNode.SelectNodes("//a[@href]");
        if (anchorNodes is not null)
        {
            foreach (var a in anchorNodes)
            {
                var href = CleanMatchedUrl(a.GetAttributeValue("href", ""));
                if (string.IsNullOrWhiteSpace(href))
                    continue;

                if (MegaLinkRegex().IsMatch(href))
                {
                    // Patreon often strips #KEY from href but keeps it in anchor text.
                    // Check the inner text for a more complete URL with the decryption key.
                    var bestUrl = href;
                    var innerText = a.InnerText?.Trim();
                    if (!string.IsNullOrEmpty(innerText))
                    {
                        var innerMatch = MegaLinkRegex().Match(innerText);
                        if (innerMatch.Success)
                        {
                            var innerUrl = CleanMatchedUrl(innerMatch.Value);
                            // Prefer the version that has a #KEY
                            if (innerUrl.Contains('#') && !bestUrl.Contains('#'))
                                bestUrl = innerUrl;
                            // Or prefer the longer version (more path info)
                            else if (innerUrl.Length > bestUrl.Length)
                                bestUrl = innerUrl;
                        }
                    }

                    if (!seenMegaBaseUrls.Add(GetMegaBaseUrl(bestUrl)))
                        continue;
                    items.Add(new DownloadItem
                    {
                        FileName = $"[MEGA] {bestUrl}",
                        Url = bestUrl,
                        SourcePostTitle = post.Title,
                        SourcePostId = post.Id,
                        Category = FileCategory.External,
                        DestinationPath = Path.Combine(basePath, SanitizePath(post.Title))
                    });
                }
                else if (DropboxLinkRegex().IsMatch(href))
                {
                    var directUrl = ToDropboxDirectUrl(href);
                    if (!seenDropboxUrls.Add(directUrl))
                        continue;

                    var fileName = GetFileNameFromUrl(href) ?? $"dropbox_{Guid.NewGuid():N}";
                    items.Add(new DownloadItem
                    {
                        FileName = fileName,
                        Url = directUrl,
                        SourcePostTitle = post.Title,
                        SourcePostId = post.Id,
                        Category = FileCategory.External,
                        DestinationPath = Path.Combine(basePath, SanitizePath(post.Title), fileName)
                    });
                }
            }
        }

        // 3. Also scan plain text for mega/dropbox URLs not wrapped in <a>
        var plainText = doc.DocumentNode.InnerText;
        foreach (Match m in MegaLinkRegex().Matches(plainText))
        {
            var cleanedUrl = CleanMatchedUrl(m.Value);
            // Skip if we already have this base URL (possibly with #KEY from step 2)
            if (!seenMegaBaseUrls.Add(GetMegaBaseUrl(cleanedUrl)))
                continue;
            items.Add(new DownloadItem
            {
                FileName = $"[MEGA] {cleanedUrl}",
                Url = cleanedUrl,
                SourcePostTitle = post.Title,
                SourcePostId = post.Id,
                Category = FileCategory.External,
                DestinationPath = Path.Combine(basePath, SanitizePath(post.Title))
            });
        }

        foreach (Match m in DropboxLinkRegex().Matches(plainText))
        {
            var cleanedUrl = CleanMatchedUrl(m.Value);
            var directUrl = ToDropboxDirectUrl(cleanedUrl);
            if (!seenDropboxUrls.Add(directUrl))
                continue;

            var fileName = GetFileNameFromUrl(cleanedUrl) ?? $"dropbox_{Guid.NewGuid():N}";
            items.Add(new DownloadItem
            {
                FileName = fileName,
                Url = directUrl,
                SourcePostTitle = post.Title,
                SourcePostId = post.Id,
                Category = FileCategory.External,
                DestinationPath = Path.Combine(basePath, SanitizePath(post.Title), fileName)
            });
        }

        return items;
    }

    /// <summary>
    /// Converts a Dropbox sharing link to a direct download link.
    /// </summary>
    private static string ToDropboxDirectUrl(string url)
    {
        // dropboxusercontent.com URLs are already direct download URLs
        if (url.Contains("dropboxusercontent.com", StringComparison.OrdinalIgnoreCase))
            return url;

        var directUrl = url.Replace("?dl=0", "?dl=1");
        if (!directUrl.Contains("?dl=1"))
            directUrl += (directUrl.Contains('?') ? "&dl=1" : "?dl=1");
        return directUrl;
    }

    // ───────────────────── Mega ─────────────────────

    /// <summary>
    /// Downloads a Mega.nz link to the specified directory.
    /// </summary>
    public static async Task DownloadMegaLinkAsync(
        string megaUrl, string destinationDir, DownloadItem item,
        string? email = null, string? password = null,
        CancellationToken ct = default)
    {
        // Clean HTML artifacts that may have leaked from extraction or cache
        megaUrl = CleanMatchedUrl(megaUrl);

        // Validate: Mega shared links require a decryption key after '#'
        // Format: https://mega.nz/folder/ID#KEY or https://mega.nz/file/ID#KEY
        if (!megaUrl.Contains('#'))
        {
            throw new ArgumentException(
                $"Mega link is missing the decryption key (#KEY). " +
                $"The link '{megaUrl}' cannot be downloaded without the key. " +
                $"Patreon may have stripped the key from the URL.");
        }

        // Validate it's a well-formed URI
        if (!Uri.TryCreate(megaUrl, UriKind.Absolute, out var uri))
        {
            throw new ArgumentException($"Invalid Mega URL: '{megaUrl}'");
        }

        var client = new MegaApiClient();

        if (!string.IsNullOrEmpty(email) && !string.IsNullOrEmpty(password))
            await client.LoginAsync(email, password);
        else
            await client.LoginAnonymousAsync();

        try
        {
            var nodes = await client.GetNodesFromLinkAsync(uri);

            Directory.CreateDirectory(destinationDir);

            foreach (var node in nodes.Where(n => n.Type == NodeType.File))
            {
                ct.ThrowIfCancellationRequested();

                var filePath = Path.Combine(destinationDir, SanitizePath(node.Name));
                item.FileName = node.Name;
                item.DestinationPath = filePath;
                item.Status = DownloadStatus.Downloading;
                item.StatusText = $"Downloading {node.Name}…";

                if (File.Exists(filePath))
                {
                    App.Log.Log("Mega", $"SKIP (exists)  \"{node.Name}\"");
                    continue;
                }

                await client.DownloadFileAsync(node, filePath, cancellationToken: ct);

                item.Status = DownloadStatus.Completed;
                item.StatusText = "Completed";
                item.ProgressPercent = 100;
            }
        }
        finally
        {
            await client.LogoutAsync();
        }
    }

    // ───────────────────── Dropbox ─────────────────────

    /// <summary>
    /// Downloads a Dropbox shared link. Uses Dropbox session cookies (from WebView2 login)
    /// to authenticate private/restricted files. Public links work without cookies.
    /// </summary>
    public static async Task<bool> TryDownloadDropboxAsync(
        string directUrl, string destinationPath,
        DownloadItem item, string? dropboxCookies = null,
        CancellationToken ct = default)
    {
        try
        {
            App.Log.Log("Dropbox", $"Downloading URL={directUrl}  Dest={destinationPath}");
            var handler = new System.Net.Http.HttpClientHandler
            {
                AllowAutoRedirect = true
            };
            using var client = new HttpClient(handler);
            client.Timeout = TimeSpan.FromHours(4);
            client.DefaultRequestHeaders.UserAgent.ParseAdd(
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");

            if (!string.IsNullOrEmpty(dropboxCookies))
            {
                client.DefaultRequestHeaders.Add("Cookie", dropboxCookies);
            }

            item.Status = DownloadStatus.Downloading;
            item.StatusText = "Downloading (Dropbox)…";

            using var response = await client.GetAsync(directUrl, HttpCompletionOption.ResponseHeadersRead, ct);

            App.Log.Log("Dropbox", $"HTTP {(int)response.StatusCode} {response.StatusCode}  URL={directUrl}");

            if (!response.IsSuccessStatusCode)
                return false;

            var dir = Path.GetDirectoryName(destinationPath)!;
            Directory.CreateDirectory(dir);

            await using var content = await response.Content.ReadAsStreamAsync(ct);
            await using var fs = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);

            var buffer = new byte[81920];
            long totalRead = 0;
            var totalBytes = response.Content.Headers.ContentLength ?? -1;
            int bytesRead;

            while ((bytesRead = await content.ReadAsync(buffer, ct)) > 0)
            {
                await fs.WriteAsync(buffer.AsMemory(0, bytesRead), ct);
                totalRead += bytesRead;
                item.BytesDownloaded = totalRead;
                if (totalBytes > 0)
                    item.ProgressPercent = (double)totalRead / totalBytes * 100;
            }

            item.Status = DownloadStatus.Completed;
            item.StatusText = "Completed";
            item.ProgressPercent = 100;
            return true;
        }
        catch (Exception ex)
        {
            App.Log.Log("Dropbox", $"ERROR  {ex.GetType().Name}: {ex.Message}  URL={directUrl}");
            return false;
        }
    }

    // ───────────────────── Utilities ─────────────────────

    private static string? GetFileNameFromUrl(string url)
    {
        try
        {
            var uri = new Uri(url);
            var name = Path.GetFileName(uri.LocalPath);
            return string.IsNullOrWhiteSpace(name) ? null : name;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Cleans a URL matched by regex, removing trailing HTML artifacts, quotes, and punctuation.
    /// </summary>
    private static string CleanMatchedUrl(string url)
    {
        // Truncate at the first '<' (start of HTML tag like </a>, <br>, <strong>)
        var tagIdx = url.IndexOf('<');
        if (tagIdx > 0)
            url = url[..tagIdx];

        // Strip common trailing junk: quotes, parentheses, commas
        var cleaned = url.TrimEnd('"', '\'', ')', ',', ';');

        // Remove trailing HTML entity remnants like &amp; etc.
        var ampIdx = cleaned.LastIndexOf('&');
        if (ampIdx > 0)
        {
            var tail = cleaned[ampIdx..];
            // Keep query string params (contain '='), strip HTML entities (like &amp; &lt;)
            if (!tail.Contains('='))
                cleaned = cleaned[..ampIdx];
        }
        return cleaned;
    }

    /// <summary>
    /// Cleans a cached or extracted Mega/external URL by stripping HTML artifacts.
    /// Useful for fixing URLs loaded from old caches.
    /// </summary>
    public static string CleanCachedUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return url;
        return CleanMatchedUrl(url);
    }

    /// <summary>
    /// Extracts the canonical base portion of a Mega URL (without fragment) for deduplication.
    /// e.g. "https://mega.nz/folder/ID#KEY" → "https://mega.nz/folder/ID"
    /// </summary>
    private static string GetMegaBaseUrl(string megaUrl)
    {
        var hashIdx = megaUrl.IndexOf('#');
        return hashIdx > 0 ? megaUrl[..hashIdx] : megaUrl;
    }

    public static string SanitizePath(string input)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sanitized = new string(input.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        // Windows silently strips trailing dots/spaces from directory and file names,
        // which can cause ".." to be interpreted as parent-directory traversal.
        sanitized = sanitized.Trim().TrimEnd('.', ' ');
        // Also collapse consecutive dots that could still cause issues
        while (sanitized.Contains(".."))
            sanitized = sanitized.Replace("..", ".");
        sanitized = sanitized.TrimEnd('.', ' ');
        return string.IsNullOrWhiteSpace(sanitized) ? "Unknown" : sanitized;
    }
}
