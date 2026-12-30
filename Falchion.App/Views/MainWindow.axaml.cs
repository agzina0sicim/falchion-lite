using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Falchion.App.Models;
using Falchion.App.Services;
using Falchion.App.ViewModels;

namespace Falchion.App.Views;

public sealed partial class MainWindow : Window
{
    private MainViewModel? _vm;
    private AppSection? _activeSection;

    public MainWindow()
    {
        InitializeComponent();
        Opened += OnWindowOpened;
        ActualThemeVariantChanged += OnActualThemeVariantChanged;
        Closing += OnWindowClosing;
        Closed += OnWindowClosed;
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
    }

    public MainWindow(MainViewModel viewModel, WindowIcon sharedIcon, Bitmap sharedBrandBitmap) : this()
    {
        _vm = viewModel;
        DataContext = viewModel;
        Icon = sharedIcon;
        BrandIcon.Source = sharedBrandBitmap;

        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        viewModel.SetEffectiveDarkTheme(ActualThemeVariant == ThemeVariant.Dark);
        ShowSection(viewModel.CurrentSection);
    }

    public void RestoreFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;

        var wasTopmost = Topmost;
        Topmost = true;
        Activate();
        Topmost = wasTopmost;
    }

    private void OnWindowOpened(object? sender, EventArgs e)
    {
        SyncThemeAndTitleBar();
    }

    private void OnActualThemeVariantChanged(object? sender, EventArgs e)
    {
        SyncThemeAndTitleBar();
    }

    private void SyncThemeAndTitleBar()
    {
        _vm?.SetEffectiveDarkTheme(ActualThemeVariant == ThemeVariant.Dark);
        WindowsTitleBarTheme.Apply(this);
    }

    private void OnRefreshClick(object? sender, RoutedEventArgs e)
    {
        if (_vm is not null && _vm.NotBusy)
            _ = _vm.RefreshStatusAsync(silentIfError: false);
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (_vm is null)
            return;

        if (_vm.IsPickingKey)
        {
            if (e.Key == Key.Escape)
                _vm.CancelPickKeyCommand.Execute(null);
            else
                _vm.TryPickKeyFromInput(e.PhysicalKey, e.Key);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F5 && _vm.NotBusy)
        {
            _ = _vm.RefreshStatusAsync(silentIfError: false);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
            if (_vm.IsResetAllConfirmVisible)
            {
                _vm.CancelResetAllModifiedKeysCommand.Execute(null);
                e.Handled = true;
                return;
            }

            if (_vm.IsBannerVisible)
            {
                _vm.DismissBannerCommand.Execute(null);
                e.Handled = true;
                return;
            }
        }

        if (e.KeyModifiers == KeyModifiers.Control)
        {
            AppSection? target = e.Key switch
            {
                Key.D1 or Key.NumPad1 => AppSection.Keys,
                Key.D2 or Key.NumPad2 => AppSection.Touch,
                Key.D3 or Key.NumPad3 => AppSection.Lighting,
                Key.D4 or Key.NumPad4 => AppSection.Power,
                Key.D5 or Key.NumPad5 => AppSection.Log,
                _ => null
            };
            if (target is { } section)
            {
                _vm.NavigateCommand.Execute(section);
                e.Handled = true;
            }
        }
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_vm is not null && WindowState == WindowState.Normal)
        {
            var width = double.IsFinite(Width) && Width > 0 ? Width : ClientSize.Width;
            var height = double.IsFinite(Height) && Height > 0 ? Height : ClientSize.Height;
            _vm.SaveWindowBounds(width, height, Position.X, Position.Y);
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.CurrentSection) && _vm is not null)
            ShowSection(_vm.CurrentSection);
    }

    private void ShowSection(AppSection section)
    {
        if (_activeSection == section && TabHost.Content is not null)
            return;

        DetachActiveView();
        _activeSection = section;

        // Only instantiate the currently visible tab so inactive views release their controls immediately.
        TabHost.Content = section switch
        {
            AppSection.Keys => new KeysView(),
            AppSection.Touch => new TouchView(),
            AppSection.Lighting => new LightingView(),
            AppSection.Power => new PowerView(),
            AppSection.Log => new LogInfoView(),
            _ => new KeysView()
        };
    }

    private void DetachActiveView()
    {
        if (TabHost.Content is Control oldControl)
        {
            oldControl.DataContext = null;
        }

        TabHost.Content = null;
        _activeSection = null;
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        Opened -= OnWindowOpened;
        ActualThemeVariantChanged -= OnActualThemeVariantChanged;
        Closing -= OnWindowClosing;
        Closed -= OnWindowClosed;
        RemoveHandler(KeyDownEvent, OnWindowKeyDown);
        DetachActiveView();

        if (_vm is not null)
        {
            _vm.PropertyChanged -= OnViewModelPropertyChanged;
            _vm = null;
        }

        DataContext = null;
        BrandIcon.Source = null;
        Icon = null;
    }
}
