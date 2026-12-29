using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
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

            var options = Program.CurrentStartupOptions;
            LoadSharedIconsOnce();

            _mainViewModel = new MainViewModel(options.InitialSection);
            _mainViewModel.UpdateExitRequested += () => Dispatcher.UIThread.Post(() => ExitApplication(desktop));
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
        window.Closed += (_, _) => OnMainWindowClosed(desktop, window);
        _mainWindow = window;
        desktop.MainWindow = window;
        window.RestoreFromTray();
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
        _pollTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(vm.PollIntervalSeconds)
        };
        _pollTimer.Tick += (_, _) =>
        {
            if (vm.TrayWarningEnabled)
                vm.PollBatteryReadOnly();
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

        if (_smokeTrayTimer is not null)
        {
            _smokeTrayTimer.Stop();
            _smokeTrayTimer = null;
        }

        if (_pollTimer is not null)
        {
            _pollTimer.Stop();
            _pollTimer = null;
        }

        if (_updateCheckTimer is not null)
        {
            _updateCheckTimer.Stop();
            _updateCheckTimer = null;
        }

        if (_mainViewModel is not null)
        {
            _mainViewModel.TrayStateChanged -= OnTrayStateChanged;
            _mainViewModel.CancelPendingUpdateOperations();
        }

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
}
