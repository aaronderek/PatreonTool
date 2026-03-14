using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using PatreonArchiver.Services;

namespace PatreonArchiver.Views;

/// <summary>
/// ContentDialog containing a WebView2 that loads the Patreon login page.
/// When the user clicks Done, cookies are extracted and injected into <see cref="AuthenticationService"/>.
/// </summary>
public sealed partial class LoginDialog : ContentDialog
{
    public bool IsLoginSuccessful { get; private set; }
    public int ExtractedCookieCount { get; private set; }

    private static readonly string[] CookieOrigins =
    [
        "https://www.patreon.com",
        "https://patreon.com"
    ];

    private static readonly string WebView2UserDataFolder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                      "PatreonArchiver", "WebView2Data_Patreon");

    public LoginDialog()
    {
        Directory.CreateDirectory(WebView2UserDataFolder);
        Environment.SetEnvironmentVariable("WEBVIEW2_USER_DATA_FOLDER", WebView2UserDataFolder);

        this.InitializeComponent();

        this.Title = LocalizationService.Get(LocalizationService.LoginToPatreon);
        this.PrimaryButtonText = LocalizationService.Get(LocalizationService.Done);
        this.CloseButtonText = LocalizationService.Get(LocalizationService.Cancel);
        LoadingText.Text = LocalizationService.Get(LocalizationService.LoadingPatreonLogin);
        this.Loaded += LoginDialog_Loaded;
        this.PrimaryButtonClick += LoginDialog_PrimaryButtonClick;
    }

    private async void LoginDialog_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            App.Log.Log("Auth", "Initializing Patreon login WebView2.");
            var envOptions = ProxyConfigurationService.CreateWebView2EnvironmentOptions(
                App.Settings,
                App.Log,
                scope: "PatreonLogin");
            var env = await CoreWebView2Environment.CreateWithOptionsAsync(
                browserExecutableFolder: null,
                userDataFolder: WebView2UserDataFolder,
                options: envOptions);
            await LoginWebView.EnsureCoreWebView2Async(env);

            LoginWebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            LoginWebView.CoreWebView2.Settings.IsStatusBarEnabled = false;

            LoginWebView.CoreWebView2.NavigationCompleted += (s, a) =>
            {
                LoadingPanel.Visibility = Visibility.Collapsed;
                LoadingRing.IsActive = false;
                if (a.IsSuccess)
                    App.Log.Log("Auth", $"Patreon login page loaded: {LoginWebView.CoreWebView2?.Source}");
                else
                    App.Log.Log("Auth", $"Patreon login navigation error: {a.WebErrorStatus}");
            };

            LoginWebView.Source = new Uri(AuthenticationService.PatreonLoginUrl);
            App.Log.Log("Auth", $"Navigating login WebView to {AuthenticationService.PatreonLoginUrl}");
        }
        catch (Exception ex)
        {
            App.Log.Log("Auth", $"Failed to initialize Patreon login WebView2: {ex.Message}");
            LoadingRing.IsActive = false;
            LoadingText.Text = $"Failed to initialize browser: {ex.Message}\n\nPlease ensure WebView2 Runtime is installed.";
        }
    }

    /// <summary>
    /// When user clicks "Done", extract ALL cookies from the WebView2 session
    /// and inject them into the AuthenticationService.
    /// </summary>
    private async void LoginDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        // Defer closing so we can do async work
        var deferral = args.GetDeferral();
        try
        {
            App.Log.Log("Auth", "Patreon login dialog: user clicked Done.");
            if (LoginWebView.CoreWebView2 != null)
            {
                var cookieManager = LoginWebView.CoreWebView2.CookieManager;

                // Query both hosts and merge to avoid missing auth cookies in some flows.
                var cookieMap = new Dictionary<string, (string Name, string Value, string Domain, string Path)>(StringComparer.OrdinalIgnoreCase);
                foreach (var origin in CookieOrigins)
                {
                    var cookies = await cookieManager.GetCookiesAsync(origin);
                    foreach (var cookie in cookies)
                    {
                        var key = $"{cookie.Name}|{cookie.Domain}|{cookie.Path}";
                        cookieMap[key] = (cookie.Name, cookie.Value, cookie.Domain, cookie.Path);
                    }
                }

                var cookieList = cookieMap.Values.ToList();
                ExtractedCookieCount = cookieList.Count;
                var uniqueCookieNames = cookieList.Select(c => c.Name)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Count();
                var hasSessionCookie = cookieList.Any(c =>
                    c.Name.Equals("session_id", StringComparison.OrdinalIgnoreCase) ||
                    c.Name.Equals("__Secure-session_id", StringComparison.OrdinalIgnoreCase));

                App.Log.Log(
                    "Auth",
                    $"Patreon cookies extracted: total={ExtractedCookieCount}, uniqueNames={uniqueCookieNames}, sessionCookie={hasSessionCookie}");

                if (cookieList.Count > 0)
                {
                    App.AuthService.InjectCookies(cookieList);
                    IsLoginSuccessful = true;
                }
                else
                {
                    IsLoginSuccessful = false;
                }
            }
            else
            {
                App.Log.Log("Auth", "Patreon login dialog: WebView2 core was not available.");
            }
        }
        catch (Exception ex)
        {
            App.Log.Log("Auth", $"Patreon cookie extraction failed: {ex.Message}");
            // If cookie extraction fails, IsLoginSuccessful stays false
        }
        finally
        {
            deferral.Complete();
        }
    }
}
