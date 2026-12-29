using Avalonia.Controls;
using Avalonia.Interactivity;
using Falchion.App.ViewModels;
using Falchion.Protocol;

namespace Falchion.App.Views;

public sealed partial class TouchView : UserControl
{
    public TouchView()
    {
        InitializeComponent();
    }

    private void OnZoneButtonClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: TouchZoneViewModel zone } && DataContext is MainViewModel vm)
            vm.SelectTouchZoneCommand.Execute(zone);
    }

    private void OnBatteryLedModeClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
            vm.SelectTouchLedModeCommand.Execute(TouchLedMode.BatteryMode);
    }

    private void OnSyncLedModeClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
            vm.SelectTouchLedModeCommand.Execute(TouchLedMode.SyncWithKeyboard);
    }
}
