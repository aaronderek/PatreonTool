using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using PatreonArchiver.Models;

namespace PatreonArchiver.Services;

/// <summary>
/// Communicates with the Patreon internal JSON:API to fetch campaigns and posts.
/// </summary>
public sealed partial class PatreonApiService
{
    private const string ApiBase = AuthenticationService.PatreonApiBase;

    [GeneratedRegex(@"""campaign_id""\s*:\s*""(\d+)""")]
    private static partial Regex CampaignIdRegex();

    [GeneratedRegex(@"patreon\.com/(?:c/|cw/)?([A-Za-z0-9_]+)")]
    private static partial Regex VanityRegex();

    private HttpClient Http => App.AuthService.GetHttpClient();

    // ───────────────────── Campaigns (pledges) ─────────────────────

    /// <summary>
    /// Returns the list of creators the logged-in user is pledging to,
    /// including cancelled-but-not-yet-expired subscriptions.
    /// Tries multiple API endpoints as fallbacks.
    /// </summary>
    public async Task<List<Creator>> GetPledgedCreatorsAsync()
    {
        // Try 1: memberships.campaign (modern internal API, no json-api-version)
        var creators = await TryGetCreatorsViaEndpointAsync(
            $"{ApiBase}/current_user?include=memberships.campaign" +
            "&fields[campaign]=name,url,avatar_photo_url,vanity,creation_name" +
            "&fields[member]=patron_status,currently_entitled_amount_cents");

        if (creators.Count > 0)
            return creators;

        // Try 2: /api/pledges endpoint (another common internal endpoint)
        creators = await TryGetCreatorsViaEndpointAsync(
            $"{ApiBase}/pledges?include=campaign" +
            "&fields[campaign]=name,url,avatar_photo_url,vanity" +
            "&fields[pledge]=status,amount_cents");

        if (creators.Count > 0)
            return creators;

        // Try 3: pledges.campaign with json-api-version=1.0 (legacy)
        creators = await TryGetCreatorsViaEndpointAsync(
            $"{ApiBase}/current_user?include=pledges.campaign" +
            "&fields[campaign]=name,url,avatar_photo_url,vanity" +
            "&fields[pledge]=status,declined_since" +
            "&json-api-version=1.0");

        if (creators.Count > 0)
            return creators;

        // Try 4: memberships.campaign with json-api-version=1.0
        creators = await TryGetCreatorsViaEndpointAsync(
            $"{ApiBase}/current_user?include=memberships.campaign" +
            "&fields[campaign]=name,url,avatar_photo_url,vanity" +
            "&fields[member]=patron_status" +
            "&json-api-version=1.0");

        if (creators.Count > 0)
            return creators;

        // Try 5: scrape /home page for campaign data
        creators = await TryGetCreatorsFromHomePageAsync();

        return creators;
    }

