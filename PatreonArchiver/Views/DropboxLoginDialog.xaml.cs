using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using PatreonArchiver.Services;

namespace PatreonArchiver.Views;

/// <summary>
/// ContentDialog containing a WebView2 that loads the Dropbox login page.
/// When the user clicks Done, cookies are extracted and returned as a header string
/// for use when downloading Dropbox shared links.
/// </summary>
public sealed partial class DropboxLoginDialog : ContentDialog
{
    public bool IsLoginSuccessful { get; private set; }

    /// <summary>
    /// Cookie header string for Dropbox (e.g. "t=abc; jar=xyz; ...").
    /// </summary>
    public string? CookieHeaderValue { get; private set; }

    private static readonly string WebView2UserDataFolder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                      "PatreonArchiver", "WebView2Data_Dropbox");

    public DropboxLoginDialog()
    {
        Directory.CreateDirectory(WebView2UserDataFolder);
        Environment.SetEnvironmentVariable("WEBVIEW2_USER_DATA_FOLDER", WebView2UserDataFolder);

        this.InitializeComponent();

        this.Title = LocalizationService.Get(LocalizationService.LoginToDropboxTitle);
        this.PrimaryButtonText = LocalizationService.Get(LocalizationService.Done);
        this.CloseButtonText = LocalizationService.Get(LocalizationService.Cancel);
        LoadingText.Text = LocalizationService.Get(LocalizationService.LoadingDropboxLogin);
        this.Loaded += DropboxLoginDialog_Loaded;
        this.PrimaryButtonClick += DropboxLoginDialog_PrimaryButtonClick;
    }

    private async void DropboxLoginDialog_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            App.Log.Log("Dropbox", "Initializing Dropbox login WebView2.");
            var envOptions = ProxyConfigurationService.CreateWebView2EnvironmentOptions(
                App.Settings,
                App.Log,
                scope: "DropboxLogin");
            var env = await CoreWebView2Environment.CreateWithOptionsAsync(
                browserExecutableFolder: null,
                userDataFolder: WebView2UserDataFolder,
                options: envOptions);
            await DropboxWebView.EnsureCoreWebView2Async(env);

            DropboxWebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            DropboxWebView.CoreWebView2.Settings.IsStatusBarEnabled = false;

            DropboxWebView.CoreWebView2.NavigationCompleted += (s, a) =>
            {
                LoadingPanel.Visibility = Visibility.Collapsed;
                LoadingRing.IsActive = false;
                if (a.IsSuccess)
                    App.Log.Log("Dropbox", $"Dropbox login page loaded: {DropboxWebView.CoreWebView2?.Source}");
                else
                    App.Log.Log("Dropbox", $"Dropbox login navigation error: {a.WebErrorStatus}");
            };

            DropboxWebView.Source = new Uri("https://www.dropbox.com/login");
        }
        catch (Exception ex)
        {
            App.Log.Log("Dropbox", $"Failed to initialize Dropbox login WebView2: {ex.Message}");
            LoadingRing.IsActive = false;
            LoadingText.Text = $"Failed to initialize browser: {ex.Message}\n\nPlease ensure WebView2 Runtime is installed.";
        }
    }

    /// <summary>
    /// When user clicks "Done", extract ALL cookies from the WebView2 session
    /// for dropbox.com and build a Cookie header string.
    /// </summary>
    private async void DropboxLoginDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var deferral = args.GetDeferral();
        try
        {
            App.Log.Log("Dropbox", "Dropbox login dialog: user clicked Done.");
            if (DropboxWebView.CoreWebView2 != null)
            {
                var cookieManager = DropboxWebView.CoreWebView2.CookieManager;

                // Get all cookies for dropbox.com
                var allCookies = await cookieManager.GetCookiesAsync("https://www.dropbox.com");

                var parts = new List<string>();
                foreach (var cookie in allCookies)
                {
                    parts.Add($"{cookie.Name}={cookie.Value}");
                }

                if (parts.Count > 0)
                {
                    CookieHeaderValue = string.Join("; ", parts);
                    IsLoginSuccessful = true;
                }

                App.Log.Log("Dropbox", $"Dropbox cookies extracted: {parts.Count}");
            }
        }
        catch (Exception ex)
        {
            App.Log.Log("Dropbox", $"Dropbox cookie extraction failed: {ex.Message}");
            // If cookie extraction fails, IsLoginSuccessful stays false
        }
        finally
        {
            deferral.Complete();
        }
    }
}
