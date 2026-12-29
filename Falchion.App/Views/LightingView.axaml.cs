using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Falchion.App.Models;
using Falchion.App.ViewModels;

namespace Falchion.App.Views;

public sealed partial class LightingView : UserControl
{
    private readonly List<Button> _presetButtons = [];
    private readonly List<Button> _brightnessButtons = [];
    private MainViewModel? _vm;

    public LightingView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Unloaded += (_, _) => DetachViewModel();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        DetachViewModel();

        _vm = DataContext as MainViewModel;
        if (_vm is not null)
            _vm.PropertyChanged += OnVmPropertyChanged;

        UpdatePresetHighlights();
        UpdateBrightnessHighlights();
    }

    private void DetachViewModel()
    {
        if (_vm is not null)
        {
            _vm.PropertyChanged -= OnVmPropertyChanged;
            _vm = null;
        }

        _presetButtons.Clear();
        _brightnessButtons.Clear();
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.SelectedLightingPreset) or nameof(MainViewModel.LightingIsOff))
            UpdatePresetHighlights();
        else if (e.PropertyName == nameof(MainViewModel.BrightnessPercent))
            UpdateBrightnessHighlights();
    }

    private void OnPresetClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.DataContext is LightingPresetInfo preset && DataContext is MainViewModel vm)
        {
            if (!_presetButtons.Contains(btn))
                _presetButtons.Add(btn);
            vm.SelectLightingPresetCommand.Execute(preset);
            UpdatePresetHighlights();
        }
    }

    private void OnPresetLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is Button btn && !_presetButtons.Contains(btn))
        {
            _presetButtons.Add(btn);
            ApplyButtonHighlight(btn);
        }
    }

    private void UpdatePresetHighlights()
    {
        foreach (var btn in _presetButtons)
            ApplyButtonHighlight(btn);
    }

    private void ApplyButtonHighlight(Button btn)
    {
        if (_vm is null || btn.DataContext is not LightingPresetInfo preset)
            return;

        var isSelected = !_vm.LightingIsOff && preset.Preset == _vm.SelectedLightingPreset.Preset;
        btn.Classes.Set("active", isSelected);
    }

    private void OnSwatchClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ColorSwatch swatch } && DataContext is MainViewModel vm)
            vm.ApplySwatchCommand.Execute(swatch);
    }

    private void OnRemoveFavoriteClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ColorSwatch swatch } && DataContext is MainViewModel vm)
            vm.RemoveFavoriteColorCommand.Execute(swatch);
    }

    private void OnBrightnessQuickLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is Button btn && !_brightnessButtons.Contains(btn))
        {
            _brightnessButtons.Add(btn);
            ApplyBrightnessHighlight(btn);
        }
    }

    private void UpdateBrightnessHighlights()
    {
        foreach (var btn in _brightnessButtons)
            ApplyBrightnessHighlight(btn);
    }

    private void ApplyBrightnessHighlight(Button btn)
    {
        if (_vm is null || btn.DataContext is not int step)
            return;

        btn.Classes.Set("active", _vm.BrightnessPercent == step);
    }

    private void OnBrightnessQuickClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: int step } && DataContext is MainViewModel vm)
            vm.SetBrightnessQuickCommand.Execute(step);
    }

    private void OnRemoveRainbowStopClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: GradientStopItemViewModel stop } && DataContext is MainViewModel vm)
            vm.RemoveRainbowStopCommand.Execute(stop);
    }
}
