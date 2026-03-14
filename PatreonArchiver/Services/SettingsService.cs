using System.Text.Json;
using PatreonArchiver.Models;

namespace PatreonArchiver.Services;

/// <summary>
/// Persists user settings (download path, concurrency, filters, etc.) in a local JSON file.
/// </summary>
public sealed class SettingsService
{
    public const string ProxyModeSystem = "System";
    public const string ProxyModeDirect = "Direct";
    public const string ProxyModeManual = "Manual";

    private static readonly string SettingsDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PatreonArchiver");

    private static readonly string SettingsPath = Path.Combine(SettingsDir, "settings.json");

    public string DownloadBasePath { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PatreonArchiver");

    public int MaxConcurrency { get; set; } = 3;

    public bool IncludeImages { get; set; } = true;
    public bool IncludeVideos { get; set; } = true;
    public bool IncludeAudio { get; set; } = true;
    public bool IncludeAttachments { get; set; } = true;

    // Mega credentials (optional)
    public string? MegaEmail { get; set; }
    public string? MegaPassword { get; set; }

    // Dropbox session cookies (from WebView2 login)
    public string? DropboxCookies { get; set; }

    // Filter: skip cover photos
    public bool DeselectCoverPhoto { get; set; }

    // Language (en or zh-CN)
    public string Language { get; set; } = LocalizationService.LangEnglish;

    // Session persistence
    public string? PatreonCookies { get; set; }
    public string? LoggedInUserName { get; set; }
    public string? LoggedInUserAvatarUrl { get; set; }
    public string? SelectedCreatorCampaignId { get; set; }
    public List<Creator>? SavedCreators { get; set; }

    // Network proxy
    public string ProxyMode { get; set; } = ProxyModeSystem;
    public string? ProxyServer { get; set; }
    public string? ProxyUsername { get; set; }
    public string? ProxyPassword { get; set; }
    public bool ProxyBypassLocal { get; set; } = true;

    public void Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return;

            var json = File.ReadAllText(SettingsPath);
            var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (root.TryGetProperty(nameof(DownloadBasePath), out var p)) DownloadBasePath = p.GetString() ?? DownloadBasePath;
            if (root.TryGetProperty(nameof(MaxConcurrency), out var mc)) MaxConcurrency = mc.GetInt32();
            if (root.TryGetProperty(nameof(IncludeImages), out var ii)) IncludeImages = ii.GetBoolean();
            if (root.TryGetProperty(nameof(IncludeVideos), out var iv)) IncludeVideos = iv.GetBoolean();
            if (root.TryGetProperty(nameof(IncludeAudio), out var ia)) IncludeAudio = ia.GetBoolean();
            if (root.TryGetProperty(nameof(IncludeAttachments), out var iat)) IncludeAttachments = iat.GetBoolean();
            if (root.TryGetProperty(nameof(MegaEmail), out var me)) MegaEmail = me.GetString();
            if (root.TryGetProperty(nameof(MegaPassword), out var mp)) MegaPassword = mp.GetString();
            if (root.TryGetProperty(nameof(DropboxCookies), out var dc)) DropboxCookies = dc.GetString();
            if (root.TryGetProperty(nameof(DeselectCoverPhoto), out var dcp)) DeselectCoverPhoto = dcp.GetBoolean();
            if (root.TryGetProperty(nameof(Language), out var lang)) Language = lang.GetString() ?? LocalizationService.LangEnglish;
            if (root.TryGetProperty(nameof(PatreonCookies), out var pc)) PatreonCookies = pc.GetString();
            if (root.TryGetProperty(nameof(LoggedInUserName), out var lun)) LoggedInUserName = lun.GetString();
            if (root.TryGetProperty(nameof(LoggedInUserAvatarUrl), out var lua)) LoggedInUserAvatarUrl = lua.GetString();
            if (root.TryGetProperty(nameof(SelectedCreatorCampaignId), out var scc)) SelectedCreatorCampaignId = scc.GetString();
            if (root.TryGetProperty(nameof(ProxyMode), out var pMode)) ProxyMode = NormalizeProxyMode(pMode.GetString());
            if (root.TryGetProperty(nameof(ProxyServer), out var pServer)) ProxyServer = pServer.GetString();
            if (root.TryGetProperty(nameof(ProxyUsername), out var pUser)) ProxyUsername = pUser.GetString();
            if (root.TryGetProperty(nameof(ProxyPassword), out var pPass)) ProxyPassword = pPass.GetString();
            if (root.TryGetProperty(nameof(ProxyBypassLocal), out var pBypass)) ProxyBypassLocal = pBypass.GetBoolean();
            if (root.TryGetProperty(nameof(SavedCreators), out var sc) && sc.ValueKind == JsonValueKind.Array)
            {
                SavedCreators = new List<Creator>();
                foreach (var item in sc.EnumerateArray())
                {
                    SavedCreators.Add(new Creator
                    {
                        CampaignId = item.TryGetProperty("CampaignId", out var cid) ? cid.GetString() ?? "" : "",
                        Name = item.TryGetProperty("Name", out var n) ? n.GetString() ?? "" : "",
                        Url = item.TryGetProperty("Url", out var u) ? u.GetString() ?? "" : "",
                        AvatarUrl = item.TryGetProperty("AvatarUrl", out var av) ? av.GetString() ?? "" : ""
                    });
                }
            }
        }
        catch
        {
            // Ignore corrupt settings; defaults will be used.
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(SettingsDir);
        var obj = new
        {
            DownloadBasePath,
            MaxConcurrency,
            IncludeImages,
            IncludeVideos,
            IncludeAudio,
            IncludeAttachments,
            MegaEmail,
            MegaPassword,
            DropboxCookies,
            DeselectCoverPhoto,
            Language,
            PatreonCookies,
            LoggedInUserName,
            LoggedInUserAvatarUrl,
            SelectedCreatorCampaignId,
            SavedCreators,
            ProxyMode = NormalizeProxyMode(ProxyMode),
            ProxyServer,
            ProxyUsername,
            ProxyPassword,
            ProxyBypassLocal
        };
        var json = JsonSerializer.Serialize(obj, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(SettingsPath, json);
    }

    public static string NormalizeProxyMode(string? mode)
    {
        if (string.Equals(mode, ProxyModeDirect, StringComparison.OrdinalIgnoreCase))
            return ProxyModeDirect;
        if (string.Equals(mode, ProxyModeManual, StringComparison.OrdinalIgnoreCase))
            return ProxyModeManual;
        return ProxyModeSystem;
    }
}
