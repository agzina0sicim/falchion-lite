using CommunityToolkit.Mvvm.ComponentModel;
using Falchion.App.Models;
using Falchion.App.Services;
using Falchion.Protocol;

namespace Falchion.App.ViewModels;

public sealed partial class KeyCapViewModel : ObservableObject
{
    public const double UnitSize = 52.0;
    public const double GapSize = 4.0;

    public KeyCapViewModel(PhysicalKey key, double x, double y, double width, double height, bool isIsoEnter = false, AppLocalizer? localizer = null)
    {
        Key = key;
        X = x;
        Y = y;
        Width = width;
        Height = height;
        IsIsoEnter = isIsoEnter;
        _localizer = localizer ?? AppLocalizer.Shared;
        _currentTargetCode = VerifiedCommands.TargetDefault;
    }

    private readonly AppLocalizer _localizer;

    public PhysicalKey Key { get; }
    public string Label => Key.Label;
    public string ShortLabel => Key.Label switch
    {
        "Backspace" => "⌫",
        "Caps Lock" => "Caps",
        "Shift L" => "Shift",
        "Shift R" => "Shift",
        "Space" => _localizer.IsGerman ? "Leertaste" : "Space",
        "Ctrl L" => _localizer.IsGerman ? "Strg" : "Ctrl",
        "Ctrl R" => _localizer.IsGerman ? "Strg" : "Ctrl",
        "AltGr" => "Alt Gr",
        "Ins" => _localizer.IsGerman ? "Einfg" : "Ins",
        "Del" => _localizer.IsGerman ? "Entf" : "Del",
        "PgUp" => _localizer.IsGerman ? "Bild↑" : "PgUp",
        "PgDn" => _localizer.IsGerman ? "Bild↓" : "PgDn",
        _ => Key.Label
    };

    public byte? FirmwareKeyCode => Key.FirmwareKeyCode;
    public string FirmwareCodeHex => FirmwareKeyCode.HasValue ? $"0x{FirmwareKeyCode.Value:X2}" : "—";
    public string AuraCodeHex => $"0x{Key.AuraCode:X2}";
    public string HidUsageHex => Key.HidUsage.HasValue ? $"0x{Key.HidUsage.Value:X2}" : "—";
    public string? FnFunction => Key.FnFunction;
    public bool HasFnFunction => !string.IsNullOrWhiteSpace(Key.FnFunction);
    public bool IsProtected => !Key.FirmwareKeyCode.HasValue;
    public bool IsIsoEnter { get; }

    public double X { get; }
    public double Y { get; }
    public double Width { get; }
    public double Height { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDefault))]
    [NotifyPropertyChangedFor(nameof(IsModified))]
    [NotifyPropertyChangedFor(nameof(IsDisabled))]
    [NotifyPropertyChangedFor(nameof(TargetLabel))]
    [NotifyPropertyChangedFor(nameof(TargetShortLabel))]
    [NotifyPropertyChangedFor(nameof(ToolTipText))]
    private byte _currentTargetCode;

    [ObservableProperty]
    private bool _isSelected;

    public bool IsDefault => !IsProtected && CurrentTargetCode == VerifiedCommands.TargetDefault;
    public bool IsModified => !IsProtected && CurrentTargetCode != VerifiedCommands.TargetDefault && !IsDisabled;
    public bool IsDisabled => !IsProtected && CurrentTargetCode == VerifiedCommands.TargetDisabled;
    public string TargetLabel => IsProtected ? _localizer["Keys_Protected"] : _localizer.TranslateTarget(CurrentTargetCode);
    public string TargetShortLabel => IsProtected ? string.Empty : AppCatalogs.GetTargetShortLabel(CurrentTargetCode);

    public string ToolTipText
    {
        get
        {
            if (IsProtected)
                return $"{Label} · {_localizer["Keys_Protected"]}";

            var fnPart = HasFnFunction ? $" · Fn: {FnFunction}" : string.Empty;
            return $"{Label} → {TargetLabel}{fnPart}";
        }
    }

    public void NotifyLanguageChanged()
    {
        OnPropertyChanged(nameof(ShortLabel));
        OnPropertyChanged(nameof(TargetLabel));
        OnPropertyChanged(nameof(ToolTipText));
    }

    public static IReadOnlyList<KeyCapViewModel> BuildDeIsoLayout(AppLocalizer? localizer = null)
    {
        var result = new List<KeyCapViewModel>(DeIsoLayout.Keys.Count);

        foreach (var key in DeIsoLayout.Keys)
        {
            var (xUnits, widthUnits, isIsoEnter) = GetKeyGeometry(key);
            var x = xUnits * UnitSize + GapSize / 2.0;
            var y = key.Row * UnitSize + GapSize / 2.0;
            var width = widthUnits * UnitSize - GapSize;
            var height = key.RowSpan * UnitSize - GapSize;
            result.Add(new KeyCapViewModel(key, x, y, width, height, isIsoEnter, localizer));
        }

        return result;
    }

    public static double TotalWidthUnits => 16.0;
    public static double TotalHeightUnits => 5.0;

    private static (double XUnits, double WidthUnits, bool IsIsoEnter) GetKeyGeometry(PhysicalKey key)
    {
        return (key.Row, key.Label) switch
        {
            (0, "Backspace") => (13.0, 2.0, false),
            (0, "Ins") => (15.0, 1.0, false),
            (0, _) => (key.Column, 1.0, false),

            (1, "Tab") => (0.0, 1.5, false),
            (1, "Enter") => (13.5, 1.5, true),
            (1, "Del") => (15.0, 1.0, false),
            (1, _) => (1.5 + (key.Column - 2), 1.0, false),

            (2, "Caps Lock") => (0.0, 1.75, false),
            (2, "PgUp") => (15.0, 1.0, false),
            (2, _) => (1.75 + (key.Column - 2), 1.0, false),

            (3, "Shift L") => (0.0, 1.25, false),
            (3, "<>|") => (1.25, 1.0, false),
            (3, "Shift R") => (12.25, 1.75, false),
            (3, "↑") => (14.0, 1.0, false),
            (3, "PgDn") => (15.0, 1.0, false),
            (3, _) => (2.25 + (key.Column - 2), 1.0, false),

            (4, "Ctrl L") => (0.0, 1.25, false),
            (4, "Win") => (1.25, 1.25, false),
            (4, "Alt") => (2.5, 1.25, false),
            (4, "Space") => (3.75, 6.25, false),
            (4, "AltGr") => (10.0, 1.0, false),
            (4, "Ctrl R") => (11.0, 1.0, false),
            (4, "Fn") => (12.0, 1.0, false),
            (4, "←") => (13.0, 1.0, false),
            (4, "↓") => (14.0, 1.0, false),
            (4, "→") => (15.0, 1.0, false),

            _ => throw new InvalidOperationException($"Unexpected key in DE-ISO layout: row {key.Row}, '{key.Label}'.")
        };
    }
}
