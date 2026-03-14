using System.Net;
using Microsoft.Web.WebView2.Core;

namespace PatreonArchiver.Services;

/// <summary>
/// Builds proxy settings for HttpClient and WebView2 from persisted app settings.
/// </summary>
public static class ProxyConfigurationService
{
    private static readonly HashSet<string> SupportedProxySchemes = new(StringComparer.OrdinalIgnoreCase)
    {
        Uri.UriSchemeHttp,
        Uri.UriSchemeHttps,
        "socks4",
        "socks4a",
        "socks5"
    };

    public static string GetEffectiveMode(SettingsService settings) =>
        SettingsService.NormalizeProxyMode(settings.ProxyMode);

    public static void ConfigureHttpClientHandler(HttpClientHandler handler, SettingsService settings, LogService? log = null)
    {
        var mode = GetEffectiveMode(settings);
        switch (mode)
        {
            case SettingsService.ProxyModeDirect:
                handler.UseProxy = false;
                handler.Proxy = null;
                log?.Log("Network", "Proxy mode: Direct (no proxy).");
                return;

            case SettingsService.ProxyModeManual:
                if (TryCreateWebProxy(settings, out var proxy, out var endpoint, out var error))
                {
                    handler.UseProxy = true;
                    handler.Proxy = proxy;
                    log?.Log("Network", $"Proxy mode: Manual ({endpoint}).");
                    return;
                }

                handler.UseProxy = true;
                handler.Proxy = null;
                log?.Log("Network", $"Manual proxy config invalid ({error}). Falling back to system proxy/VPN.");
                return;

            default:
                handler.UseProxy = true;
                handler.Proxy = null;
                log?.Log("Network", "Proxy mode: System (OS proxy / VPN).");
                return;
        }
    }

    public static CoreWebView2EnvironmentOptions CreateWebView2EnvironmentOptions(
        SettingsService settings,
        LogService? log = null,
        string scope = "WebView2")
    {
        var options = new CoreWebView2EnvironmentOptions();
        if (GetEffectiveMode(settings) != SettingsService.ProxyModeManual)
            return options;

        if (!TryNormalizeProxyServer(settings.ProxyServer, out var proxyUri, out var error))
        {
            log?.Log("Network", $"{scope}: manual proxy ignored ({error}).");
            return options;
        }

        var endpoint = BuildProxyEndpoint(proxyUri);
        options.AdditionalBrowserArguments = $"--proxy-server={endpoint}";
        log?.Log("Network", $"{scope}: manual proxy enabled ({endpoint}).");
        return options;
    }

    private static bool TryCreateWebProxy(
        SettingsService settings,
        out WebProxy? proxy,
        out string endpoint,
        out string error)
    {
        proxy = null;
        endpoint = string.Empty;
        error = string.Empty;

        if (!TryNormalizeProxyServer(settings.ProxyServer, out var proxyUri, out error))
            return false;

        proxy = new WebProxy(proxyUri)
        {
            BypassProxyOnLocal = settings.ProxyBypassLocal
        };

        if (!string.IsNullOrWhiteSpace(settings.ProxyUsername))
        {
            proxy.Credentials = new NetworkCredential(
                settings.ProxyUsername.Trim(),
                settings.ProxyPassword ?? string.Empty);
        }

        endpoint = BuildProxyEndpoint(proxyUri);
        return true;
    }

    private static bool TryNormalizeProxyServer(string? rawProxyServer, out Uri proxyUri, out string error)
    {
        proxyUri = null!;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(rawProxyServer))
        {
            error = "proxy server is empty";
            return false;
        }

        var normalized = rawProxyServer.Trim();
        if (!normalized.Contains("://", StringComparison.Ordinal))
            normalized = $"http://{normalized}";

        if (!Uri.TryCreate(normalized, UriKind.Absolute, out var parsedUri) || parsedUri is null)
        {
            error = "proxy server URI format is invalid";
            return false;
        }
        proxyUri = parsedUri;

        if (!SupportedProxySchemes.Contains(proxyUri.Scheme))
        {
            error = $"proxy scheme '{proxyUri.Scheme}' is not supported";
            return false;
        }

        if (string.IsNullOrWhiteSpace(proxyUri.Host))
        {
            error = "proxy host is empty";
            return false;
        }

        return true;
    }

    private static string BuildProxyEndpoint(Uri proxyUri) =>
        proxyUri.IsDefaultPort
            ? $"{proxyUri.Scheme}://{proxyUri.Host}"
            : $"{proxyUri.Scheme}://{proxyUri.Host}:{proxyUri.Port}";
}
