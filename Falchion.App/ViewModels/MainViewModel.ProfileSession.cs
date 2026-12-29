using System.IO;
using System.Text.Json;
using Falchion.App.Models;
using Falchion.Protocol;

namespace Falchion.App.ViewModels;

public sealed partial class MainViewModel
{
    private void ApplySavedTouchBindings()
    {
        foreach (var zone in TouchZones)
            zone.CurrentTargetCode = _savedTouchBindings.TryGetValue(zone.SourceCode, out var saved) ? saved : null;
        UpdateModifiedCounts();
    }

    private void ResetSessionState()
    {
        _lastSyncedSleepRaw = null;

        foreach (var key in Keys)
            key.CurrentTargetCode = VerifiedCommands.TargetDefault;
        ApplySavedTouchBindings();
        SelectedKeyTarget = VerifiedTargets[0];
        SelectedTouchTarget = SelectedTouchZone?.CurrentTargetCode is { } touchCode
            ? AppCatalogs.FindTargetOption(touchCode)
            : VerifiedTargets[0];

        SelectedTouchLedMode = TouchLedModes[0];
        SelectedSleepTimer = SleepTimers[2];
        SelectedBatteryWarning = BatteryWarnings[2];
        SelectedPowerSaveAction = PowerSaveActions[1];
        SelectedLightingPreset = LightingPresets[0];
        SelectedReactiveSpeed = ReactiveSpeeds[1];
        LightingIsOff = false;
        BrightnessPercent = 50;
        ApplySwatch(ColorSwatches[0]);
    }

    private string? RecordSetting(VerifiedCommand command, bool succeeded)
    {
        var report = command.CopyReport65();
        if (!succeeded)
        {
            if (report[2] == 0x38)
                _lastSyncedSleepRaw = null;
            return null;
        }

        switch (report[2])
        {
            case 0x20:
                return RecordBinding(report[3], report[5]);
            case 0x0A:
                SelectedTouchLedMode = TouchLedModes.First(m => (byte)m.Value == report[5]);
                break;
            case 0x38:
                SelectedSleepTimer = SleepTimers.First(s => (byte)s.Value == report[5]);
                _lastSyncedSleepRaw = null;
                break;
            case 0x39:
                SelectedPowerSaveAction = PowerSaveActions.First(a => (byte)a.Value == report[5]);
                break;
            case 0x3A:
                SelectedBatteryWarning = BatteryWarnings.First(w => (byte)w.Value == report[5]);
                break;
            case 0x2C:
                RecordLighting(report);
                break;
        }

        return null;
    }

    private string? RecordBinding(byte source, byte target)
    {
        if (Keys.FirstOrDefault(k => k.FirmwareKeyCode == source) is { } key)
        {
            key.CurrentTargetCode = target;
            if (key == SelectedKey)
                SelectedKeyTarget = AppCatalogs.FindTargetOption(target);
            UpdateModifiedCounts();
            return null;
        }

        var zone = TouchZones.First(z => z.SourceCode == source);
        zone.CurrentTargetCode = target;
        if (zone == SelectedTouchZone)
            SelectedTouchTarget = AppCatalogs.FindTargetOption(target);
        UpdateModifiedCounts();
        return PersistTouchBinding(source, target);
    }

    private string? PersistTouchBinding(byte source, byte target)
    {
        if (_touchStateStore is null)
            return null;

        var next = new Dictionary<byte, byte>(_savedTouchBindings)
        {
            [source] = target
        };

        try
        {
            _touchStateStore.Save(next);
            _savedTouchBindings[source] = target;
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return "Could not save touch state";
        }
    }

    private void RecordLighting(byte[] report)
    {
        LightingIsOff = report.AsSpan().SequenceEqual(VerifiedCommands.SetLightingOff());
        if (LightingIsOff)
            return;

        SelectedLightingPreset = LightingPresets.First(p => (byte)p.Preset == report[3]);
        if (SelectedPresetSupportsColor)
            HexColorInput = $"#{report[10]:X2}{report[11]:X2}{report[12]:X2}";
        if (SelectedPresetSupportsBrightness)
            BrightnessPercent = report[6];
        if (SelectedPresetSupportsSpeed)
            SelectedReactiveSpeed = ReactiveSpeeds.First(s => (byte)s.Value == report[5]);
    }
}
