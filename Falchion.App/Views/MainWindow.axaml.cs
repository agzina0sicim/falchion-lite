using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Falchion.App.Models;
using Falchion.App.ViewModels;

namespace Falchion.App.Views;

public sealed partial class MainWindow : Window
{
    private MainViewModel? _vm;
    private AppSection? _activeSection;

    public MainWindow()
    {
        InitializeComponent();
        Closed += OnWindowClosed;
    }

    public MainWindow(MainViewModel viewModel, WindowIcon sharedIcon, Bitmap sharedBrandBitmap) : this()
    {
        _vm = viewModel;
        DataContext = viewModel;
        Icon = sharedIcon;
        BrandIcon.Source = sharedBrandBitmap;

        viewModel.PropertyChanged += OnViewModelPropertyChanged;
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
        Closed -= OnWindowClosed;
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
