using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using PatreonArchiver.Services;
using PatreonArchiver.ViewModels;

namespace PatreonArchiver.Views;

public sealed partial class ShellPage : UserControl
{
    public MainViewModel ViewModel { get; } = new();

    private NavigationViewItem? _currentSectionItem;
    private bool _suppressShellSelection;

    public ShellPage()
    {
        InitializeComponent();

        ShellNavigationView.Header = null;
        ApplyLocalization();
        ImageBrowser.CloseRequested += ImageBrowser_CloseRequested;
        ImageBrowser.ViewModel.PropertyChanged += ImageBrowserViewModel_PropertyChanged;
        Loaded += ShellPage_Loaded;
        Unloaded += ShellPage_Unloaded;
        LocalizationService.LanguageChanged += ApplyLocalization;
    }

    private async void ShellPage_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateFilterScrollHint();

        if (_currentSectionItem is null)
            await SelectSectionAsync(QueueNavItem);
    }

    private void ShellPage_Unloaded(object sender, RoutedEventArgs e)
    {
        ImageBrowser.CloseRequested -= ImageBrowser_CloseRequested;
        ImageBrowser.ViewModel.PropertyChanged -= ImageBrowserViewModel_PropertyChanged;
        Loaded -= ShellPage_Loaded;
        Unloaded -= ShellPage_Unloaded;
        LocalizationService.LanguageChanged -= ApplyLocalization;
    }

    private void ApplyLocalization()
    {
        var L = (Func<string, string>)LocalizationService.Get;

        QueueNavItem.Content = L(LocalizationService.QueueSection);
        LibraryNavItem.Content = L(LocalizationService.LibrarySection);

        AppTitleText.Text = L(LocalizationService.AppTitle);
        AppSubtitleText.Text = L(LocalizationService.AppSubtitle);

        LoginButtonText.Text = L(LocalizationService.LoginViaBrowser);
        ToolTipService.SetToolTip(AccountOptionsButton, L(LocalizationService.AccountOptions));
        SwitchAccountMenuItem.Text = L(LocalizationService.SwitchAddAccount);
        LogoutMenuItem.Text = L(LocalizationService.Logout);

        AddCreatorUrlText.Text = L(LocalizationService.AddCreatorUrl);
        ManualCreatorUrlTextBox.PlaceholderText = L(LocalizationService.AddCreatorPlaceholder);
        ToolTipService.SetToolTip(AddCreatorButton, L(LocalizationService.AddCreatorTooltip));
        AutomationProperties.SetName(AddCreatorButton, L(LocalizationService.AddCreatorTooltip));
        LoadPledgesText.Text = L(LocalizationService.LoadMyPledges);

        ViewDownloadedText.Text = L(LocalizationService.ViewDownloaded);
        ToolTipService.SetToolTip(ViewDownloadedButton, L(LocalizationService.ViewDownloaded));

        FetchPostsButton.Label = L(LocalizationService.FetchPosts);
        StartDownloadButton.Label = L(LocalizationService.StartDownload);
        CancelDownloadButton.Label = L(LocalizationService.Cancel);
        LogButton.Label = L(LocalizationService.Log);
        ToolTipService.SetToolTip(LogButton, L(LocalizationService.ViewLog));

        FromDateText.Text = L(LocalizationService.From);
        ToDateText.Text = L(LocalizationService.To);
        ImagesCheckBox.Content = L(LocalizationService.Images);
        VideosCheckBox.Content = L(LocalizationService.Videos);
        AudioCheckBox.Content = L(LocalizationService.Audio);
        AttachmentsCheckBox.Content = L(LocalizationService.Attachments);
        DeselectCoverPhotoCheckBox.Content = L(LocalizationService.DeselectCoverPhoto);
        ToolTipService.SetToolTip(FilterScrollHintButton, L(LocalizationService.ShowMoreFilters));
        AutomationProperties.SetName(FilterScrollHintButton, L(LocalizationService.ShowMoreFilters));
        ToolTipService.SetToolTip(AccountOptionsButton, L(LocalizationService.AccountOptions));
        AutomationProperties.SetName(AccountOptionsButton, L(LocalizationService.AccountOptions));

        FileNameHeader.Text = L(LocalizationService.FileName);
        SourcePostHeader.Text = L(LocalizationService.SourcePost);
        ProgressHeader.Text = L(LocalizationService.Progress);
        StatusHeader.Text = L(LocalizationService.Status);

        NoFilesQueuedText.Text = L(LocalizationService.NoFilesQueued);
        SelectCreatorHintText.Text = L(LocalizationService.SelectCreatorHint);
    }

    private async Task SelectSectionAsync(NavigationViewItem item)
    {
        _currentSectionItem = item;

        if (!ReferenceEquals(ShellNavigationView.SelectedItem, item))
        {
            _suppressShellSelection = true;
            ShellNavigationView.SelectedItem = item;
            _suppressShellSelection = false;
        }

        var showingLibrary = ReferenceEquals(item, LibraryNavItem);
        QueueWorkspace.Visibility = showingLibrary ? Visibility.Collapsed : Visibility.Visible;
        ImageBrowser.Visibility = showingLibrary ? Visibility.Visible : Visibility.Collapsed;

        if (showingLibrary)
            await ImageBrowser.OpenAsync(ViewModel.DownloadPath);
        else
            ImageBrowser.Suspend();

        UpdateNavigationPaneState();
    }

    private async void ShellNavigationView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (_suppressShellSelection)
            return;

        if (args.IsSettingsSelected)
        {
            _suppressShellSelection = true;
            sender.SelectedItem = _currentSectionItem;
            _suppressShellSelection = false;
            await ShowSettingsDialogAsync();
            return;
        }

        if (args.SelectedItemContainer is NavigationViewItem item)
            await SelectSectionAsync(item);
    }

    private async Task RunLoginFlowAsync()
    {
        ViewModel.IsLoggingIn = true;
        App.Log.Log("Auth", "Starting Patreon login flow.");

        try
        {
            var loginDialog = new LoginDialog
            {
                XamlRoot = XamlRoot
            };

            var result = await loginDialog.ShowAsync();
            App.Log.Log(
                "Auth",
                $"Patreon login dialog closed: result={result}, extractedCookies={loginDialog.ExtractedCookieCount}");

            if (result == ContentDialogResult.Primary && loginDialog.IsLoginSuccessful)
            {
                ViewModel.StatusMessage = LocalizationService.Get(LocalizationService.VerifyingLogin);
                var userName = await App.AuthService.VerifyIdentityAsync();
                if (userName is not null)
                {
                    ViewModel.IsLoggedIn = true;
                    ViewModel.LoggedInUserName = userName;
                    ViewModel.LoggedInUserAvatarUrl = App.AuthService.UserAvatarUrl;
                    ViewModel.StatusMessage = string.Format(LocalizationService.Get(LocalizationService.WelcomeUser), userName);
                    ViewModel.SaveSession();
                    App.Log.Log("Auth", $"Login success. User={userName}");
                }
                else if (App.AuthService.IsAuthenticated)
                {
                    // Keep session cookies for unstable networks where the verify endpoint may fail temporarily.
                    ViewModel.IsLoggedIn = true;
                    ViewModel.LoggedInUserName = string.Empty;
                    ViewModel.LoggedInUserAvatarUrl = App.AuthService.UserAvatarUrl;
                    ViewModel.StatusMessage = LocalizationService.Get(LocalizationService.LoggedInNoName);
                    ViewModel.SaveSession();
                    App.Log.Log("Auth", "Identity verification failed, but auth cookies exist. Session persisted for retry.");
                }
                else
                {
                    ResetLoginState();
                    ViewModel.StatusMessage = LocalizationService.Get(LocalizationService.LoginVerificationFailed);
                    App.Log.Log("Auth", "Login failed: no usable authentication cookies after verification failure.");
                }
            }
            else if (result == ContentDialogResult.Primary)
            {
                ResetLoginState();
                ViewModel.StatusMessage = LocalizationService.Get(LocalizationService.LoginVerificationFailed);
                App.Log.Log("Auth", "Login failed: Done clicked but no cookies extracted.");
            }
            else
            {
                App.Log.Log("Auth", "Login cancelled by user.");
            }
        }
        catch (Exception ex)
        {
            ResetLoginState();
            ViewModel.StatusMessage = LocalizationService.Get(LocalizationService.LoginVerificationFailed);
            App.Log.Log("Auth", $"Login flow exception: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            ViewModel.IsLoggingIn = false;
        }
    }

    private async void LoginButton_Click(object sender, RoutedEventArgs e)
    {
        await RunLoginFlowAsync();
    }

    private async void SwitchAccountButton_Click(object sender, RoutedEventArgs e)
    {
        App.Log.Log("Auth", "Switch account requested.");
        await ClearWebView2CookiesAsync();
        await RunLoginFlowAsync();
    }

    private async void LogoutButton_Click(object sender, RoutedEventArgs e)
    {
        App.Log.Log("Auth", "Logout requested.");
        await ClearWebView2CookiesAsync();

        ResetLoginState();
        ViewModel.SelectedCreator = null;
        ViewModel.Creators.Clear();
        ViewModel.DownloadItems.Clear();

        App.Settings.PatreonCookies = null;
        App.Settings.LoggedInUserName = null;
        App.Settings.LoggedInUserAvatarUrl = null;
        App.Settings.SelectedCreatorCampaignId = null;
        App.Settings.SavedCreators = null;
        App.Settings.Save();

        ViewModel.StatusMessage = LocalizationService.Get(LocalizationService.LoggedOut);
        App.Log.Log("Auth", "Logout completed. Local auth session cleared.");
    }

    private void ResetLoginState()
    {
        App.AuthService.Logout();
        ViewModel.IsLoggedIn = false;
        ViewModel.LoggedInUserName = string.Empty;
        ViewModel.LoggedInUserAvatarUrl = null;
    }

    private static async Task ClearWebView2CookiesAsync()
    {
        try
        {
            var userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PatreonArchiver",
                "WebView2Data_Patreon");

            if (!Directory.Exists(userDataFolder))
                return;

            var cookieFiles = Directory.GetFiles(userDataFolder, "Cookies*", SearchOption.AllDirectories);
            var deleted = 0;
            foreach (var file in cookieFiles)
            {
                try
                {
                    File.Delete(file);
                    deleted++;
                }
                catch
                {
                    // Best-effort cleanup.
                }
            }

            App.Log.Log("Auth", $"WebView2 cookie cleanup complete. Deleted files: {deleted}");

            await Task.CompletedTask;
        }
        catch
        {
            App.Log.Log("Auth", "WebView2 cookie cleanup failed unexpectedly.");
            // Best-effort cleanup.
        }
    }

    private async Task ShowSettingsDialogAsync()
    {
        var settingsDialog = new SettingsDialog(ViewModel)
        {
            XamlRoot = XamlRoot
        };

        await settingsDialog.ShowAsync();

        if (_currentSectionItem == LibraryNavItem)
            await ImageBrowser.OpenAsync(ViewModel.DownloadPath);
    }

    private async void ViewDownloadedButton_Click(object sender, RoutedEventArgs e)
    {
        await SelectSectionAsync(LibraryNavItem);
    }

    private async void ImageBrowser_CloseRequested(object? sender, EventArgs e)
    {
        await SelectSectionAsync(QueueNavItem);
    }

    private async void LogButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new LogDialog
        {
            XamlRoot = XamlRoot
        };

        await dialog.ShowAsync();
    }

    private void ImageBrowserViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ImageBrowserViewModel.ShowingViewer))
            UpdateNavigationPaneState();
    }

    private void FilterScrollViewer_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
    {
        UpdateFilterScrollHint();
    }

    private void FilterScrollViewer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateFilterScrollHint();
    }

    private void UpdateFilterScrollHint()
    {
        var sv = FilterScrollViewer;
        if (sv is null)
            return;

        var hasOverflow = sv.ScrollableWidth > 0;
        FilterScrollHintButton.Visibility = hasOverflow ? Visibility.Visible : Visibility.Collapsed;

        if (!hasOverflow)
            return;

        var atEnd = sv.HorizontalOffset >= sv.ScrollableWidth - 1;
        FilterScrollHintIcon.Glyph = atEnd ? "\uE76B" : "\uE76C";
        ToolTipService.SetToolTip(
            FilterScrollHintButton,
            atEnd
                ? LocalizationService.Get(LocalizationService.ScrollBack)
                : LocalizationService.Get(LocalizationService.ShowMoreFilters));
    }

    private void FilterScrollHint_Click(object sender, RoutedEventArgs e)
    {
        var sv = FilterScrollViewer;
        if (sv is null)
            return;

        var atEnd = sv.HorizontalOffset >= sv.ScrollableWidth - 1;
        sv.ChangeView(atEnd ? 0 : sv.ScrollableWidth, null, null);
    }

    private void UpdateNavigationPaneState()
    {
        var hidePaneForViewer = ReferenceEquals(_currentSectionItem, LibraryNavItem)
            && ImageBrowser.ViewModel.ShowingViewer;

        ShellNavigationView.IsPaneVisible = !hidePaneForViewer;
    }
}
