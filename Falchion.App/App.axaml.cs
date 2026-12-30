using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Falchion.App.Models;
using Falchion.App.Services;
using Falchion.App.ViewModels;
using Falchion.App.Views;

namespace Falchion.App;

public sealed partial class App : Application
{
    private static readonly Uri IconUri = new("avares://Falchion.App/Assets/falchion.ico");

    private TrayIcon? _trayIcon;
    private NativeMenuItem? _batteryMenuItem;
    private long? _lastTrayClickTimestamp;
    private DispatcherTimer? _pollTimer;
    private DispatcherTimer? _updateCheckTimer;
    private DispatcherTimer? _smokeTrayTimer;
    private DispatcherTimer? _bannerDismissTimer;
    private DispatcherTimer? _deviceChangeDebounceTimer;
    private DispatcherTimer? _livePreviewDebounceTimer;
    private DispatcherTimer? _balloonCleanupTimer;
    private CrashLogService? _crashLog;
    private WindowsPlatformHost? _platformHost;
    private MainViewModel? _mainViewModel;
    private MainWindow? _mainWindow;
    private WindowIcon? _sharedWindowIcon;
    private Bitmap? _sharedBrandBitmap;
    private bool _isShuttingDown;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            SetupCrashLogging();

            var options = Program.CurrentStartupOptions;
            LoadSharedIconsOnce();

            _platformHost = new WindowsPlatformHost(
                onFalchionDeviceChanged: () => Dispatcher.UIThread.Post(ScheduleDeviceChangeRefresh),
                onNotificationClicked: () => Dispatcher.UIThread.Post(() => ShowOrCreateMainWindow(desktop)));

            _mainViewModel = new MainViewModel(
                options.InitialSection,
                explicitSectionOverride: options.HasExplicitSection,
                notificationService: new TimedNotificationService(_platformHost, ScheduleBalloonCleanup),
                crashLog: _crashLog,
                dispatchToUi: action => Dispatcher.UIThread.Post(action));

            _mainViewModel.UpdateExitRequested += () => Dispatcher.UIThread.Post(() => ExitApplication(desktop));
            _mainViewModel.AutoDismissBannerRequested += kind => Dispatcher.UIThread.Post(() => HandleAutoDismissBanner(kind));
            _mainViewModel.LiveColorPreviewRequested += () => Dispatcher.UIThread.Post(ScheduleLiveColorPreview);
            RequestedThemeVariant = MainViewModel.ToThemeVariant(_mainViewModel.ThemeMode);
            _mainViewModel.SetEffectiveDarkTheme(ActualThemeVariant == ThemeVariant.Dark);
            ActualThemeVariantChanged += OnAppActualThemeVariantChanged;

            SetupTrayIcon(desktop, _mainViewModel);
            SetupPollingTimer(_mainViewModel);

            Program.InstanceGuard?.StartListening(
                onActivate: () => Dispatcher.UIThread.Post(() => ShowOrCreateMainWindow(desktop)),
                onShutdown: () => Dispatcher.UIThread.Post(() => ExitApplication(desktop)));

            if (!options.StartInTray)
                ShowOrCreateMainWindow(desktop);

            if (options.SmokeTray)
                ScheduleSmokeTrayUnload();
            else
                ScheduleInitialUpdateCheck(_mainViewModel);

