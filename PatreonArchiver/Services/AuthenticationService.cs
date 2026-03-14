using System.Net;

namespace PatreonArchiver.Services;

/// <summary>
/// Manages Patreon authentication state.
/// Cookies extracted from WebView2 are injected as a Cookie header
/// on a shared <see cref="HttpClient"/> that every other service uses for Patreon API requests.
/// This matches the approach used by the reference patreon-dl-gui Electron app.
/// </summary>
public sealed class AuthenticationService
{
    private static readonly HashSet<string> PotentialAuthCookieNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "session_id",
        "__Secure-session_id",
        "patreon_session",
        "active_patron",
        "logged_in"
    };

    private HttpClient? _httpClient;
    private string? _cookieHeaderValue;

    public const string PatreonBaseUrl = "https://www.patreon.com";
    public const string PatreonLoginUrl = "https://www.patreon.com/login";
    public const string PatreonApiBase = "https://www.patreon.com/api";

    private const string UserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) " +
        "AppleWebKit/537.36 (KHTML, like Gecko) " +
        "Chrome/131.0.0.0 Safari/537.36";

    public bool IsAuthenticated { get; private set; }
    public string? SessionId { get; private set; }

    /// <summary>
    /// The raw cookie header string, for persistence across sessions.
    /// </summary>
    public string? CookieHeaderValue => _cookieHeaderValue;

    /// <summary>
    /// True when a cookie header is currently available for Patreon requests.
    /// </summary>
    public bool HasCookies => !string.IsNullOrWhiteSpace(_cookieHeaderValue);

    /// <summary>
    /// Returns the shared <see cref="HttpClient"/> with cookies pre-configured.
    /// </summary>
    public HttpClient GetHttpClient()
    {
        if (_httpClient is not null)
            return _httpClient;

        var handler = new HttpClientHandler
        {
            UseCookies = false, // We manage cookies manually via header
            AllowAutoRedirect = true,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        };
        ProxyConfigurationService.ConfigureHttpClientHandler(handler, App.Settings, App.Log);

        _httpClient = new HttpClient(handler);
        _httpClient.Timeout = TimeSpan.FromHours(4); // Large files need a generous timeout
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        _httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        _httpClient.DefaultRequestHeaders.Referrer = new Uri(PatreonBaseUrl);

        if (!string.IsNullOrEmpty(_cookieHeaderValue))
        {
            _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Cookie", _cookieHeaderValue);
            App.Log.Log("Auth", $"Attached Patreon cookies to HttpClient (header length={_cookieHeaderValue.Length}).");
        }

        return _httpClient;
    }

    /// <summary>
    /// Injects cookies extracted from WebView2 as a single Cookie header string,
    /// matching the approach used by the reference patreon-dl-gui app:
    /// <c>name1=value1; name2=value2; ...</c>
    /// </summary>
    public void InjectCookies(IReadOnlyList<(string Name, string Value, string Domain, string Path)> cookies)
    {
        var cookieValuesByName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        SessionId = null;

        foreach (var (name, value, _, _) in cookies)
        {
            if (string.IsNullOrWhiteSpace(name) || value is null)
                continue;

            var normalizedName = name.Trim();
            var normalizedValue = value.Trim();
            if (normalizedValue.Length == 0)
                continue;

            // Keep the more complete value when duplicates exist across domains/paths.
            if (cookieValuesByName.TryGetValue(normalizedName, out var existing) &&
                existing.Length >= normalizedValue.Length)
                continue;

            cookieValuesByName[normalizedName] = normalizedValue;
        }

        SessionId =
            TryGetCookieValue(cookieValuesByName, "session_id") ??
            TryGetCookieValue(cookieValuesByName, "__Secure-session_id");

        _cookieHeaderValue = string.Join("; ", cookieValuesByName.Select(kvp => $"{kvp.Key}={kvp.Value}"));
        IsAuthenticated = HasPotentialAuthCookies(cookieValuesByName);
        App.Log.Log(
            "Auth",
            $"Cookie extraction: source={cookies.Count}, unique={cookieValuesByName.Count}, " +
            $"sessionCookie={!string.IsNullOrEmpty(SessionId)}, authLikeCookies={IsAuthenticated}");

        // Recreate HttpClient so the new Cookie header is applied
        _httpClient?.Dispose();
        _httpClient = null;
    }

    /// <summary>
    /// The logged-in user's avatar URL, populated by <see cref="VerifyIdentityAsync"/>.
    /// </summary>
    public string? UserAvatarUrl { get; private set; }

    /// <summary>
    /// Quick identity check against the Patreon API.
    /// Returns the user display name on success, or <c>null</c> on failure.
    /// </summary>
    public async Task<string?> VerifyIdentityAsync()
    {
        try
        {
            App.Log.Log("Auth", "Verifying Patreon identity via /api/current_user.");
            var client = GetHttpClient();
            var response = await client.GetAsync($"{PatreonApiBase}/current_user?fields[user]=full_name,image_url");
            App.Log.Log("Auth", $"Identity endpoint HTTP {(int)response.StatusCode} {response.StatusCode}.");

            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
                    IsAuthenticated = false;
                return null;
            }

            var json = await response.Content.ReadAsStringAsync();
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            var attrs = doc.RootElement
                .GetProperty("data")
                .GetProperty("attributes");
            var name = attrs.GetProperty("full_name").GetString();

            if (attrs.TryGetProperty("image_url", out var imgProp))
                UserAvatarUrl = imgProp.GetString();

            IsAuthenticated = true;
            App.Log.Log("Auth", $"Identity verified. User={name ?? "(unknown)"}");
            return name;
        }
        catch (HttpRequestException ex)
        {
            App.Log.Log("Auth", $"Identity check failed (network): {ex.Message}");
            return null;
        }
        catch (TaskCanceledException ex)
        {
            App.Log.Log("Auth", $"Identity check timed out/cancelled: {ex.Message}");
            return null;
        }
        catch
        {
            App.Log.Log("Auth", "Identity check failed with unexpected error.");
            return null;
        }
    }

    /// <summary>
    /// Restores a previously saved cookie header string (from settings persistence).
    /// </summary>
    public void InjectCookieHeader(string cookieHeader)
    {
        _cookieHeaderValue = cookieHeader?.Trim();
        SessionId =
            TryGetCookieValue(_cookieHeaderValue ?? string.Empty, "session_id") ??
            TryGetCookieValue(_cookieHeaderValue ?? string.Empty, "__Secure-session_id");
        IsAuthenticated = !string.IsNullOrWhiteSpace(_cookieHeaderValue);
        var cookieCount = CountCookiePairs(_cookieHeaderValue);
        App.Log.Log(
            "Auth",
            $"Restored persisted cookie header. pairs={cookieCount}, sessionCookie={!string.IsNullOrEmpty(SessionId)}");

        // Recreate HttpClient so the new Cookie header is applied
        _httpClient?.Dispose();
        _httpClient = null;
    }

    /// <summary>
    /// Clears all authentication state so the user can re-login.
    /// </summary>
    public void Logout()
    {
        App.Log.Log("Auth", "Clearing authentication state.");
        IsAuthenticated = false;
        SessionId = null;
        _cookieHeaderValue = null;
        _httpClient?.Dispose();
        _httpClient = null;
    }

    /// <summary>
    /// Recreates the shared HTTP client so updated network settings are applied.
    /// </summary>
    public void RefreshHttpClient(string reason)
    {
        App.Log.Log("Network", $"Refreshing HTTP client: {reason}");
        _httpClient?.Dispose();
        _httpClient = null;
    }

    private static bool HasPotentialAuthCookies(IReadOnlyDictionary<string, string> cookieValuesByName)
    {
        if (cookieValuesByName.Count == 0)
            return false;

        foreach (var name in cookieValuesByName.Keys)
        {
            if (PotentialAuthCookieNames.Contains(name))
                return true;
        }

        return false;
    }

    private static string? TryGetCookieValue(IReadOnlyDictionary<string, string> cookieValuesByName, string cookieName)
    {
        return cookieValuesByName.TryGetValue(cookieName, out var value) ? value : null;
    }

    private static string? TryGetCookieValue(string cookieHeader, string cookieName)
    {
        foreach (var rawPart in cookieHeader.Split(';'))
        {
            var part = rawPart.Trim();
            if (part.Length == 0)
                continue;

            var separatorIndex = part.IndexOf('=');
            if (separatorIndex <= 0)
                continue;

            var name = part[..separatorIndex].Trim();
            if (!name.Equals(cookieName, StringComparison.OrdinalIgnoreCase))
                continue;

            return part[(separatorIndex + 1)..].Trim();
        }

        return null;
    }

    private static int CountCookiePairs(string? cookieHeader)
    {
        if (string.IsNullOrWhiteSpace(cookieHeader))
            return 0;

        var count = 0;
        foreach (var rawPart in cookieHeader.Split(';'))
        {
            if (rawPart.Contains('=', StringComparison.Ordinal))
                count++;
        }

        return count;
    }
}
