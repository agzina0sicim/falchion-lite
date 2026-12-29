using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Falchion.App.Models;
using Falchion.App.Services;
using Falchion.Hid;
using Falchion.Protocol;

namespace Falchion.App.ViewModels;

public sealed partial class GradientStopItemViewModel : ObservableObject
{
    private readonly Action _onChanged;
    private bool _syncing;

    public GradientStopItemViewModel(byte positionPercent, byte r, byte g, byte b, Action onChanged)
    {
        _onChanged = onChanged;
        _positionPercent = positionPercent;
        _r = r;
        _g = g;
        _b = b;
        _hexInput = $"#{r:X2}{g:X2}{b:X2}";
        _previewBrush = new SolidColorBrush(Color.FromRgb(r, g, b));
    }

    [ObservableProperty]
    private int _positionPercent;

    [ObservableProperty]
    private byte _r;

    [ObservableProperty]
    private byte _g;

    [ObservableProperty]
    private byte _b;

    [ObservableProperty]
    private string _hexInput;

    [ObservableProperty]
    private string _hexError = string.Empty;

    [ObservableProperty]
    private IBrush _previewBrush;

    [ObservableProperty]
    private bool _canRemove = true;

    partial void OnPositionPercentChanged(int value)
    {
        var clamped = Math.Clamp(value, 0, 100);
        if (clamped != value)
        {
            PositionPercent = clamped;
            return;
        }
        if (!_syncing)
            _onChanged();
    }

    partial void OnHexInputChanged(string value)
    {
        if (_syncing)
            return;

        if (MainViewModel.TryParseHexRgb(value, out var normalized, out var r, out var g, out var b))
        {
            _syncing = true;
            try
            {
                R = r;
                G = g;
                B = b;
                HexError = string.Empty;
                PreviewBrush = new SolidColorBrush(Color.FromRgb(r, g, b));
                if (!string.Equals(value, normalized, StringComparison.Ordinal))
                    HexInput = normalized;
            }
            finally
            {
                _syncing = false;
            }
            _onChanged();
        }
        else
        {
            HexError = "#RRGGBB";
        }
    }

    public Falchion.Protocol.GradientStop ToProtocolStop() => new((byte)Math.Clamp(PositionPercent, 0, 100), R, G, B);
}

