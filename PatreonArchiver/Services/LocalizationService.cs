namespace PatreonArchiver.Services;

/// <summary>
/// Provides localized strings for the application UI.
/// Supports English (en) and Chinese (zh-CN).
/// </summary>
public static class LocalizationService
{
    public const string LangEnglish = "en";
    public const string LangChinese = "zh-CN";

    private static string _currentLanguage = LangEnglish;

    public static string CurrentLanguage
    {
        get => _currentLanguage;
        set => _currentLanguage = value == LangChinese ? LangChinese : LangEnglish;
    }

    public static bool IsChinese => _currentLanguage == LangChinese;

    /// <summary>
    /// Event raised when the language changes. Views should refresh their UI text.
    /// </summary>
    public static event Action? LanguageChanged;

    public static void SetLanguage(string lang)
    {
        if (lang == _currentLanguage)
            return;

        CurrentLanguage = lang;
        LanguageChanged?.Invoke();
    }

    public static string Get(string key)
    {
        var dict = _currentLanguage == LangChinese ? ZhCN : En;
        return dict.TryGetValue(key, out var value) ? value : key;
    }

    // String keys

    // App title
    public const string AppTitle = "AppTitle";
    public const string AppSubtitle = "AppSubtitle";

    // Auth
    public const string LoginViaBrowser = "LoginViaBrowser";
    public const string AccountOptions = "AccountOptions";
    public const string SwitchAddAccount = "SwitchAddAccount";
    public const string Logout = "Logout";

    // Creator
    public const string AddCreatorUrl = "AddCreatorUrl";
    public const string AddCreatorPlaceholder = "AddCreatorPlaceholder";
    public const string AddCreatorTooltip = "AddCreatorTooltip";
    public const string LoadMyPledges = "LoadMyPledges";

    // Toolbar
    public const string FetchPosts = "FetchPosts";
    public const string StartDownload = "StartDownload";
    public const string Cancel = "Cancel";
    public const string ViewLog = "ViewLog";
    public const string Log = "Log";
    public const string QueueSection = "QueueSection";
    public const string LibrarySection = "LibrarySection";

    // Filters
    public const string From = "From";
    public const string To = "To";
    public const string Images = "Images";
    public const string Videos = "Videos";
    public const string Audio = "Audio";
    public const string Attachments = "Attachments";
    public const string DeselectCoverPhoto = "DeselectCoverPhoto";
    public const string ShowMoreFilters = "ShowMoreFilters";
    public const string ScrollBack = "ScrollBack";

    // Download queue headers
    public const string FileName = "FileName";
    public const string SourcePost = "SourcePost";
    public const string Progress = "Progress";
    public const string Status = "Status";

    // Empty state
    public const string NoFilesQueued = "NoFilesQueued";
    public const string SelectCreatorHint = "SelectCreatorHint";

    // Bottom buttons
    public const string ViewDownloaded = "ViewDownloaded";
    public const string Settings = "Settings";

    // Settings dialog
    public const string SettingsTitle = "SettingsTitle";
    public const string Save = "Save";
    public const string DownloadPath = "DownloadPath";
    public const string SelectDownloadDir = "SelectDownloadDir";
    public const string Browse = "Browse";
    public const string MaxConcurrentDownloads = "MaxConcurrentDownloads";
    public const string MegaIntegration = "MegaIntegration";
    public const string Email = "Email";
    public const string Password = "Password";
    public const string EnterPassword = "EnterPassword";
    public const string DropboxIntegration = "DropboxIntegration";
    public const string LoggedInToDropbox = "LoggedInToDropbox";
    public const string NotLoggedIn = "NotLoggedIn";
    public const string LoginToDropbox = "LoginToDropbox";
    public const string ReLoginToDropbox = "ReLoginToDropbox";
    public const string Language = "Language";
    public const string NetworkProxy = "NetworkProxy";
    public const string ProxyMode = "ProxyMode";
    public const string ProxyModeSystem = "ProxyModeSystem";
    public const string ProxyModeDirect = "ProxyModeDirect";
    public const string ProxyModeManual = "ProxyModeManual";
    public const string ProxyServer = "ProxyServer";
    public const string ProxyServerPlaceholder = "ProxyServerPlaceholder";
    public const string ProxyUsernameOptional = "ProxyUsernameOptional";
    public const string ProxyPasswordOptional = "ProxyPasswordOptional";
    public const string BypassLocalAddresses = "BypassLocalAddresses";
    public const string ProxyHint = "ProxyHint";
    public const string About = "About";
    public const string VersionFormat = "VersionFormat";
    public const string CopyrightLine = "CopyrightLine";
    public const string OpenSourceLibraries = "OpenSourceLibraries";

