using System.Collections.Specialized;
using System.ComponentModel;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using MSIXplainer.Models;
using MSIXplainer.ViewModels;
using Windows.Storage.Streams;

namespace MSIXplainer;

public sealed partial class MainPage : Page
{
    public MainPageViewModel ViewModel { get; } = new();

    // The top-level NavView only shows two static entry points (Apps, Compare).
    // "Open package from disk…" lives inside the Apps pane as a primary action
    // alongside the installed-apps list, since both are ways of picking a
    // package to analyze. Settings lives in the footer rail.
    private NavigationViewItem? _appsItem;
    private NavigationViewItem? _compareItem;
    private NavigationViewItem? _settingsItem;

    public MainPage()
    {
        InitializeComponent();
        ViewModel.InstalledPackages.CollectionChanged += InstalledPackages_CollectionChanged;
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        BuildStaticNavItems();
        Loaded += MainPage_Loaded;
    }

    private void MainPage_Loaded(object sender, RoutedEventArgs e)
    {
        // File activation: if the app was launched by right-clicking a .msix /
        // .msixbundle in Explorer (see App.PendingFileActivationPath / issue #20),
        // load it now that the page is fully wired up. Consume the path so a
        // page reload doesn't reopen it.
        var path = App.PendingFileActivationPath;
        if (!string.IsNullOrEmpty(path))
        {
            App.ConsumePendingFileActivationPath();
            ViewModel.LoadPackageFromPath(path);
        }
    }

    private void BuildStaticNavItems()
    {
        _appsItem = new NavigationViewItem
        {
            Content = "Apps",
            Tag = "apps",
            SelectsOnInvoked = false,
            Icon = new FontIcon { Glyph = "\uE71D" } // AllApps
        };
        AutomationProperties.SetAutomationId(_appsItem, "NavApps");

        _compareItem = new NavigationViewItem
        {
            Content = "Compare Versions…",
            Tag = "compare",
            SelectsOnInvoked = false,
            Icon = new FontIcon { Glyph = "\uE8AB" } // Switch
        };
        AutomationProperties.SetAutomationId(_compareItem, "NavCompareVersions");

        NavView.MenuItems.Add(_appsItem);
        NavView.MenuItems.Add(_compareItem);

        _settingsItem = new NavigationViewItem
        {
            Content = "Settings",
            Tag = "settings",
            SelectsOnInvoked = false,
            Icon = new FontIcon { Glyph = "\uE713" } // Gear
        };
        AutomationProperties.SetAutomationId(_settingsItem, "NavSettings");
        NavView.FooterMenuItems.Add(_settingsItem);
    }