public sealed partial class MainViewModel
{
    private static readonly HashSet<string> AccentKeyLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        "W", "A", "S", "D", "↑", "↓", "←", "→"
    };

    public ObservableCollection<GradientStopItemViewModel> RainbowStops { get; } = [];

    [ObservableProperty]
    private bool _lightingDoubleColorEnabled;

    [ObservableProperty]
    private byte _light2R = 0xFF;

    [ObservableProperty]
    private byte _light2G = 0x00;

    [ObservableProperty]
    private byte _light2B = 0xFF;

    [ObservableProperty]
    private string _hexColor2Input = "#FF00FF";

    [ObservableProperty]
    private string _hexColor2Error = string.Empty;

    [ObservableProperty]
    private IBrush _preview2Brush = new SolidColorBrush(Color.FromRgb(0xFF, 0x00, 0xFF));

    [ObservableProperty]
    private bool _lightingRandomEnabled;

    [ObservableProperty]
    private ChoiceOption<LightingSpeedLevel> _selectedLightingSpeedLevel = AppCatalogs.LightingSpeedLevels[1];

    [ObservableProperty]
    private ChoiceOption<LightingDirection> _selectedLightingDirection = AppCatalogs.LightingDirections[0];

    [ObservableProperty]
    private ChoiceOption<LightingDirection> _selectedQuicksandDirection = AppCatalogs.QuicksandDirections[1];

    [ObservableProperty]
    private ChoiceOption<LightingWidth> _selectedLightingWidth = AppCatalogs.LightingWidths[2];

    [ObservableProperty]
    private bool _lightingBackgroundEnabled;

    [ObservableProperty]
    private byte _bgR = 0x00;

    [ObservableProperty]
    private byte _bgG = 0xFF;

    [ObservableProperty]
    private byte _bgB = 0xFF;

    [ObservableProperty]
    private string _hexBgColorInput = "#00FFFF";

    [ObservableProperty]
    private string _hexBgColorError = string.Empty;

    [ObservableProperty]
    private IBrush _bgPreviewBrush = new SolidColorBrush(Color.FromRgb(0x00, 0xFF, 0xFF));

    [ObservableProperty]
    private ChoiceOption<DirectLedMode> _selectedDirectLedMode = AppCatalogs.DirectLedModes[1];

    [ObservableProperty]
    private byte _directAccentR = 0xF5;

    [ObservableProperty]
    private byte _directAccentG = 0x9E;

    [ObservableProperty]
    private byte _directAccentB = 0x0B;

    [ObservableProperty]
    private string _directAccentHexInput = "#F59E0B";

    [ObservableProperty]
    private string _directAccentHexError = string.Empty;

    [ObservableProperty]
    private IBrush _directAccentPreviewBrush = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));

    [ObservableProperty]
    private bool _isDirectModeActive;

    [ObservableProperty]
    private string _directLedStatusText = string.Empty;

    public bool SelectedPresetSupportsDoubleColor => SelectedLightingPreset.SupportsDoubleColor;
    public bool SelectedPresetSupportsRandom => SelectedLightingPreset.SupportsRandom;
    public bool SelectedPresetSupportsDirection => SelectedLightingPreset.SupportsDirection;
    public bool SelectedPresetSupportsQuicksandDirection => SelectedLightingPreset.SupportsQuicksandDirection;
    public bool SelectedPresetSupportsWidth => SelectedLightingPreset.SupportsWidth;
    public bool SelectedPresetSupportsBackground => SelectedLightingPreset.SupportsBackground;
    public bool SelectedPresetSupportsGradientStops => SelectedLightingPreset.SupportsGradientStops;
    public bool IsDirectAccentVisible => SelectedDirectLedMode.Value == DirectLedMode.WasdArrows;
    public bool CanAddRainbowStop => RainbowStops.Count < 7;
    public bool CanRemoveRainbowStop => RainbowStops.Count > 2;

    internal static bool TryParseHexRgb(string? input, out string normalizedHex, out byte r, out byte g, out byte b)
        => TryParseHexColor(input, out normalizedHex, out r, out g, out b);

    private void InitializeExtendedLightingDefaults()
    {
        SelectedLightingSpeedLevel = LightingSpeedLevels[1]; // Normal
        SelectedLightingDirection = LightingDirections[0]; // Right
        SelectedQuicksandDirection = QuicksandDirections[1]; // Down
        SelectedLightingWidth = LightingWidths[2]; // High
        SelectedDirectLedMode = DirectLedModes[1]; // WASD + Arrows
        ResetRainbowStopsInternal();
    }

    private void ResetExtendedLightingSession()
    {
        LightingDoubleColorEnabled = false;
        LightingRandomEnabled = false;
        LightingBackgroundEnabled = false;
        IsDirectModeActive = false;
        DirectLedStatusText = string.Empty;
        SelectedLightingSpeedLevel = LightingSpeedLevels[1];
        SelectedLightingDirection = LightingDirections[0];
        SelectedQuicksandDirection = QuicksandDirections[1];
        SelectedLightingWidth = LightingWidths[2];
        ResetRainbowStopsInternal();
    }

    private void ResetRainbowStopsInternal()
    {
        RainbowStops.Clear();
        foreach (var stop in VerifiedCommands.DefaultRainbowStops)
            RainbowStops.Add(new GradientStopItemViewModel(stop.PositionPercent, stop.R, stop.G, stop.B, OnRainbowStopEdited));
        NotifyRainbowStopCountChanged();
    }

    private void NotifyRainbowStopCountChanged()
    {
        var canRemove = RainbowStops.Count > 2;
        foreach (var stop in RainbowStops)
            stop.CanRemove = canRemove;
        OnPropertyChanged(nameof(CanAddRainbowStop));
        OnPropertyChanged(nameof(CanRemoveRainbowStop));
    }

    private void OnRainbowStopEdited()
    {
        // Reserved for future live gradient feedback; stops are read directly in BuildCurrentLightingCommand().
    }

    partial void OnSelectedDirectLedModeChanged(ChoiceOption<DirectLedMode> value)
        => OnPropertyChanged(nameof(IsDirectAccentVisible));

    partial void OnSelectedLightingSpeedLevelChanged(ChoiceOption<LightingSpeedLevel> value)
    {
        if (_syncingColor)
            return;

        _syncingColor = true;
        try
        {
            SelectedReactiveSpeed = ReactiveSpeeds.First(s => s.Value == ToReactiveSpeed(value.Value));
        }
        finally
        {
            _syncingColor = false;
        }

        if (SelectedPresetSupportsSpeed)
            RequestLiveColorPreview();
    }

    partial void OnHexColor2InputChanged(string value)
    {
        if (_syncingColor)
            return;

        if (TryParseHexColor(value, out _, out var r, out var g, out var b))
        {
            _syncingColor = true;
            try
            {
                Light2R = r;
                Light2G = g;
                Light2B = b;
                HexColor2Error = string.Empty;
                Preview2Brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            }
            finally
            {
                _syncingColor = false;
            }
            RequestLiveColorPreview();
        }
        else
        {
            HexColor2Error = "#RRGGBB";
        }
    }

    partial void OnHexBgColorInputChanged(string value)
    {
        if (_syncingColor)
            return;

        if (TryParseHexColor(value, out _, out var r, out var g, out var b))
        {
            _syncingColor = true;
            try
            {
                BgR = r;
                BgG = g;
                BgB = b;
                HexBgColorError = string.Empty;
                BgPreviewBrush = new SolidColorBrush(Color.FromRgb(r, g, b));
            }
            finally
            {
                _syncingColor = false;
            }
            RequestLiveColorPreview();
        }
        else
        {
            HexBgColorError = "#RRGGBB";
        }
    }

    partial void OnDirectAccentHexInputChanged(string value)
    {
        if (_syncingColor)
            return;

        if (TryParseHexColor(value, out _, out var r, out var g, out var b))
        {
            DirectAccentR = r;
            DirectAccentG = g;
            DirectAccentB = b;
            DirectAccentHexError = string.Empty;
            DirectAccentPreviewBrush = new SolidColorBrush(Color.FromRgb(r, g, b));
        }
        else
        {
            DirectAccentHexError = "#RRGGBB";
        }
    }

    [RelayCommand]
    private void AddRainbowStop()
    {
        if (RainbowStops.Count >= 7)
            return;

        var last = RainbowStops[^1];
        var nextPos = (byte)Math.Min(100, last.PositionPercent + 10);
        if (last.PositionPercent >= 100 && RainbowStops.Count >= 1)
        {
            var prev = RainbowStops[^2];
            nextPos = (byte)Math.Clamp((prev.PositionPercent + 100) / 2, 0, 100);
            RainbowStops.Insert(RainbowStops.Count - 1,
                new GradientStopItemViewModel(nextPos, 0xFF, 0xFF, 0xFF, OnRainbowStopEdited));
        }
        else
        {
            RainbowStops.Add(new GradientStopItemViewModel(nextPos, 0xFF, 0xFF, 0xFF, OnRainbowStopEdited));
        }

        NotifyRainbowStopCountChanged();
    }

    [RelayCommand]
    private void RemoveRainbowStop(GradientStopItemViewModel? item)
    {
        if (item is null || RainbowStops.Count <= 2)
            return;

        if (RainbowStops.Remove(item))
            NotifyRainbowStopCountChanged();
    }

    [RelayCommand]
    private void ResetRainbowStops() => ResetRainbowStopsInternal();

    private VerifiedCommand BuildCurrentLightingCommand()
    {
        var brightness = (byte)Math.Clamp(BrightnessPercent, 0, 100);
        var speedLevel = SelectedLightingSpeedLevel.Value;

        return SelectedLightingPreset.Preset switch
        {
            LightingEffectPreset.Static =>
                VerifiedCommands.SetLightingStaticCommand(LightR, LightG, LightB, brightness),
            LightingEffectPreset.Breathing when LightingDoubleColorEnabled =>
                VerifiedCommands.SetLightingDoubleColorCommand(
                    LightingEffectPreset.Breathing,
                    LightR, LightG, LightB,
                    Light2R, Light2G, Light2B,
                    brightness),
            LightingEffectPreset.Breathing =>
                VerifiedCommands.SetLightingBreathingCommand(LightR, LightG, LightB, brightness),
            LightingEffectPreset.Reactive when LightingDoubleColorEnabled =>
                VerifiedCommands.SetLightingDoubleColorCommand(
                    LightingEffectPreset.Reactive,
                    LightR, LightG, LightB,
                    Light2R, Light2G, Light2B,
                    brightness,
                    SelectedReactiveSpeed.Value),
            LightingEffectPreset.Reactive =>
                VerifiedCommands.SetLightingReactiveCommand(
                    LightR, LightG, LightB, brightness, SelectedReactiveSpeed.Value),
            LightingEffectPreset.Rainbow =>
                VerifiedCommands.SetLightingRainbowCommand(
                    brightness,
                    SelectedLightingDirection.Value,
                    SelectedLightingWidth.Value,
                    BuildRainbowStopArray()),
            LightingEffectPreset.Ripple =>
                VerifiedCommands.SetLightingRippleCommand(brightness, SelectedLightingWidth.Value),
            LightingEffectPreset.StarryNight =>
                VerifiedCommands.SetLightingStarryNightCommand(
                    LightR, LightG, LightB, brightness, ToStarryNightSpeed(speedLevel)),
            LightingEffectPreset.Quicksand =>
                VerifiedCommands.SetLightingQuicksandCommand(
                    brightness,
                    ToQuicksandSpeed(speedLevel),
                    SelectedQuicksandDirection.Value,
                    LightingRandomEnabled),
            LightingEffectPreset.Current =>
                VerifiedCommands.SetLightingCurrentCommand(
                    LightR, LightG, LightB, brightness, LightingBackgroundEnabled, BgR, BgG, BgB),
            LightingEffectPreset.Raindrop =>
                VerifiedCommands.SetLightingRaindropCommand(
                    LightR, LightG, LightB, brightness, ToRaindropSpeed(speedLevel),
                    LightingBackgroundEnabled, BgR, BgG, BgB),
            _ => VerifiedCommands.SetLightingPresetCommand(SelectedLightingPreset.Preset)
        };
    }

    private IReadOnlyList<Falchion.Protocol.GradientStop> BuildRainbowStopArray()
    {
        if (RainbowStops.Count is < 2 or > 7)
            return VerifiedCommands.DefaultRainbowStops;

        return RainbowStops.Select(s => s.ToProtocolStop()).ToArray();
    }

    private DirectLedFrame BuildDirectLedFrameForCurrentMode()
    {
        if (SelectedDirectLedMode.Value == DirectLedMode.Solid)
            return VerifiedCommands.BuildSolidDirectLedFrame(LightR, LightG, LightB);

        var accentAddresses = DeIsoLayout.Keys
            .Where(k => AccentKeyLabels.Contains(k.Label))
            .Select(k => k.AuraCode)
            .ToHashSet();

        var leds = new DirectLedColor[VerifiedCommands.DirectLedCount];
        var index = 0;
        for (var row = 0; row < 8; row++)
        {
            for (var col = 0; col < 18; col++)
            {
                var addr = (byte)((col << 3) | row);
                var isAccent = accentAddresses.Contains(addr);
                leds[index++] = isAccent
                    ? new DirectLedColor(addr, DirectAccentR, DirectAccentG, DirectAccentB)
                    : new DirectLedColor(addr, LightR, LightG, LightB);
            }
        }

        return VerifiedCommands.BuildDirectLedFrame(leds);
    }

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private void ApplyDirectLedFrame()
    {
        var writable = IsWiredConnected && _wiredTransport.SupportsWrites;
        if (!writable || _wiredTransport is not IDirectLedTransport directTransport)
        {
            var msg = L["Msg_DirectLedUnsupported"];
            DirectLedStatusText = msg;
            InsertLogEntry(LogEntryViewModel.ForDiagnostic(
                commandName: "DirectLedFrame",
                description: "C0 81 × 10",
                statusSummary: L["Info_Blocked"],
                detailSummary: msg,
                rawTxHex: string.Empty,
                rawRxHex: null,
                elapsedMs: null,
                isSuccess: false,
                error: msg,
                timestampUtc: DateTimeOffset.UtcNow));
            ShowBanner(BannerKind.Warning, msg);
            return;
        }

        QueryWiredFirmware();
        if (Firmware.Version is null)
        {
            var msg = "Firmware not readable";
            DirectLedStatusText = msg;
            ShowBanner(BannerKind.Warning, msg);
            return;
        }

        var frame = BuildDirectLedFrameForCurrentMode();
        DirectLedExecutionResult result;
        try
        {
            result = directTransport.SendDirectLedFrame(frame);
        }
        catch (Exception ex) when (IsStatusError(ex))
        {
            result = new DirectLedExecutionResult(
                IsDryRun: false,
                AckMatched: false,
                AckReport65: null,
                ElapsedMs: null,
                TimestampUtc: DateTimeOffset.UtcNow.ToString("O"),
                Error: ex.Message);
        }

        var ackHex = result.AckReport65 is { Length: > 1 } ack
            ? Convert.ToHexString(ack.AsSpan(1))
            : null;
        var timing = result.ElapsedMs ?? 0;
        var summary = result.Succeeded ? $"C0 82 90 ACK ({timing} ms)" : (result.Error ?? "No ACK");

        InsertLogEntry(LogEntryViewModel.ForDiagnostic(
            commandName: "DirectLedFrame",
            description: $"C0 81 × {frame.PacketCount} ({SelectedDirectLedMode.Label})",
            statusSummary: result.Succeeded ? "OK" : "FAIL",
            detailSummary: summary,
            rawTxHex: frame.FirstPacketPayloadHex(),
            rawRxHex: ackHex,
            elapsedMs: result.ElapsedMs,
            isSuccess: result.Succeeded,
            error: result.Error,
            timestampUtc: DateTimeOffset.TryParse(result.TimestampUtc, out var ts) ? ts : DateTimeOffset.UtcNow));

        if (result.Succeeded)
        {
            IsDirectModeActive = true;
            var msg = L.Format("Msg_DirectLedApplied", timing);
            DirectLedStatusText = msg;
            ShowBanner(BannerKind.Success, msg);
        }
        else
        {
            var msg = L.Format("Msg_DirectLedFailed", result.Error ?? "ACK mismatch");
            DirectLedStatusText = msg;
            ShowBanner(BannerKind.Danger, msg);
        }
    }

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private void ExitDirectLedMode()
    {
        var res = ExecuteCommand(BuildCurrentLightingCommand());
        if (res.Succeeded)
        {
            IsDirectModeActive = false;
            DirectLedStatusText = string.Empty;
        }
    }

    private void RecordExtendedLighting(byte[] report, LightingPresetInfo preset)
    {
        IsDirectModeActive = false;

        if (preset.SupportsDoubleColor)
        {
            var isDouble = report[7] == (byte)LightingColorMode.Double;
            LightingDoubleColorEnabled = isDouble;
            if (isDouble)
            {
                Light2R = report[13];
                Light2G = report[14];
                Light2B = report[15];
                HexColor2Input = $"#{report[13]:X2}{report[14]:X2}{report[15]:X2}";
                HexColor2Error = string.Empty;
                Preview2Brush = new SolidColorBrush(Color.FromRgb(report[13], report[14], report[15]));
            }
        }

        if (preset.SupportsRandom)
            LightingRandomEnabled = report[7] == (byte)LightingColorMode.Random;

        if (preset.SupportsDirection && Enum.IsDefined((LightingDirection)report[8]))
        {
            var opt = LightingDirections.FirstOrDefault(d => (byte)d.Value == report[8]);
            if (opt is not null)
                SelectedLightingDirection = opt;
        }

        if (preset.SupportsQuicksandDirection && Enum.IsDefined((LightingDirection)report[8]))
        {
            var opt = QuicksandDirections.FirstOrDefault(d => (byte)d.Value == report[8]);
            if (opt is not null)
                SelectedQuicksandDirection = opt;
        }

        if (preset.SupportsWidth && Enum.IsDefined((LightingWidth)report[9]))
        {
            var opt = LightingWidths.FirstOrDefault(w => (byte)w.Value == report[9]);
            if (opt is not null)
                SelectedLightingWidth = opt;
        }

        if (preset.SupportsBackground)
        {
            var bgOff = report[16] == 0xFF && report[17] == 0xFF && report[18] == 0x00;
            var bgZero = report[16] == 0 && report[17] == 0 && report[18] == 0;
            LightingBackgroundEnabled = !bgOff && !bgZero;
            if (LightingBackgroundEnabled)
            {
                BgR = report[16];
                BgG = report[17];
                BgB = report[18];
                HexBgColorInput = $"#{report[16]:X2}{report[17]:X2}{report[18]:X2}";
                HexBgColorError = string.Empty;
                BgPreviewBrush = new SolidColorBrush(Color.FromRgb(report[16], report[17], report[18]));
            }
        }

        if (preset.SupportsSpeed)
        {
            var level = preset.Preset switch
            {
                LightingEffectPreset.Reactive => FromReactiveSpeed((ReactiveSpeed)report[5]),
                LightingEffectPreset.StarryNight => FromStarryNightSpeed((StarryNightSpeed)report[5]),
                LightingEffectPreset.Quicksand => FromQuicksandSpeed((QuicksandSpeed)report[5]),
                LightingEffectPreset.Raindrop => FromRaindropSpeed((RaindropSpeed)report[5]),
                _ => LightingSpeedLevel.Normal
            };
            SelectedLightingSpeedLevel = LightingSpeedLevels.First(s => s.Value == level);
            SelectedReactiveSpeed = ReactiveSpeeds.First(s => s.Value == ToReactiveSpeed(level));
        }
    }

    private static ReactiveSpeed ToReactiveSpeed(LightingSpeedLevel level) => level switch
    {
        LightingSpeedLevel.Slow => ReactiveSpeed.Slow,
        LightingSpeedLevel.Fast => ReactiveSpeed.Fast,
        _ => ReactiveSpeed.Normal
    };

    private static StarryNightSpeed ToStarryNightSpeed(LightingSpeedLevel level) => level switch
    {
        LightingSpeedLevel.Slow => StarryNightSpeed.Slow,
        LightingSpeedLevel.Fast => StarryNightSpeed.Fast,
        _ => StarryNightSpeed.Normal
    };

    private static QuicksandSpeed ToQuicksandSpeed(LightingSpeedLevel level) => level switch
    {
        LightingSpeedLevel.Slow => QuicksandSpeed.Slow,
        LightingSpeedLevel.Fast => QuicksandSpeed.Fast,
        _ => QuicksandSpeed.Normal
    };

    private static RaindropSpeed ToRaindropSpeed(LightingSpeedLevel level) => level switch
    {
        LightingSpeedLevel.Slow => RaindropSpeed.Slow,
        LightingSpeedLevel.Fast => RaindropSpeed.Fast,
        _ => RaindropSpeed.Normal
    };

    private static LightingSpeedLevel FromReactiveSpeed(ReactiveSpeed s) => s switch
    {
        ReactiveSpeed.Slow => LightingSpeedLevel.Slow,
        ReactiveSpeed.Fast => LightingSpeedLevel.Fast,
        _ => LightingSpeedLevel.Normal
    };

    private static LightingSpeedLevel FromStarryNightSpeed(StarryNightSpeed s) => s switch
    {
        StarryNightSpeed.Slow => LightingSpeedLevel.Slow,
        StarryNightSpeed.Fast => LightingSpeedLevel.Fast,
        _ => LightingSpeedLevel.Normal
    };

    private static LightingSpeedLevel FromQuicksandSpeed(QuicksandSpeed s) => s switch
    {
        QuicksandSpeed.Slow => LightingSpeedLevel.Slow,
        QuicksandSpeed.Fast => LightingSpeedLevel.Fast,
        _ => LightingSpeedLevel.Normal
    };

    private static LightingSpeedLevel FromRaindropSpeed(RaindropSpeed s) => s switch
    {
        RaindropSpeed.Slow => LightingSpeedLevel.Slow,
        RaindropSpeed.Fast => LightingSpeedLevel.Fast,
        _ => LightingSpeedLevel.Normal
    };
}