            desktop.ShutdownRequested += (_, _) => CleanupAll();
            desktop.Exit += (_, _) => CleanupAll();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void SetupCrashLogging()
    {
        try
        {
            _crashLog = CrashLogService.ForCurrentUser();
        }
        catch (IOException)
        {
            return;
        }

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            _crashLog.Record("AppDomain", e.ExceptionObject as Exception);
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            _crashLog.Record("TaskScheduler", e.Exception);
        };
        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            _crashLog.Record("UIThread", e.Exception);
        };
    }

    private void HandleAutoDismissBanner(BannerKind kind)
    {
        _bannerDismissTimer?.Stop();
        if (kind is not (BannerKind.Success or BannerKind.Info))
            return;

        _bannerDismissTimer ??= CreateTimer(TimeSpan.FromSeconds(4), () =>
        {
            _bannerDismissTimer?.Stop();
            if (!_isShuttingDown &&
                _mainViewModel is { IsBannerVisible: true, BannerKind: BannerKind.Success or BannerKind.Info })
            {
                _mainViewModel.DismissBannerCommand.Execute(null);
            }
        });
        _bannerDismissTimer.Start();
    }

    private void ScheduleDeviceChangeRefresh()
    {
        if (_isShuttingDown)
            return;

        _deviceChangeDebounceTimer ??= CreateTimer(TimeSpan.FromMilliseconds(600), () =>
        {
            _deviceChangeDebounceTimer?.Stop();
            if (!_isShuttingDown && _mainViewModel is not null)
                _ = _mainViewModel.RefreshStatusAsync(silentIfError: true);
        });
        _deviceChangeDebounceTimer.Stop();
        _deviceChangeDebounceTimer.Start();
    }

    private void ScheduleLiveColorPreview()
    {
        if (_isShuttingDown)
            return;

        _livePreviewDebounceTimer ??= CreateTimer(TimeSpan.FromMilliseconds(80), () =>
        {
            _livePreviewDebounceTimer?.Stop();
            if (!_isShuttingDown && _mainViewModel is not null)
                _mainViewModel.SendLiveColorPreview();
        });
        _livePreviewDebounceTimer.Stop();
        _livePreviewDebounceTimer.Start();
    }

    private void ScheduleBalloonCleanup()
    {
        if (_isShuttingDown)
            return;

        Dispatcher.UIThread.Post(() =>
        {
            _balloonCleanupTimer ??= CreateTimer(TimeSpan.FromSeconds(20), () =>
            {
                _balloonCleanupTimer?.Stop();
                _platformHost?.ClearNotificationIcon();
            });
            _balloonCleanupTimer.Stop();
            _balloonCleanupTimer.Start();
        });
    }

    private sealed class TimedNotificationService(WindowsPlatformHost host, Action scheduleCleanup) : INotificationService
    {
        public void ShowNotification(string title, string message, NotificationKind kind = NotificationKind.Info)
        {
            host.ShowNotification(title, message, kind);
            scheduleCleanup();
        }
    }

    private static DispatcherTimer CreateTimer(TimeSpan interval, Action tick)
    {
        var timer = new DispatcherTimer { Interval = interval };
        timer.Tick += (_, _) => tick();
        return timer;
    }

    private void LoadSharedIconsOnce()
    {
        using var assetStream = AssetLoader.Open(IconUri);
        using var memory = new MemoryStream();
        assetStream.CopyTo(memory);
        var bytes = memory.ToArray();

        using var iconStream = new MemoryStream(bytes, writable: false);
        _sharedWindowIcon = new WindowIcon(iconStream);

        using var bitmapStream = new MemoryStream(bytes, writable: false);
        _sharedBrandBitmap = Bitmap.DecodeToWidth(bitmapStream, 68);
    }

    private void ShowOrCreateMainWindow(IClassicDesktopStyleApplicationLifetime desktop)
    {
        if (_isShuttingDown || _mainViewModel is null || _sharedWindowIcon is null || _sharedBrandBitmap is null)
            return;

        if (_mainWindow is not null)
        {
            _mainWindow.RestoreFromTray();
            return;
        }

        var window = new MainWindow(_mainViewModel, _sharedWindowIcon, _sharedBrandBitmap);
        RestoreWindowBoundsIfVisible(window, _mainViewModel);
        window.Closed += (_, _) => OnMainWindowClosed(desktop, window);
        _mainWindow = window;
        desktop.MainWindow = window;
        window.RestoreFromTray();
    }

    private static void RestoreWindowBoundsIfVisible(MainWindow window, MainViewModel vm)
    {
        if (!vm.RememberWindowState)
            return;

        if (vm.WindowWidth is >= 1020 and <= 4000 && vm.WindowHeight is >= 660 and <= 2500)
        {
            window.Width = vm.WindowWidth.Value;
            window.Height = vm.WindowHeight.Value;
        }

        if (vm.WindowX is { } x && vm.WindowY is { } y && window.Screens is { All.Count: > 0 } screens)
        {
            var point = new PixelPoint(x, y);
            var isVisibleOnScreen = screens.All.Any(screen =>
                screen.WorkingArea.Contains(new PixelPoint(point.X + 40, point.Y + 40)));
            if (isVisibleOnScreen)
            {
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Position = point;
            }
        }
    }

    private void OnMainWindowClosed(IClassicDesktopStyleApplicationLifetime desktop, MainWindow window)
    {
        if (ReferenceEquals(_mainWindow, window))
            _mainWindow = null;

        if (ReferenceEquals(desktop.MainWindow, window))
            desktop.MainWindow = null;

        if (_isShuttingDown)
            return;

        if (_mainViewModel?.MinimizeToTrayOnClose == true)
        {
            // Release visual tree, software render surface, and closed window promptly while keeping TrayIcon alive.
            GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        }
        else
        {
            ExitApplication(desktop);
        }
    }

    private void ScheduleInitialUpdateCheck(MainViewModel vm)
    {
        if (!vm.AutoCheckUpdates)
            return;

        _updateCheckTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _updateCheckTimer.Tick += (_, _) =>
        {
            _updateCheckTimer?.Stop();
            _updateCheckTimer = null;
            if (!_isShuttingDown && vm.AutoCheckUpdates)
                _ = vm.CheckForUpdatesInBackgroundAsync();
        };
        _updateCheckTimer.Start();
    }

    private void ScheduleSmokeTrayUnload()
    {
        _smokeTrayTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
        _smokeTrayTimer.Tick += (_, _) =>
        {
            _smokeTrayTimer?.Stop();
            _smokeTrayTimer = null;
            _mainWindow?.Close();
        };
        _smokeTrayTimer.Start();
    }

    private void SetupTrayIcon(IClassicDesktopStyleApplicationLifetime desktop, MainViewModel vm)
    {
        _batteryMenuItem = new NativeMenuItem(vm.TrayBatteryMenuText)
        {
            IsEnabled = false
        };

        var exitItem = new NativeMenuItem("Exit");
        exitItem.Click += (_, _) => ExitApplication(desktop);

        var menu = new NativeMenu();
        menu.Items.Add(_batteryMenuItem);
        menu.Items.Add(exitItem);

        _trayIcon = new TrayIcon
        {
            Icon = _sharedWindowIcon,
            ToolTipText = vm.TrayTooltipText,
            Menu = menu,
            IsVisible = true
        };
        _trayIcon.Clicked += (_, _) => OnTrayIconClicked(desktop);

        TrayIcon.SetIcons(this, [_trayIcon]);
        vm.TrayStateChanged += OnTrayStateChanged;
    }

    private void OnTrayIconClicked(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var now = Stopwatch.GetTimestamp();
        if (_lastTrayClickTimestamp is { } previous &&
            Stopwatch.GetElapsedTime(previous, now) <= GetTrayDoubleClickInterval())
        {
            _lastTrayClickTimestamp = null;
            ShowOrCreateMainWindow(desktop);
            return;
        }

        _lastTrayClickTimestamp = now;
    }

    private static TimeSpan GetTrayDoubleClickInterval()
    {
        if (OperatingSystem.IsWindows())
        {
            var ms = GetDoubleClickTime();
            if (ms > 0)
                return TimeSpan.FromMilliseconds(ms);
        }

        return TimeSpan.FromMilliseconds(500);
    }

    [DllImport("user32.dll")]
    private static extern uint GetDoubleClickTime();

    private void SetupPollingTimer(MainViewModel vm)
    {
        // Polling runs independently of low-battery alert setting so tray battery stays current.
        _pollTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(vm.PollIntervalSeconds)
        };
        _pollTimer.Tick += (_, _) =>
        {
            if (!_isShuttingDown)
                _ = vm.RefreshStatusAsync(silentIfError: true);
        };
        vm.PollIntervalChanged += seconds =>
        {
            if (_pollTimer is not null)
                _pollTimer.Interval = TimeSpan.FromSeconds(Math.Clamp(seconds, 30, 60));
        };
        _pollTimer.Start();
    }

    private void OnTrayStateChanged()
    {
        if (_mainViewModel is null)
            return;

        if (_trayIcon is not null)
            _trayIcon.ToolTipText = _mainViewModel.TrayTooltipText;

        if (_batteryMenuItem is not null)
            _batteryMenuItem.Header = _mainViewModel.TrayBatteryMenuText;
    }

    private void OnAppActualThemeVariantChanged(object? sender, EventArgs e)
    {
        _mainViewModel?.SetEffectiveDarkTheme(ActualThemeVariant == ThemeVariant.Dark);
    }

    private void ExitApplication(IClassicDesktopStyleApplicationLifetime desktop)
    {
        if (_isShuttingDown)
            return;

        _isShuttingDown = true;
        var window = _mainWindow;
        _mainWindow = null;
        desktop.MainWindow = null;
        window?.Close();

        CleanupAll();
        desktop.Shutdown();
    }

    private void CleanupAll()
    {
        _isShuttingDown = true;

        StopAndClear(ref _smokeTrayTimer);
        StopAndClear(ref _pollTimer);
        StopAndClear(ref _updateCheckTimer);
        StopAndClear(ref _bannerDismissTimer);
        StopAndClear(ref _deviceChangeDebounceTimer);
        StopAndClear(ref _livePreviewDebounceTimer);
        StopAndClear(ref _balloonCleanupTimer);

        ActualThemeVariantChanged -= OnAppActualThemeVariantChanged;

        if (_mainViewModel is not null)
        {
            _mainViewModel.TrayStateChanged -= OnTrayStateChanged;
            _mainViewModel.CancelPendingUpdateOperations();
            _mainViewModel.DisposeGamingMode();
        }

        _platformHost?.Dispose();
        _platformHost = null;

        if (_trayIcon is not null)
        {
            _trayIcon.Icon = null;
            _trayIcon.IsVisible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }

        _batteryMenuItem = null;
        _lastTrayClickTimestamp = null;

        _sharedBrandBitmap?.Dispose();
        _sharedBrandBitmap = null;
        _sharedWindowIcon = null;
    }

    private static void StopAndClear(ref DispatcherTimer? timer)
    {
        if (timer is not null)
        {
            timer.Stop();
            timer = null;
        }
    }
}