    // Log dialog
    public const string CopyToClipboard = "CopyToClipboard";
    public const string Copied = "Copied";
    public const string ClearLog = "ClearLog";
    public const string OpenLogFile = "OpenLogFile";
    public const string LogFile = "LogFile";
    public const string NoLogEntries = "NoLogEntries";
    public const string LogCleared = "LogCleared";
    public const string Close = "Close";

    // Login dialog
    public const string LoginToPatreon = "LoginToPatreon";
    public const string Done = "Done";
    public const string LoadingPatreonLogin = "LoadingPatreonLogin";

    // Dropbox login dialog
    public const string LoginToDropboxTitle = "LoginToDropboxTitle";
    public const string LoadingDropboxLogin = "LoadingDropboxLogin";

    // Image browser
    public const string Back = "Back";
    public const string OpenFolder = "OpenFolder";
    public const string ChangeFolder = "ChangeFolder";
    public const string NoImageFolders = "NoImageFolders";
    public const string NoImagesFound = "NoImagesFound";
    public const string SortByFileName = "SortByFileName";
    public const string SortByDownloadedTime = "SortByDownloadedTime";
    public const string SortByPostTime = "SortByPostTime";
    public const string SortAscending = "SortAscending";
    public const string SortDescending = "SortDescending";
    public const string IntervalSeconds = "IntervalSeconds";
    public const string RandomOrder = "RandomOrder";
    public const string OpenInExplorer = "OpenInExplorer";
    public const string SlideshowSettings = "SlideshowSettings";
    public const string PlaySlideshow = "PlaySlideshow";
    public const string PauseSlideshow = "PauseSlideshow";

    // Status messages
    public const string VerifyingLogin = "VerifyingLogin";
    public const string WelcomeUser = "WelcomeUser";
    public const string LoggedIn = "LoggedIn";
    public const string LoggedInNoName = "LoggedInNoName";
    public const string LoginVerificationFailed = "LoginVerificationFailed";
    public const string LoggedOut = "LoggedOut";
    public const string Ready = "Ready";
    public const string RestoringSession = "RestoringSession";
    public const string WelcomeBackUser = "WelcomeBackUser";
    public const string SessionRestored = "SessionRestored";
    public const string SessionExpiredPleaseLogin = "SessionExpiredPleaseLogin";
    public const string LoadingCreators = "LoadingCreators";
    public const string FoundCreators = "FoundCreators";
    public const string ErrorLoadingCreators = "ErrorLoadingCreators";
    public const string ResolvingCreator = "ResolvingCreator";
    public const string AddedCreator = "AddedCreator";
    public const string CouldNotResolve = "CouldNotResolve";
    public const string FetchingPosts = "FetchingPosts";
    public const string FetchedPostsProgress = "FetchedPostsProgress";
    public const string FetchedPostsPage = "FetchedPostsPage";
    public const string FoundFilesFromPosts = "FoundFilesFromPosts";
    public const string FoundFilesAlreadyDownloaded = "FoundFilesAlreadyDownloaded";
    public const string ErrorFetchingPosts = "ErrorFetchingPosts";
    public const string AllFilesAlreadyDownloaded = "AllFilesAlreadyDownloaded";
    public const string Downloading = "Downloading";
    public const string DoneDownload = "DoneDownload";
    public const string DownloadError = "DownloadError";
    public const string DownloadCancelled = "DownloadCancelled";
    public const string SettingsSaved = "SettingsSaved";
    public const string AlreadyDownloaded = "AlreadyDownloaded";
    public const string LoadedCachedFiles = "LoadedCachedFiles";
    public const string CompletedSlashTotal = "CompletedSlashTotal";
    public const string Active = "Active";
    public const string Failed = "Failed";
    public const string DropboxFailed = "DropboxFailed";

