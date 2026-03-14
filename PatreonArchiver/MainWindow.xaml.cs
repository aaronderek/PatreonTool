using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using PatreonArchiver.Services;

namespace PatreonArchiver;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        this.InitializeComponent();
        this.AppWindow.Resize(new Windows.Graphics.SizeInt32(1280, 800));

        // Apply Mica backdrop for modern Windows 11 look
        this.SystemBackdrop = new MicaBackdrop { Kind = MicaKind.BaseAlt };

        // Extend content into title bar for a cleaner look
        this.ExtendsContentIntoTitleBar = true;
        this.SetTitleBar(AppTitleBar);

        ApplyLocalization();
        LocalizationService.LanguageChanged += ApplyLocalization;
    }

    private void ApplyLocalization()
    {
        this.Title = LocalizationService.Get(LocalizationService.AppTitle);
        TitleBarText.Text = LocalizationService.Get(LocalizationService.AppTitle);
    }
}
