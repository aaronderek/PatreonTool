using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PatreonArchiver.Services;
using PatreonArchiver.ViewModels;
using Windows.Storage.Pickers;

namespace PatreonArchiver.Views;

public sealed partial class SettingsDialog : ContentDialog
{
    private static readonly string[] OpenSourceLibraries =
    [
        "Windows App SDK / WinUI 3 (1.8.260209005)",
        "CommunityToolkit.Mvvm (8.4.0)",
        "HtmlAgilityPack (1.11.72)",
        "MegaApiClient (1.10.5)",
        "Newtonsoft.Json (13.0.4)",
        "Microsoft.Web.WebView2"
    ];

    private readonly MainViewModel _viewModel;
    private readonly string _displayVersion;
    private bool _showingChildDialog;

    public SettingsDialog(MainViewModel viewModel)
    {
        _viewModel = viewModel;
        _displayVersion = GetDisplayVersion();

        InitializeComponent();
        LoadFromViewModel();
        ApplyLocalization();

        PrimaryButtonClick += SettingsDialog_PrimaryButtonClick;
        Closed += SettingsDialog_Closed;
        LocalizationService.LanguageChanged += ApplyLocalization;
    }

    private void SettingsDialog_Closed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        if (_showingChildDialog)
            return;

        LocalizationService.LanguageChanged -= ApplyLocalization;
        PrimaryButtonClick -= SettingsDialog_PrimaryButtonClick;
        Closed -= SettingsDialog_Closed;
    }

    private void LoadFromViewModel()
    {
        DownloadPathBox.Text = _viewModel.DownloadPath;
        ConcurrencyBox.Value = _viewModel.MaxConcurrency;
        MegaEmailBox.Text = _viewModel.MegaEmail ?? string.Empty;
        MegaPasswordBox.Password = _viewModel.MegaPassword ?? string.Empty;
        ProxyServerBox.Text = _viewModel.ProxyServer ?? string.Empty;
        ProxyUsernameBox.Text = _viewModel.ProxyUsername ?? string.Empty;
        ProxyPasswordBox.Password = _viewModel.ProxyPassword ?? string.Empty;
        ProxyBypassLocalCheckBox.IsChecked = _viewModel.ProxyBypassLocal;
        SetProxyModeSelection(_viewModel.ProxyMode);
        UpdateManualProxyVisibility();
    }

    private void ApplyLocalization()
    {
        var L = (Func<string, string>)LocalizationService.Get;

        Title = L(LocalizationService.SettingsTitle);
        PrimaryButtonText = L(LocalizationService.Save);
        CloseButtonText = L(LocalizationService.Cancel);

        LanguageHeaderText.Text = L(LocalizationService.Language);
        ToggleLanguageButtonText.Text = L(LocalizationService.Language);
        LanguageValueText.Text = LocalizationService.IsChinese ? "\u4e2d\u6587" : "English";

        DownloadPathHeaderText.Text = L(LocalizationService.DownloadPath);
        DownloadPathBox.PlaceholderText = L(LocalizationService.SelectDownloadDir);
        BrowseButtonText.Text = L(LocalizationService.Browse);

        ConcurrencyBox.Header = L(LocalizationService.MaxConcurrentDownloads);

        MegaSectionText.Text = L(LocalizationService.MegaIntegration);
        MegaEmailBox.Header = L(LocalizationService.Email);
        MegaPasswordBox.Header = L(LocalizationService.Password);
        MegaPasswordBox.PlaceholderText = L(LocalizationService.EnterPassword);

        ProxySectionText.Text = L(LocalizationService.NetworkProxy);
        ProxyModeBox.Header = L(LocalizationService.ProxyMode);
        ProxyModeSystemItem.Content = L(LocalizationService.ProxyModeSystem);
        ProxyModeDirectItem.Content = L(LocalizationService.ProxyModeDirect);
        ProxyModeManualItem.Content = L(LocalizationService.ProxyModeManual);
        ProxyServerBox.Header = L(LocalizationService.ProxyServer);
        ProxyServerBox.PlaceholderText = L(LocalizationService.ProxyServerPlaceholder);
        ProxyUsernameBox.Header = L(LocalizationService.ProxyUsernameOptional);
        ProxyPasswordBox.Header = L(LocalizationService.ProxyPasswordOptional);
        ProxyBypassLocalCheckBox.Content = L(LocalizationService.BypassLocalAddresses);
        ProxyHintText.Text = L(LocalizationService.ProxyHint);

        DropboxSectionText.Text = L(LocalizationService.DropboxIntegration);
        DropboxStatusText.Text = _viewModel.IsDropboxLoggedIn
            ? L(LocalizationService.LoggedInToDropbox)
            : L(LocalizationService.NotLoggedIn);
        DropboxLoginButtonText.Text = _viewModel.IsDropboxLoggedIn
            ? L(LocalizationService.ReLoginToDropbox)
            : L(LocalizationService.LoginToDropbox);

        AboutSectionText.Text = L(LocalizationService.About);
        VersionText.Text = string.Format(L(LocalizationService.VersionFormat), _displayVersion);
        CopyrightText.Text = L(LocalizationService.CopyrightLine);
        OpenSourceHeaderText.Text = L(LocalizationService.OpenSourceLibraries);
        OpenSourceLibrariesText.Text = string.Join(Environment.NewLine, OpenSourceLibraries);

        UpdateManualProxyVisibility();
    }

    private async void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FolderPicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary
        };
        picker.FileTypeFilter.Add("*");

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainAppWindow!);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

        var folder = await picker.PickSingleFolderAsync();
        if (folder is not null)
            DownloadPathBox.Text = folder.Path;
    }

    private void ToggleLanguageButton_Click(object sender, RoutedEventArgs e)
    {
        var newLang = LocalizationService.IsChinese
            ? LocalizationService.LangEnglish
            : LocalizationService.LangChinese;

        App.Settings.Language = newLang;
        App.Settings.Save();
        LocalizationService.SetLanguage(newLang);
    }

    private void ProxyModeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateManualProxyVisibility();
    }

    private async void DropboxLoginButton_Click(object sender, RoutedEventArgs e)
    {
        var dropboxDialog = new DropboxLoginDialog
        {
            XamlRoot = XamlRoot
        };

        _showingChildDialog = true;
        Hide();

        var result = await dropboxDialog.ShowAsync();
        if (result == ContentDialogResult.Primary && dropboxDialog.IsLoginSuccessful)
            _viewModel.DropboxCookies = dropboxDialog.CookieHeaderValue;

        _showingChildDialog = false;
        ApplyLocalization();
        await ShowAsync();
    }

    private void SettingsDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        _viewModel.DownloadPath = DownloadPathBox.Text;
        _viewModel.MaxConcurrency = (int)ConcurrencyBox.Value;
        _viewModel.MegaEmail = string.IsNullOrWhiteSpace(MegaEmailBox.Text) ? null : MegaEmailBox.Text;
        _viewModel.MegaPassword = string.IsNullOrWhiteSpace(MegaPasswordBox.Password) ? null : MegaPasswordBox.Password;
        _viewModel.ProxyMode = GetSelectedProxyMode();
        _viewModel.ProxyServer = string.IsNullOrWhiteSpace(ProxyServerBox.Text) ? null : ProxyServerBox.Text.Trim();
        _viewModel.ProxyUsername = string.IsNullOrWhiteSpace(ProxyUsernameBox.Text) ? null : ProxyUsernameBox.Text.Trim();
        _viewModel.ProxyPassword = string.IsNullOrWhiteSpace(ProxyPasswordBox.Password) ? null : ProxyPasswordBox.Password;
        _viewModel.ProxyBypassLocal = ProxyBypassLocalCheckBox.IsChecked == true;
        _viewModel.SaveSettingsCommand.Execute(null);
    }

    private string GetSelectedProxyMode()
    {
        if (ProxyModeBox.SelectedItem is ComboBoxItem item && item.Tag is string modeTag)
            return SettingsService.NormalizeProxyMode(modeTag);

        return SettingsService.ProxyModeSystem;
    }

    private void SetProxyModeSelection(string? mode)
    {
        var normalized = SettingsService.NormalizeProxyMode(mode);
        foreach (var item in ProxyModeBox.Items)
        {
            if (item is not ComboBoxItem comboItem || comboItem.Tag is not string modeTag)
                continue;

            if (!string.Equals(modeTag, normalized, StringComparison.OrdinalIgnoreCase))
                continue;

            ProxyModeBox.SelectedItem = comboItem;
            return;
        }

        ProxyModeBox.SelectedItem = ProxyModeSystemItem;
    }

    private void UpdateManualProxyVisibility()
    {
        var isManual = string.Equals(
            GetSelectedProxyMode(),
            SettingsService.ProxyModeManual,
            StringComparison.OrdinalIgnoreCase);
        ManualProxyPanel.Visibility = isManual ? Visibility.Visible : Visibility.Collapsed;
    }

    private static string GetDisplayVersion()
    {
        var ver = typeof(App).Assembly.GetName().Version;
        if (ver is null)
            return "1.2.0";

        // Display as major.minor.build (e.g. 1.2.0)
        return $"{ver.Major}.{Math.Max(ver.Minor, 0)}.{Math.Max(ver.Build, 0)}";
    }
}
