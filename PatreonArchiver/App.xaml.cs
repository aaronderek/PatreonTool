using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using PatreonArchiver.Services;
using PatreonArchiver.ViewModels;
using PatreonArchiver.Views;

namespace PatreonArchiver;

public partial class App : Application
{
    // --- Singleton services ---
    public static AuthenticationService AuthService { get; } = new();
    public static PatreonApiService ApiService { get; } = new();
    public static DownloadManager DownloadMgr { get; } = new();
    public static SettingsService Settings { get; } = new();
    public static LogService Log { get; } = new();

    private Window? _window;

    public App()
    {
        this.InitializeComponent();
        Settings.Load();
        LocalizationService.SetLanguage(Settings.Language);
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _window.Activate();
    }

    public static Window? MainAppWindow => ((App)Current)._window;
}
