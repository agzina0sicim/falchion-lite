using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Falchion.App.Models;
using Falchion.App.Services;
using Falchion.Protocol;

namespace Falchion.App.Converters;

public sealed class HexColorToBrushConverter : IValueConverter
{
    public static HexColorToBrushConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string hex && Color.TryParse(hex, out var color))
            return new SolidColorBrush(color);

        return Brushes.Transparent;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class ResourceGeometryConverter : IValueConverter
{
    public static ResourceGeometryConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string key &&
            Application.Current is not null &&
            Application.Current.TryFindResource(key, out var resource) &&
            resource is Geometry geometry)
        {
            return geometry;
        }

        return null;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>
/// Translates catalog option values live whenever the bound language string changes,
/// without mutating option objects (preserving ComboBox SelectedItem equality).
/// </summary>
public sealed class LocalizedOptionConverter : IMultiValueConverter
{
    public static LocalizedOptionConverter Instance { get; } = new();

    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        var item = values.Count > 0 ? values[0] : null;
        var loc = AppLocalizer.Shared;

        return item switch
        {
            ChoiceOption<byte> target => loc.TranslateTarget(target.Value),
            ChoiceOption<TouchLedMode> led => loc.TranslateTouchLedMode(led.Value),
            ChoiceOption<SleepTimerPreset> sleep => loc.TranslateSleepTimer(sleep.Value),
            ChoiceOption<BatteryWarningPreset> warn => loc.TranslateBatteryWarning(warn.Value),
            ChoiceOption<PowerSaveAction> save => loc.TranslatePowerSave(save.Value),
            ChoiceOption<ReactiveSpeed> speed => loc.TranslateReactiveSpeed(speed.Value),
            ChoiceOption<LightingSpeedLevel> level => loc.TranslateSpeedLevel(level.Value),
            ChoiceOption<LightingDirection> dir => loc.TranslateDirection(dir.Value),
            ChoiceOption<LightingWidth> width => loc.TranslateWidth(width.Value),
            ChoiceOption<DirectLedMode> direct => loc.TranslateDirectLedMode(direct.Value),
            LightingPresetInfo preset => loc.TranslateLightingPreset(preset.Preset),
            byte code => loc.TranslateTouchZone(code),
            _ => item?.ToString() ?? string.Empty
        };
    }
}
