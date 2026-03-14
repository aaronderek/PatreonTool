using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PatreonArchiver.Services;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.System;

namespace PatreonArchiver.Views;

public sealed partial class LogDialog : ContentDialog
{
    public LogDialog()
    {
        InitializeComponent();
        ApplyLocalization();
        RefreshLogText();

        Loaded += LogDialog_Loaded;
        Closed += LogDialog_Closed;
        LocalizationService.LanguageChanged += ApplyLocalization;
    }

    private void LogDialog_Loaded(object sender, RoutedEventArgs e)
    {
        ScrollToBottom();
    }

    private void LogDialog_Closed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        LocalizationService.LanguageChanged -= ApplyLocalization;
        Loaded -= LogDialog_Loaded;
        Closed -= LogDialog_Closed;
    }

    private void ApplyLocalization()
    {
        var L = (Func<string, string>)LocalizationService.Get;

        Title = L(LocalizationService.Log);
        CloseButtonText = L(LocalizationService.Close);
        CopyButtonText.Text = L(LocalizationService.CopyToClipboard);
        ClearButtonText.Text = L(LocalizationService.ClearLog);
        OpenFileButtonText.Text = L(LocalizationService.OpenLogFile);
        LogFilePathText.Text = string.Format(L(LocalizationService.LogFile), App.Log.LogFilePath);
    }

    private void RefreshLogText()
    {
        var L = (Func<string, string>)LocalizationService.Get;
        var logText = App.Log.GetAll();
        LogTextBlock.Text = string.IsNullOrWhiteSpace(logText)
            ? L(LocalizationService.NoLogEntries)
            : logText;

        CopyButtonIcon.Glyph = "\uE8C8";
        CopyButtonText.Text = L(LocalizationService.CopyToClipboard);
    }

    private void ScrollToBottom()
    {
        DispatcherQueue.TryEnqueue(() =>
            LogScrollViewer.ChangeView(null, LogScrollViewer.ScrollableHeight, null, true));
    }

    private void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        var dp = new DataPackage();
        dp.SetText(LogTextBlock.Text);
        Clipboard.SetContent(dp);

        CopyButtonIcon.Glyph = "\uE73E";
        CopyButtonText.Text = LocalizationService.Get(LocalizationService.Copied);
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        App.Log.Clear();
        LogTextBlock.Text = LocalizationService.Get(LocalizationService.LogCleared);
    }

    private async void OpenFileButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(App.Log.LogFilePath);
            await Launcher.LaunchFileAsync(file);
        }
        catch
        {
            // Ignore launch failures.
        }
    }
}