    // Dictionaries

    private static readonly Dictionary<string, string> En = new()
    {
        [AppTitle] = "Patreon Archiver",
        [AppSubtitle] = "Archive your favorite creators' content",

        [LoginViaBrowser] = "Login via Browser",
        [AccountOptions] = "Account options",
        [SwitchAddAccount] = "Switch / Add Account",
        [Logout] = "Logout",

        [AddCreatorUrl] = "Add Creator URL",
        [AddCreatorPlaceholder] = "https://www.patreon.com/creator",
        [AddCreatorTooltip] = "Add creator",
        [LoadMyPledges] = "Load My Pledges",

        [FetchPosts] = "Fetch Posts",
        [StartDownload] = "Start Download",
        [Cancel] = "Cancel",
        [ViewLog] = "View Log",
        [Log] = "Log",
        [QueueSection] = "Queue",
        [LibrarySection] = "Library",

        [From] = "From",
        [To] = "To",
        [Images] = "Images",
        [Videos] = "Videos",
        [Audio] = "Audio",
        [Attachments] = "Attachments",
        [DeselectCoverPhoto] = "Deselect Cover Photo",
        [ShowMoreFilters] = "Show more filters",
        [ScrollBack] = "Scroll back",

        [FileName] = "File Name",
        [SourcePost] = "Source Post",
        [Progress] = "Progress",
        [Status] = "Status",

        [NoFilesQueued] = "No files queued",
        [SelectCreatorHint] = "Select a creator and click Fetch Posts to begin",

        [ViewDownloaded] = "View Downloaded",
        [Settings] = "Settings",

        [SettingsTitle] = "Settings",
        [Save] = "Save",
        [DownloadPath] = "Download Path",
        [SelectDownloadDir] = "Select download directory...",
        [Browse] = "Browse...",
        [MaxConcurrentDownloads] = "Max Concurrent Downloads",
        [MegaIntegration] = "Mega.nz Integration (optional)",
        [Email] = "Email",
        [Password] = "Password",
        [EnterPassword] = "Enter password",
        [DropboxIntegration] = "Dropbox Integration (optional)",
        [LoggedInToDropbox] = "Logged in to Dropbox",
        [NotLoggedIn] = "Not logged in",
        [LoginToDropbox] = "Login to Dropbox",
        [ReLoginToDropbox] = "Re-login to Dropbox",
        [Language] = "Language",
        [NetworkProxy] = "Network & Proxy",
        [ProxyMode] = "Proxy Mode",
        [ProxyModeSystem] = "System Proxy / VPN",
        [ProxyModeDirect] = "Direct (No Proxy)",
        [ProxyModeManual] = "Manual Proxy",
        [ProxyServer] = "Proxy Server",
        [ProxyServerPlaceholder] = "http://127.0.0.1:7890 or socks5://127.0.0.1:10808",
        [ProxyUsernameOptional] = "Proxy Username (optional)",
        [ProxyPasswordOptional] = "Proxy Password (optional)",
        [BypassLocalAddresses] = "Bypass proxy for local addresses",
        [ProxyHint] = "Manual proxy applies to API requests and Patreon login browser.",
        [About] = "About",
        [VersionFormat] = "Version: {0}",
        [CopyrightLine] = "TigerMaxxin Copyright",
        [OpenSourceLibraries] = "Open-source libraries",

        [CopyToClipboard] = "Copy to Clipboard",
        [Copied] = "Copied!",
        [ClearLog] = "Clear Log",
        [OpenLogFile] = "Open Log File",
        [LogFile] = "Log file: {0}",
        [NoLogEntries] = "(No log entries yet. Fetch posts and start a download first.)",
        [LogCleared] = "(Log cleared.)",
        [Close] = "Close",

        [LoginToPatreon] = "Login to Patreon",
        [Done] = "Done",
        [LoadingPatreonLogin] = "Loading Patreon login...",

        [LoginToDropboxTitle] = "Login to Dropbox",
        [LoadingDropboxLogin] = "Loading Dropbox login...",

        [Back] = "Back",
        [OpenFolder] = "Open Folder",
        [ChangeFolder] = "Change Folder",
        [NoImageFolders] = "No image folders found",
        [NoImagesFound] = "No images found in this folder",
        [SortByFileName] = "File Name",
        [SortByDownloadedTime] = "Download Time",
        [SortByPostTime] = "Post Time",
        [SortAscending] = "Ascending",
        [SortDescending] = "Descending",
        [IntervalSeconds] = "Interval (seconds)",
        [RandomOrder] = "Random order",
        [OpenInExplorer] = "Open in Explorer",
        [SlideshowSettings] = "Slideshow settings",
        [PlaySlideshow] = "Play slideshow",
        [PauseSlideshow] = "Pause slideshow",

        [VerifyingLogin] = "Verifying login...",
        [WelcomeUser] = "Welcome, {0}!",
        [LoggedIn] = "Logged In",
        [LoggedInNoName] = "Logged in (could not fetch display name).",
        [LoginVerificationFailed] = "Login failed: unable to verify credentials. Please finish login and try again.",
        [LoggedOut] = "Logged out.",
        [Ready] = "Ready",
        [RestoringSession] = "Restoring session...",
        [WelcomeBackUser] = "Welcome back, {0}!",
        [SessionRestored] = "Session restored.",
        [SessionExpiredPleaseLogin] = "Saved session is no longer valid. Please log in again.",
        [LoadingCreators] = "Loading creators...",
        [FoundCreators] = "Found {0} creator(s).",
        [ErrorLoadingCreators] = "Error loading creators: {0}",
        [ResolvingCreator] = "Resolving creator...",
        [AddedCreator] = "Added creator: {0}",
        [CouldNotResolve] = "Could not resolve creator from URL.",
        [FetchingPosts] = "Fetching posts for {0}...",
        [FetchedPostsProgress] = "Fetched {0}/{1} posts...",
        [FetchedPostsPage] = "Fetched {0} posts (page {1})...",
        [FoundFilesFromPosts] = "Found {0} file(s) from {1} post(s).",
        [FoundFilesAlreadyDownloaded] = "Found {0} file(s) from {1} post(s). {2} already downloaded.",
        [ErrorFetchingPosts] = "Error fetching posts: {0}",
        [AllFilesAlreadyDownloaded] = "All files already downloaded.",
        [Downloading] = "Downloading...",
        [DoneDownload] = "Done. {0} completed, {1} failed.",
        [DownloadError] = "Download error: {0}",
        [DownloadCancelled] = "Download cancelled.",
        [SettingsSaved] = "Settings saved.",
        [AlreadyDownloaded] = "Already downloaded",
        [LoadedCachedFiles] = "Loaded {0} cached file(s). {1} already downloaded.",
        [CompletedSlashTotal] = "{0}/{1} completed",
        [Active] = "{0} active",
        [Failed] = "{0} failed",
        [DropboxFailed] = "Dropbox failed - login via Settings",
    };

