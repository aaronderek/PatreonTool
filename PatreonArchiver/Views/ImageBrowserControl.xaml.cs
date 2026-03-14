using System.Diagnostics;
using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Automation;
using PatreonArchiver.Services;
using PatreonArchiver.ViewModels;
using Windows.Storage.Pickers;
using Windows.System;

namespace PatreonArchiver.Views;

public sealed partial class ImageBrowserControl : UserControl
{
    public ImageBrowserViewModel ViewModel { get; } = new();

    public event EventHandler? CloseRequested;

    public ImageBrowserControl()
    {
        this.InitializeComponent();
        ApplyLocalization();
        Unloaded += ImageBrowserControl_Unloaded;
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        LocalizationService.LanguageChanged += ApplyLocalization;
    }

    private void ApplyLocalization()
    {
        var L = (Func<string, string>)LocalizationService.Get;
        BackText.Text = L(LocalizationService.Back);
        OpenFolderText.Text = L(LocalizationService.OpenFolder);
        ChangeFolderText.Text = L(LocalizationService.ChangeFolder);
        EmptyFoldersText.Text = L(LocalizationService.NoImageFolders);
        EmptyImagesText.Text = L(LocalizationService.NoImagesFound);
        SortByFileNameItem.Content = L(LocalizationService.SortByFileName);
        SortByDownloadedTimeItem.Content = L(LocalizationService.SortByDownloadedTime);
        SortByPostTimeItem.Content = L(LocalizationService.SortByPostTime);
        SortAscendingItem.Content = L(LocalizationService.SortAscending);
        SortDescendingItem.Content = L(LocalizationService.SortDescending);
        IntervalBox.Header = L(LocalizationService.IntervalSeconds);
        RandomOrderCheckBox.Content = L(LocalizationService.RandomOrder);
        OpenCurrentImageFolderText.Text = L(LocalizationService.OpenInExplorer);
        ToolTipService.SetToolTip(OpenCurrentImageFolderButton, L(LocalizationService.OpenInExplorer));
        AutomationProperties.SetName(OpenCurrentImageFolderButton, L(LocalizationService.OpenInExplorer));
        ToolTipService.SetToolTip(SlideshowSettingsButton, L(LocalizationService.SlideshowSettings));
        AutomationProperties.SetName(SlideshowSettingsButton, L(LocalizationService.SlideshowSettings));
        ToolTipService.SetToolTip(OpenFolderButton, L(LocalizationService.OpenFolder));
        ToolTipService.SetToolTip(ChangeFolderButton, L(LocalizationService.ChangeFolder));
        ToolTipService.SetToolTip(PlayPauseButton, ViewModel.IsSlideshowPlaying ? L(LocalizationService.PauseSlideshow) : L(LocalizationService.PlaySlideshow));
        AutomationProperties.SetName(PlayPauseButton, ViewModel.IsSlideshowPlaying ? L(LocalizationService.PauseSlideshow) : L(LocalizationService.PlaySlideshow));
    }

    private void ImageBrowserControl_Unloaded(object sender, RoutedEventArgs e)
    {
        Unloaded -= ImageBrowserControl_Unloaded;
        ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
        LocalizationService.LanguageChanged -= ApplyLocalization;
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ImageBrowserViewModel.IsSlideshowPlaying))
            ApplyLocalization();
    }

    public async Task OpenAsync(string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath))
            return;

        if (string.Equals(ViewModel.RootPath, rootPath, StringComparison.OrdinalIgnoreCase) &&
            (ViewModel.ShowingFolders || ViewModel.ShowingGrid || ViewModel.ShowingViewer))
            return;

        await ViewModel.OpenAsync(rootPath);
    }

    public void Suspend()
    {
        ViewModel.SuspendInteractiveState();
    }

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        if (!ViewModel.GoBack())
            CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private async void ChangeFolderButton_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FolderPicker();
        picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
        picker.FileTypeFilter.Add("*");

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainAppWindow!);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

        var folder = await picker.PickSingleFolderAsync();
        if (folder != null)
        {
            await ViewModel.OpenAsync(folder.Path);
        }
    }

    private async void OpenFolderButton_Click(object sender, RoutedEventArgs e)
    {
        var path = ViewModel.CurrentFolderPath;
        if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
        {
            await Launcher.LaunchFolderPathAsync(path);
        }
    }

    private async void FolderItem_Click(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is BrowseFolder folder)
        {
            await ViewModel.NavigateToFolderAsync(folder);
        }
    }

    private void ImageItem_Click(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is BrowseImage img)
        {
            var index = ViewModel.Images.IndexOf(img);
            ViewModel.OpenImage(index);
            // Give FlipView focus so arrow keys work immediately
            ImageFlipView.Focus(FocusState.Programmatic);
        }
    }

    private void CloseViewer_Click(object sender, RoutedEventArgs e) =>
        ViewModel.CloseViewer();

    private void ViewerOverlay_Tapped(object sender, TappedRoutedEventArgs e)
    {
        ViewModel.IsViewerUiVisible = !ViewModel.IsViewerUiVisible;
    }

    private void BottomBar_Tapped(object sender, TappedRoutedEventArgs e)
    {
        e.Handled = true;
    }

    private void ToggleSlideshow_Click(object sender, RoutedEventArgs e) =>
        ToggleSlideshowAndRefreshUi();

    private void SortComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ViewModel.SortMode = SortComboBox.SelectedIndex switch
        {
            1 => ImageSortMode.DownloadTime,
            2 => ImageSortMode.PostTime,
            _ => ImageSortMode.FileName
        };
    }

    private void SortDirectionComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ViewModel.SortDirection = SortDirectionComboBox.SelectedIndex switch
        {
            1 => ImageSortDirection.Descending,
            _ => ImageSortDirection.Ascending
        };
    }

    private async void OpenCurrentImageFolderButton_Click(object sender, RoutedEventArgs e)
    {
        var filePath = ViewModel.CurrentImagePath;
        if (string.IsNullOrWhiteSpace(filePath))
            return;

        try
        {
            if (File.Exists(filePath))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"/select,\"{filePath}\"",
                    UseShellExecute = true
                });
                return;
            }

            var folderPath = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(folderPath) && Directory.Exists(folderPath))
            {
                await Launcher.LaunchFolderPathAsync(folderPath);
            }
        }
        catch
        {
            // Ignore launch failures.
        }
    }

    private void ImageFlipView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var fv = (FlipView)sender;
        if (fv.SelectedIndex >= 0)
        {
            ViewModel.OnFlipViewIndexChanged(fv.SelectedIndex);
        }
    }

    private void ViewerOverlay_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Escape:
                ViewModel.CloseViewer();
                e.Handled = true;
                break;
            case VirtualKey.Space:
                ToggleSlideshowAndRefreshUi();
                e.Handled = true;
                break;
            case VirtualKey.Left:
                ViewModel.PrevImage();
                e.Handled = true;
                break;
            case VirtualKey.Right:
                ViewModel.NextImage();
                e.Handled = true;
                break;
            case VirtualKey.Home:
                ViewModel.OpenImage(0);
                e.Handled = true;
                break;
            case VirtualKey.End:
                ViewModel.OpenImage(Math.Max(0, ViewModel.Images.Count - 1));
                e.Handled = true;
                break;
        }
    }

    private void ToggleSlideshowAndRefreshUi()
    {
        ViewModel.ToggleSlideshow();
        ApplyLocalization();
    }
}