    private void InstalledPackages_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // No-op: the ListView in the Apps pane binds directly to ViewModel.InstalledPackages.
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // When a package is loaded the Sections pane appears in column 0; auto-collapse
        // the primary nav rail so the user's attention shifts to the loaded package.
        if (e.PropertyName == nameof(MainPageViewModel.IsPackageLoaded) && ViewModel.IsPackageLoaded)
        {
            NavView.IsPaneOpen = false;
        }
    }

    private async void NavView_Expanding(NavigationView sender, NavigationViewItemExpandingEventArgs args)
    {
        if (args.ExpandingItemContainer is NavigationViewItem nvi && nvi.Tag is "apps")
        {
            nvi.IsExpanded = false;
            await OpenAppsPaneAsync();
        }
    }

    private async void NavView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.InvokedItemContainer is not NavigationViewItem invoked) return;

        switch (invoked.Tag)
        {
            case "apps":
                ExitCompareMode();
                ExitSettingsMode();
                await OpenAppsPaneAsync();
                break;

            case "compare":
                CloseAppsPane();
                ExitSettingsMode();
                EnterCompareMode();
                break;

            case "settings":
                CloseAppsPane();
                ExitCompareMode();
                EnterSettingsMode();
                break;
        }
    }

    private async void OnOpenPackageFromDiskClick(object sender, RoutedEventArgs e)
    {
        CloseAppsPane();
        ExitCompareMode();
        ExitSettingsMode();
        await ViewModel.OpenPackageCommand.ExecuteAsync(null);
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        // The three static items are SelectsOnInvoked="False" so this should not fire
        // during normal use. Safety net.
    }

    private async Task OpenAppsPaneAsync()
    {
        ViewModel.IsAppsPaneOpen = true;
        if (!ViewModel.HasLoadedInstalledApps && !ViewModel.IsLoadingInstalledApps)
            await ViewModel.LoadInstalledAppsCommand.ExecuteAsync(null);
    }

    private void CloseAppsPane()
    {
        ViewModel.IsAppsPaneOpen = false;
        ViewModel.CancelIconResolution();
    }

    private void OnCloseAppsPaneClick(object sender, RoutedEventArgs e) => CloseAppsPane();

    private void OnRawXmlClick(object sender, RoutedEventArgs e)
    {
        ViewModel.SelectSection("raw-xml");
    }

    private void OnInstalledAppClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is InstalledPackage pkg)
        {
            ExitCompareMode();
            ExitSettingsMode();
            ViewModel.OpenInstalledPackage(pkg);
            // Close the Apps pane so the Sections pane (which now hosts the loaded
            // package's nav + actions) takes over column 0.
            CloseAppsPane();
        }
    }

    // Opens the selected app's install folder in a terminal. Tries Windows
    // Terminal first, then falls back to PowerShell / cmd (see TerminalLauncher).
    private void OnOpenInstallFolderInTerminal(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: InstalledPackage pkg })
            return;

        foreach (var option in Services.TerminalLauncher.GetLaunchOptions(pkg.InstallLocation))
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = option.FileName,
                    UseShellExecute = true,
                };
                if (!string.IsNullOrEmpty(option.Arguments))
                    psi.Arguments = option.Arguments;
                if (!string.IsNullOrEmpty(option.WorkingDirectory))
                    psi.WorkingDirectory = option.WorkingDirectory;

                System.Diagnostics.Process.Start(psi);
                return;
            }
            catch (System.Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[MSIXplainer] Terminal launch '{option.FileName}' failed: {ex.Message}");
            }
        }
    }

    private void EnterCompareMode()
    {
        ViewModel.IsCompareMode = true;
        if (CompareFrame.Content is null)
            CompareFrame.Navigate(typeof(Pages.ComparePage));
    }

    internal void ExitCompareMode()
    {
        if (!ViewModel.IsCompareMode) return;
        ViewModel.IsCompareMode = false;
        CompareFrame.Content = null;
    }

    private void EnterSettingsMode()
    {
        ViewModel.IsSettingsMode = true;
        if (SettingsFrame.Content is null)
            SettingsFrame.Navigate(typeof(Pages.SettingsPage));
    }

    internal void ExitSettingsMode()
    {
        if (!ViewModel.IsSettingsMode) return;
        ViewModel.IsSettingsMode = false;
        SettingsFrame.Content = null;
    }

    private void ViewFinding_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is ManifestFinding finding)
            ViewModel.SelectedFinding = finding;
    }

    /// <summary>
    /// Closes the finding detail pane. Clears the OverviewFindingsList selection
    /// explicitly first so the TwoWay binding can't immediately re-push the old
    /// selection back into ViewModel.SelectedFinding once we null it. Then
    /// explicitly toggles IsFindingDetailVisible so the pane collapses even if
    /// the SelectedFinding PropertyChanged notification gets coalesced.
    /// </summary>
    private void OnCloseFindingClick(object sender, RoutedEventArgs e)
    {
        OverviewFindingsList.SelectedItem = null;
        ViewModel.SelectedFinding = null;
        ViewModel.IsFindingDetailVisible = false;
    }

    /// <summary>
    /// Copies a manifest property value to the clipboard. The 3-line WinUI
    /// pattern works as long as the process's Main is marked [STAThread] —
    /// see Program.cs and the comment there about issue #21.
    /// </summary>
    private void CopyPropertyValue_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.Tag is not string value || string.IsNullOrEmpty(value))
            return;

        try
        {
            var pkg = new Windows.ApplicationModel.DataTransfer.DataPackage();
            pkg.SetText(value);
            Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(pkg);
        }
        catch (System.Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[MSIXplainer] Clipboard copy failed: {ex.GetType().Name} 0x{ex.HResult:X8} {ex.Message}");
        }
    }

    private void OnCompareVersionsClick(object sender, RoutedEventArgs e)
    {
        Frame.Navigate(typeof(Pages.ComparePage));
    }

    // ── x:Bind helper functions ──

    public static Visibility BoolToVisibility(bool value) =>
        value ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility InvertBoolToVisibility(bool value) =>
        value ? Visibility.Collapsed : Visibility.Visible;

    public static Visibility NullToCollapsed(object? value) =>
        value is not null ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility StringToVisibility(string? value) =>
        string.IsNullOrWhiteSpace(value) ? Visibility.Collapsed : Visibility.Visible;

    public static Visibility NullBytesToVisibility(byte[]? value) =>
        value is { Length: > 0 } ? Visibility.Collapsed : Visibility.Visible;

    public static Visibility NonNullBytesToVisibility(byte[]? value) =>
        value is { Length: > 0 } ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility NullObjectToVisibility(object? value) =>
        value is null ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility NonNullObjectToVisibility(object? value) =>
        value is null ? Visibility.Collapsed : Visibility.Visible;

    public static Visibility PositiveIntToVisibility(int value) =>
        value > 0 ? Visibility.Visible : Visibility.Collapsed;

    public static Microsoft.UI.Xaml.Media.ImageSource? ObjectToImageSource(object? value) =>
        value as Microsoft.UI.Xaml.Media.ImageSource;

    public static BitmapImage? BytesToBitmap(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0) return null;
        try
        {
            var bitmap = new BitmapImage();
            using var stream = new InMemoryRandomAccessStream();
            using (var writer = new DataWriter(stream.GetOutputStreamAt(0)))
            {
                writer.WriteBytes(bytes);
                writer.StoreAsync().GetAwaiter().GetResult();
                writer.DetachStream();
            }
            stream.Seek(0);
            bitmap.SetSourceAsync(stream).GetAwaiter().GetResult();
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    public static SolidColorBrush SeverityToBrush(FindingSeverity severity) => severity switch
    {
        FindingSeverity.Critical => new SolidColorBrush(ColorHelper.FromArgb(255, 196, 43, 28)),
        FindingSeverity.Warning => new SolidColorBrush(ColorHelper.FromArgb(255, 157, 93, 0)),
        FindingSeverity.Review => new SolidColorBrush(ColorHelper.FromArgb(255, 0, 95, 184)),
        _ => new SolidColorBrush(ColorHelper.FromArgb(255, 96, 96, 96))
    };

    public static SolidColorBrush SeverityToBackground(FindingSeverity severity) => severity switch
    {
        FindingSeverity.Critical => new SolidColorBrush(ColorHelper.FromArgb(20, 196, 43, 28)),
        FindingSeverity.Warning => new SolidColorBrush(ColorHelper.FromArgb(20, 157, 93, 0)),
        FindingSeverity.Review => new SolidColorBrush(ColorHelper.FromArgb(20, 0, 95, 184)),
        _ => new SolidColorBrush(ColorHelper.FromArgb(20, 96, 96, 96))
    };

    public static InfoBarSeverity SeverityToInfoBar(FindingSeverity severity) => severity switch
    {
        FindingSeverity.Critical => InfoBarSeverity.Error,
        FindingSeverity.Warning => InfoBarSeverity.Warning,
        FindingSeverity.Review => InfoBarSeverity.Informational,
        _ => InfoBarSeverity.Informational
    };
}