    private async Task<List<Creator>> TryGetCreatorsViaEndpointAsync(string url)
    {
        var creators = new List<Creator>();
        try
        {
            Debug.WriteLine($"[PatreonAPI] Trying: {url}");
            var response = await Http.GetAsync(url);
            Debug.WriteLine($"[PatreonAPI] Response: {(int)response.StatusCode} {response.StatusCode}");

            if (!response.IsSuccessStatusCode)
                return creators;

            var json = await response.Content.ReadAsStringAsync();
            Debug.WriteLine($"[PatreonAPI] Body length: {json.Length}");
            using var doc = JsonDocument.Parse(json);

            // Extract campaigns from the "included" array
            if (doc.RootElement.TryGetProperty("included", out var included))
            {
                foreach (var item in included.EnumerateArray())
                {
                    var type = item.TryGetProperty("type", out var tp) ? tp.GetString() : null;
                    if (type == "campaign")
                    {
                        var creator = ParseCampaign(item);
                        if (!string.IsNullOrEmpty(creator.CampaignId) &&
                            !creators.Any(c => c.CampaignId == creator.CampaignId))
                            creators.Add(creator);
                    }
                }
            }

            // Also check "data" array for campaign objects (some endpoints return them directly)
            if (doc.RootElement.TryGetProperty("data", out var data))
            {
                if (data.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in data.EnumerateArray())
                    {
                        var type = item.TryGetProperty("type", out var tp) ? tp.GetString() : null;
                        if (type == "campaign")
                        {
                            var creator = ParseCampaign(item);
                            if (!string.IsNullOrEmpty(creator.CampaignId) &&
                                !creators.Any(c => c.CampaignId == creator.CampaignId))
                                creators.Add(creator);
                        }
                    }
                }
            }

            Debug.WriteLine($"[PatreonAPI] Found {creators.Count} creator(s) from this endpoint");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[PatreonAPI] Error: {ex.Message}");
        }
        return creators;
    }

    /// <summary>
    /// Scrapes the Patreon home page for campaign data as a last-resort fallback.
    /// When logged in, /home contains pledged creator info in the page's embedded JSON.
    /// </summary>
    private async Task<List<Creator>> TryGetCreatorsFromHomePageAsync()
    {
        var creators = new List<Creator>();
        try
        {
            Debug.WriteLine("[PatreonAPI] Trying home page scraping fallback");

            // Request the home page as HTML
            var request = new HttpRequestMessage(HttpMethod.Get, "https://www.patreon.com/home");
            request.Headers.Accept.Clear();
            request.Headers.Accept.ParseAdd("text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");

            var response = await Http.SendAsync(request);
            if (!response.IsSuccessStatusCode)
                return creators;

            var html = await response.Content.ReadAsStringAsync();

            // Look for campaign IDs in the page data
            var campaignIds = new HashSet<string>();
            foreach (Match m in CampaignIdRegex().Matches(html))
                campaignIds.Add(m.Groups[1].Value);

            // For each campaign ID, fetch details via API
            foreach (var campaignId in campaignIds)
            {
                try
                {
                    var apiUrl = $"{ApiBase}/campaigns/{campaignId}" +
                                 "?fields[campaign]=name,url,avatar_photo_url,vanity" +
                                 "&json-api-version=1.0";
                    var apiResp = await Http.GetAsync(apiUrl);
                    if (!apiResp.IsSuccessStatusCode)
                        continue;

                    var json = await apiResp.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(json);
                    if (doc.RootElement.TryGetProperty("data", out var dataEl))
                    {
                        var creator = ParseCampaign(dataEl);
                        if (!creators.Any(c => c.CampaignId == creator.CampaignId))
                            creators.Add(creator);
                    }
                }
                catch { }
            }

            Debug.WriteLine($"[PatreonAPI] Home page scraping found {creators.Count} creator(s)");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[PatreonAPI] Home scraping error: {ex.Message}");
        }
        return creators;
    }

    /// <summary>
    /// Resolves a campaign ID from a creator page URL (e.g. https://www.patreon.com/SomeCreator).
    /// </summary>
    public async Task<Creator?> GetCreatorFromUrlAsync(string creatorUrl)
    {
        try
        {
            var response = await Http.GetAsync(creatorUrl);
            if (!response.IsSuccessStatusCode)
                return null;

            var html = await response.Content.ReadAsStringAsync();

            // Look for campaign ID in the page HTML (same approach as the reference extension)
            var match = System.Text.RegularExpressions.Regex.Match(
                html,
                @"""https://www\.patreon\.com/api/campaigns/(\d+)""");

            if (!match.Success)
                return null;

            var campaignId = match.Groups[1].Value;

            // Fetch campaign details
            var apiUrl = $"{ApiBase}/campaigns/{campaignId}?fields[campaign]=name,url,avatar_photo_url,vanity&json-api-version=1.0";
            var apiResp = await Http.GetAsync(apiUrl);
            if (!apiResp.IsSuccessStatusCode)
                return new Creator { CampaignId = campaignId, Url = creatorUrl };

            var json = await apiResp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            return ParseCampaign(doc.RootElement.GetProperty("data"));
        }
        catch
        {
            return null;
        }
    }

    // ───────────────────── Posts ─────────────────────

    /// <summary>
    /// Fetches all posts for a given campaign with pagination.
    /// </summary>
    public async Task<List<PatreonPost>> GetPostsAsync(
        string campaignId,
        DateTimeOffset? fromDate = null,
        DateTimeOffset? toDate = null,
        Action<List<PatreonPost>, int, int?>? onPageReady = null)
    {
        var posts = new List<PatreonPost>();
        string? cursor = null;
        int page = 0;
        bool loggedSampleMetadata = false;

        while (true)
        {
            page++;
            var url = BuildPostsUrl(campaignId, cursor);
            App.Log.Log("API", $"Fetching posts page {page}: {url[..Math.Min(url.Length, 120)]}…");

            var response = await Http.GetAsync(url);
            App.Log.Log("API", $"Posts page {page}: HTTP {(int)response.StatusCode} {response.StatusCode}");

            if (!response.IsSuccessStatusCode)
            {
                var errBody = await response.Content.ReadAsStringAsync();
                App.Log.Log("API", $"Posts error body: {errBody[..Math.Min(errBody.Length, 500)]}");
                break;
            }

            var json = await response.Content.ReadAsStringAsync();
            App.Log.Log("API", $"Posts page {page}: {json.Length} bytes");
            using var doc = JsonDocument.Parse(json);

            // Build a lookup of included items (media / attachment)
            var includedLookup = new Dictionary<string, JsonElement>();
            if (doc.RootElement.TryGetProperty("included", out var included))
            {
                foreach (var inc in included.EnumerateArray())
                {
                    var key = $"{inc.GetProperty("type").GetString()}:{inc.GetProperty("id").GetString()}";
                    includedLookup[key] = inc;
                }
            }

            if (!doc.RootElement.TryGetProperty("data", out var dataArray))
                break;

            var pagePosts = new List<PatreonPost>();
            foreach (var item in dataArray.EnumerateArray())
            {
                var post = ParsePost(item, includedLookup);

                // Log first post's raw metadata for debugging external links
                if (!loggedSampleMetadata)
                {
                    loggedSampleMetadata = true;
                    var attrs = item.GetProperty("attributes");
                    if (attrs.TryGetProperty("post_metadata", out var pmDebug))
                        App.Log.Log("API", $"Sample post_metadata: {pmDebug.GetRawText()[..Math.Min(pmDebug.GetRawText().Length, 600)]}");
                    if (attrs.TryGetProperty("content", out var cDebug) && cDebug.GetString() is string cStr)
                        App.Log.Log("API", $"Sample content (first 400): {cStr[..Math.Min(cStr.Length, 400)]}");
                }

                // Date filter
                if (fromDate.HasValue && post.PublishedAt.HasValue && post.PublishedAt < fromDate)
                    continue;
                if (toDate.HasValue && post.PublishedAt.HasValue && post.PublishedAt > toDate)
                    continue;

                pagePosts.Add(post);
                posts.Add(post);
            }

            // Extract pagination info
            int? totalCount = null;
            string? nextCursor = null;

            if (doc.RootElement.TryGetProperty("meta", out var meta) &&
                meta.TryGetProperty("pagination", out var pagination))
            {
                if (pagination.TryGetProperty("total", out var totalProp) && totalProp.TryGetInt32(out var tc))
                    totalCount = tc;

                if (pagination.TryGetProperty("cursors", out var cursors) &&
                    cursors.TryGetProperty("next", out var next))
                {
                    nextCursor = next.GetString();
                }
            }

            // Notify caller with this page's posts
            if (pagePosts.Count > 0)
                onPageReady?.Invoke(pagePosts, page, totalCount);

            // Continue to next page?
            if (string.IsNullOrEmpty(nextCursor))
                break;
            cursor = nextCursor;
        }

        App.Log.Log("API", $"GetPostsAsync done: {posts.Count} post(s) across {page} page(s)");
        return posts;
    }

    // ───────────────────── Helpers ─────────────────────

    private static string BuildPostsUrl(string campaignId, string? cursor)
    {
        var fields = "content,embed,image,post_metadata,title,video,published_at,url";
        var mediaFields = "id,image_urls,display,download_url,metadata,file_name,mimetype";
        var url =
            $"{ApiBase}/posts?" +
            $"filter[campaign_id]={campaignId}" +
            $"&fields[post]={fields}" +
            $"&fields[media]={mediaFields}" +
            "&fields[post_tag]=tag_type,value" +
            "&include=images,attachments,attachments_media,media,campaign" +
            "&sort=-published_at" +
            "&page[count]=20" +
            "&json-api-version=1.0" +
            "&json-api-use-default-includes=true";

        if (!string.IsNullOrEmpty(cursor))
            url += $"&page[cursor]={cursor}";

        return url;
    }

    private static Creator ParseCampaign(JsonElement item)
    {
        var attrs = item.TryGetProperty("attributes", out var a) ? a : item;

        var name = attrs.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
        if (string.IsNullOrEmpty(name) && attrs.TryGetProperty("creation_name", out var cn))
            name = cn.GetString() ?? "";
        if (string.IsNullOrEmpty(name) && attrs.TryGetProperty("vanity", out var van))
            name = van.GetString() ?? "";

        return new Creator
        {
            CampaignId = item.TryGetProperty("id", out var idProp) ? idProp.GetString() ?? string.Empty : string.Empty,
            Name = name,
            Url = attrs.TryGetProperty("url", out var u) ? u.GetString() ?? "" : "",
            AvatarUrl = attrs.TryGetProperty("avatar_photo_url", out var av) ? av.GetString() ?? "" : ""
        };
    }

    private static PatreonPost ParsePost(JsonElement item, Dictionary<string, JsonElement> includedLookup)
    {
        var attrs = item.GetProperty("attributes");
        var post = new PatreonPost
        {
            Id = item.GetProperty("id").GetString() ?? string.Empty,
            Title = attrs.TryGetProperty("title", out var t) ? t.GetString() ?? "(Untitled)" : "(Untitled)",
            Content = attrs.TryGetProperty("content", out var c) ? c.GetString() : null,
            Url = attrs.TryGetProperty("url", out var u) ? u.GetString() : null,
            ImageUrl = attrs.TryGetProperty("image", out var img) && img.ValueKind == JsonValueKind.Object
                ? (img.TryGetProperty("url", out var iu) ? iu.GetString() : null)
                : null,
            EmbedUrl = attrs.TryGetProperty("embed", out var embed) && embed.ValueKind == JsonValueKind.Object
                ? (embed.TryGetProperty("url", out var eu) ? eu.GetString() : null)
                : null
        };

        // Extract button URL from post_metadata (e.g. "Click here to stream / download")
        if (attrs.TryGetProperty("post_metadata", out var pm) && pm.ValueKind == JsonValueKind.Object)
        {
            // post_metadata.button_data.url  or  post_metadata.button.url
            if (pm.TryGetProperty("button_data", out var bd) && bd.ValueKind == JsonValueKind.Object)
            {
                if (bd.TryGetProperty("url", out var bdUrl))
                    post.ButtonUrl = bdUrl.GetString();
            }
            else if (pm.TryGetProperty("button", out var btn) && btn.ValueKind == JsonValueKind.Object)
            {
                if (btn.TryGetProperty("url", out var btnUrl))
                    post.ButtonUrl = btnUrl.GetString();
            }

            // Also scan all string values in post_metadata for external URLs
            if (string.IsNullOrEmpty(post.ButtonUrl))
                post.ButtonUrl = FindUrlInJsonElement(pm);
        }

        if (attrs.TryGetProperty("published_at", out var pa) && pa.ValueKind == JsonValueKind.String)
        {
            if (DateTimeOffset.TryParse(pa.GetString(), out var dto))
                post.PublishedAt = dto;
        }

        // Resolve relationships → media & attachments
        if (item.TryGetProperty("relationships", out var rels))
        {
            ResolveMediaRelationship(rels, "media", includedLookup, post);
            ResolveMediaRelationship(rels, "images", includedLookup, post);
            ResolveAttachmentRelationship(rels, "attachments", includedLookup, post);
            ResolveMediaRelationship(rels, "attachments_media", includedLookup, post);
        }

        return post;
    }

    /// <summary>
    /// Recursively searches a JSON element for the first URL-like string value
    /// pointing to an external service (Dropbox, Mega, etc.).
    /// </summary>
    private static string? FindUrlInJsonElement(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                var str = element.GetString();
                if (str is not null && Uri.IsWellFormedUriString(str, UriKind.Absolute) &&
                    (str.Contains("dropbox.com", StringComparison.OrdinalIgnoreCase) ||
                     str.Contains("dropboxusercontent.com", StringComparison.OrdinalIgnoreCase) ||
                     str.Contains("mega.nz", StringComparison.OrdinalIgnoreCase)))
                    return str;
                break;
            case JsonValueKind.Object:
                foreach (var prop in element.EnumerateObject())
                {
                    var found = FindUrlInJsonElement(prop.Value);
                    if (found is not null) return found;
                }
                break;
            case JsonValueKind.Array:
                foreach (var el in element.EnumerateArray())
                {
                    var found = FindUrlInJsonElement(el);
                    if (found is not null) return found;
                }
                break;
        }
        return null;
    }

    private static void ResolveMediaRelationship(
        JsonElement rels, string relName,
        Dictionary<string, JsonElement> lookup,
        PatreonPost post)
    {
        if (!rels.TryGetProperty(relName, out var rel))
            return;
        if (!rel.TryGetProperty("data", out var data))
            return;

        foreach (var entry in data.EnumerateArray())
        {
            var type = entry.GetProperty("type").GetString();
            var id = entry.GetProperty("id").GetString();
            var key = $"{type}:{id}";

            if (!lookup.TryGetValue(key, out var inc))
                continue;

            var a = inc.GetProperty("attributes");
            var media = new PatreonMedia
            {
                Id = id ?? string.Empty,
                FileName = a.TryGetProperty("file_name", out var fn) ? fn.GetString() ?? $"{id}.bin" : $"{id}.bin",
                DownloadUrl = a.TryGetProperty("download_url", out var dl) ? dl.GetString() : null,
                MediaType = a.TryGetProperty("mimetype", out var mt) ? mt.GetString() ?? "" : ""
            };

            if (a.TryGetProperty("image_urls", out var urls) && urls.ValueKind == JsonValueKind.Object)
            {
                // Prefer original > default
                media.ImageUrl = urls.TryGetProperty("original", out var orig) ? orig.GetString()
                    : urls.TryGetProperty("default", out var def) ? def.GetString()
                    : null;
            }

            if (media.DownloadUrl is not null || media.ImageUrl is not null)
                post.Media.Add(media);
        }
    }

    private static void ResolveAttachmentRelationship(
        JsonElement rels, string relName,
        Dictionary<string, JsonElement> lookup,
        PatreonPost post)
    {
        if (!rels.TryGetProperty(relName, out var rel))
            return;
        if (!rel.TryGetProperty("data", out var data))
            return;

        foreach (var entry in data.EnumerateArray())
        {
            var type = entry.GetProperty("type").GetString();
            var id = entry.GetProperty("id").GetString();
            var key = $"{type}:{id}";

            if (!lookup.TryGetValue(key, out var inc))
                continue;

            var a = inc.GetProperty("attributes");
            post.Attachments.Add(new PatreonAttachment
            {
                Id = id ?? string.Empty,
                Name = a.TryGetProperty("name", out var n) ? n.GetString() ?? $"{id}" : $"{id}",
                Url = a.TryGetProperty("url", out var u) ? u.GetString() ?? "" : ""
            });
        }
    }
}