    private static readonly Dictionary<string, string> ZhCN = new()
    {
        [AppTitle] = "Patreon Archiver",
        [AppSubtitle] = "\u5f52\u6863\u4f60\u559c\u7231\u7684\u521b\u4f5c\u8005\u7684\u5185\u5bb9",

        [LoginViaBrowser] = "\u901a\u8fc7\u6d4f\u89c8\u5668\u767b\u5f55",
        [AccountOptions] = "\u8d26\u6237\u9009\u9879",
        [SwitchAddAccount] = "\u5207\u6362 / \u6dfb\u52a0\u8d26\u6237",
        [Logout] = "\u9000\u51fa\u767b\u5f55",

        [AddCreatorUrl] = "\u6dfb\u52a0\u521b\u4f5c\u8005\u94fe\u63a5",
        [AddCreatorPlaceholder] = "https://www.patreon.com/creator",
        [AddCreatorTooltip] = "\u6dfb\u52a0\u521b\u4f5c\u8005",
        [LoadMyPledges] = "\u52a0\u8f7d\u6211\u7684\u8ba2\u9605",

        [FetchPosts] = "\u83b7\u53d6\u5e16\u5b50",
        [StartDownload] = "\u5f00\u59cb\u4e0b\u8f7d",
        [Cancel] = "\u53d6\u6d88",
        [ViewLog] = "\u67e5\u770b\u65e5\u5fd7",
        [Log] = "\u65e5\u5fd7",
        [QueueSection] = "\u4e0b\u8f7d\u961f\u5217",
        [LibrarySection] = "\u5a92\u4f53\u5e93",

        [From] = "\u8d77\u59cb\u65e5\u671f",
        [To] = "\u622a\u6b62\u65e5\u671f",
        [Images] = "\u56fe\u7247",
        [Videos] = "\u89c6\u9891",
        [Audio] = "\u97f3\u9891",
        [Attachments] = "\u9644\u4ef6",
        [DeselectCoverPhoto] = "\u6392\u9664\u5c01\u9762\u56fe\u7247",
        [ShowMoreFilters] = "\u663e\u793a\u66f4\u591a\u7b5b\u9009",
        [ScrollBack] = "\u6eda\u52a8\u8fd4\u56de",

        [FileName] = "\u6587\u4ef6\u540d",
        [SourcePost] = "\u6765\u6e90\u5e16\u5b50",
        [Progress] = "\u8fdb\u5ea6",
        [Status] = "\u72b6\u6001",

        [NoFilesQueued] = "\u6ca1\u6709\u6392\u961f\u7684\u6587\u4ef6",
        [SelectCreatorHint] = "\u9009\u62e9\u4e00\u4e2a\u521b\u4f5c\u8005\u5e76\u70b9\u51fb\u201c\u83b7\u53d6\u5e16\u5b50\u201d\u5f00\u59cb",

        [ViewDownloaded] = "\u67e5\u770b\u5df2\u4e0b\u8f7d",
        [Settings] = "\u8bbe\u7f6e",

        [SettingsTitle] = "\u8bbe\u7f6e",
        [Save] = "\u4fdd\u5b58",
        [DownloadPath] = "\u4e0b\u8f7d\u8def\u5f84",
        [SelectDownloadDir] = "\u9009\u62e9\u4e0b\u8f7d\u76ee\u5f55...",
        [Browse] = "\u6d4f\u89c8...",
        [MaxConcurrentDownloads] = "\u6700\u5927\u5e76\u53d1\u4e0b\u8f7d\u6570",
        [MegaIntegration] = "Mega.nz \u96c6\u6210\uff08\u53ef\u9009\uff09",
        [Email] = "\u90ae\u7bb1",
        [Password] = "\u5bc6\u7801",
        [EnterPassword] = "\u8f93\u5165\u5bc6\u7801",
        [DropboxIntegration] = "Dropbox \u96c6\u6210\uff08\u53ef\u9009\uff09",
        [LoggedInToDropbox] = "\u5df2\u767b\u5f55 Dropbox",
        [NotLoggedIn] = "\u672a\u767b\u5f55",
        [LoginToDropbox] = "\u767b\u5f55 Dropbox",
        [ReLoginToDropbox] = "\u91cd\u65b0\u767b\u5f55 Dropbox",
        [Language] = "\u8bed\u8a00",
        [NetworkProxy] = "\u7f51\u7edc\u4e0e\u4ee3\u7406",
        [ProxyMode] = "\u4ee3\u7406\u6a21\u5f0f",
        [ProxyModeSystem] = "\u7cfb\u7edf\u4ee3\u7406 / VPN",
        [ProxyModeDirect] = "\u76f4\u8fde\uff08\u4e0d\u4f7f\u7528\u4ee3\u7406\uff09",
        [ProxyModeManual] = "\u624b\u52a8\u4ee3\u7406",
        [ProxyServer] = "\u4ee3\u7406\u670d\u52a1\u5668",
        [ProxyServerPlaceholder] = "http://127.0.0.1:7890 \u6216 socks5://127.0.0.1:10808",
        [ProxyUsernameOptional] = "\u4ee3\u7406\u7528\u6237\u540d\uff08\u53ef\u9009\uff09",
        [ProxyPasswordOptional] = "\u4ee3\u7406\u5bc6\u7801\uff08\u53ef\u9009\uff09",
        [BypassLocalAddresses] = "\u5bf9\u672c\u5730\u5730\u5740\u7ed5\u8fc7\u4ee3\u7406",
        [ProxyHint] = "\u624b\u52a8\u4ee3\u7406\u4f1a\u7528\u4e8e API \u8bf7\u6c42\u548c Patreon \u767b\u5f55\u6d4f\u89c8\u5668\u3002",
        [About] = "\u5173\u4e8e",
        [VersionFormat] = "\u7248\u672c\uff1a{0}",
        [CopyrightLine] = "TigerMaxxin Copyright",
        [OpenSourceLibraries] = "\u5f00\u6e90\u5e93",

        [CopyToClipboard] = "\u590d\u5236\u5230\u526a\u8d34\u677f",
        [Copied] = "\u5df2\u590d\u5236\uff01",
        [ClearLog] = "\u6e05\u9664\u65e5\u5fd7",
        [OpenLogFile] = "\u6253\u5f00\u65e5\u5fd7\u6587\u4ef6",
        [LogFile] = "\u65e5\u5fd7\u6587\u4ef6\uff1a{0}",
        [NoLogEntries] = "\uff08\u6682\u65e0\u65e5\u5fd7\u3002\u8bf7\u5148\u83b7\u53d6\u5e16\u5b50\u5e76\u5f00\u59cb\u4e0b\u8f7d\u3002\uff09",
        [LogCleared] = "\uff08\u65e5\u5fd7\u5df2\u6e05\u9664\u3002\uff09",
        [Close] = "\u5173\u95ed",

        [LoginToPatreon] = "\u767b\u5f55 Patreon",
        [Done] = "\u5b8c\u6210",
        [LoadingPatreonLogin] = "\u6b63\u5728\u52a0\u8f7d Patreon \u767b\u5f55...",

        [LoginToDropboxTitle] = "\u767b\u5f55 Dropbox",
        [LoadingDropboxLogin] = "\u6b63\u5728\u52a0\u8f7d Dropbox \u767b\u5f55...",

        [Back] = "\u8fd4\u56de",
        [OpenFolder] = "\u6253\u5f00\u6587\u4ef6\u5939",
        [ChangeFolder] = "\u66f4\u6362\u6587\u4ef6\u5939",
        [NoImageFolders] = "\u672a\u627e\u5230\u56fe\u7247\u6587\u4ef6\u5939",
        [NoImagesFound] = "\u6b64\u6587\u4ef6\u5939\u4e2d\u672a\u627e\u5230\u56fe\u7247",
        [SortByFileName] = "\u6587\u4ef6\u540d",
        [SortByDownloadedTime] = "\u4e0b\u8f7d\u65f6\u95f4",
        [SortByPostTime] = "\u5e16\u5b50\u65f6\u95f4",
        [SortAscending] = "\u5347\u5e8f",
        [SortDescending] = "\u964d\u5e8f",
        [IntervalSeconds] = "\u95f4\u9694\uff08\u79d2\uff09",
        [RandomOrder] = "\u968f\u673a\u987a\u5e8f",
        [OpenInExplorer] = "\u5728\u8d44\u6e90\u7ba1\u7406\u5668\u4e2d\u6253\u5f00",
        [SlideshowSettings] = "\u5e7b\u706f\u7247\u8bbe\u7f6e",
        [PlaySlideshow] = "\u64ad\u653e\u5e7b\u706f\u7247",
        [PauseSlideshow] = "\u6682\u505c\u5e7b\u706f\u7247",

        [VerifyingLogin] = "\u6b63\u5728\u9a8c\u8bc1\u767b\u5f55...",
        [WelcomeUser] = "\u6b22\u8fce\uff0c{0}\uff01",
        [LoggedIn] = "\u5df2\u767b\u5f55",
        [LoggedInNoName] = "\u5df2\u767b\u5f55\uff08\u65e0\u6cd5\u83b7\u53d6\u663e\u793a\u540d\u79f0\uff09\u3002",
        [LoginVerificationFailed] = "\u767b\u5f55\u9a8c\u8bc1\u5931\u8d25\uff0c\u8bf7\u786e\u8ba4\u5df2\u5b8c\u6210 Patreon \u767b\u5f55\u540e\u91cd\u8bd5\u3002",
        [LoggedOut] = "\u5df2\u9000\u51fa\u767b\u5f55\u3002",
        [Ready] = "\u5c31\u7eea",
        [RestoringSession] = "\u6b63\u5728\u6062\u590d\u4f1a\u8bdd...",
        [WelcomeBackUser] = "\u6b22\u8fce\u56de\u6765\uff0c{0}\uff01",
        [SessionRestored] = "\u4f1a\u8bdd\u5df2\u6062\u590d\u3002",
        [SessionExpiredPleaseLogin] = "\u4f1a\u8bdd\u5df2\u5931\u6548\uff0c\u8bf7\u91cd\u65b0\u767b\u5f55\u3002",
        [LoadingCreators] = "\u6b63\u5728\u52a0\u8f7d\u521b\u4f5c\u8005...",
        [FoundCreators] = "\u627e\u5230 {0} \u4e2a\u521b\u4f5c\u8005\u3002",
        [ErrorLoadingCreators] = "\u52a0\u8f7d\u521b\u4f5c\u8005\u51fa\u9519\uff1a{0}",
        [ResolvingCreator] = "\u6b63\u5728\u89e3\u6790\u521b\u4f5c\u8005...",
        [AddedCreator] = "\u5df2\u6dfb\u52a0\u521b\u4f5c\u8005\uff1a{0}",
        [CouldNotResolve] = "\u65e0\u6cd5\u4ece\u94fe\u63a5\u89e3\u6790\u521b\u4f5c\u8005\u3002",
        [FetchingPosts] = "\u6b63\u5728\u83b7\u53d6 {0} \u7684\u5e16\u5b50...",
        [FetchedPostsProgress] = "\u5df2\u83b7\u53d6 {0}/{1} \u4e2a\u5e16\u5b50...",
        [FetchedPostsPage] = "\u5df2\u83b7\u53d6 {0} \u4e2a\u5e16\u5b50\uff08\u7b2c {1} \u9875\uff09...",
        [FoundFilesFromPosts] = "\u4ece {1} \u4e2a\u5e16\u5b50\u4e2d\u627e\u5230 {0} \u4e2a\u6587\u4ef6\u3002",
        [FoundFilesAlreadyDownloaded] = "\u4ece {1} \u4e2a\u5e16\u5b50\u4e2d\u627e\u5230 {0} \u4e2a\u6587\u4ef6\u3002{2} \u4e2a\u5df2\u4e0b\u8f7d\u3002",
        [ErrorFetchingPosts] = "\u83b7\u53d6\u5e16\u5b50\u51fa\u9519\uff1a{0}",
        [AllFilesAlreadyDownloaded] = "\u6240\u6709\u6587\u4ef6\u5747\u5df2\u4e0b\u8f7d\u3002",
        [Downloading] = "\u6b63\u5728\u4e0b\u8f7d...",
        [DoneDownload] = "\u5b8c\u6210\u3002{0} \u4e2a\u5df2\u5b8c\u6210\uff0c{1} \u4e2a\u5931\u8d25\u3002",
        [DownloadError] = "\u4e0b\u8f7d\u51fa\u9519\uff1a{0}",
        [DownloadCancelled] = "\u4e0b\u8f7d\u5df2\u53d6\u6d88\u3002",
        [SettingsSaved] = "\u8bbe\u7f6e\u5df2\u4fdd\u5b58\u3002",
        [AlreadyDownloaded] = "\u5df2\u4e0b\u8f7d",
        [LoadedCachedFiles] = "\u5df2\u52a0\u8f7d {0} \u4e2a\u7f13\u5b58\u6587\u4ef6\u3002{1} \u4e2a\u5df2\u4e0b\u8f7d\u3002",
        [CompletedSlashTotal] = "{0}/{1} \u5df2\u5b8c\u6210",
        [Active] = "{0} \u8fdb\u884c\u4e2d",
        [Failed] = "{0} \u5931\u8d25",
        [DropboxFailed] = "Dropbox \u5931\u8d25 - \u8bf7\u5728\u8bbe\u7f6e\u4e2d\u767b\u5f55",
    };
}
