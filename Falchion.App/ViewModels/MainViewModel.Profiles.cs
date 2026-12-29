using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Falchion.App.Models;
using Falchion.App.Services;
using Falchion.Protocol;

namespace Falchion.App.ViewModels;

public sealed partial class MainViewModel
{
    public ObservableCollection<ProfileItemViewModel> Profiles { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedProfile))]
    [NotifyCanExecuteChangedFor(nameof(ApplySelectedProfileCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteSelectedProfileCommand))]
    private ProfileItemViewModel? _selectedProfile;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCurrentProfileCommand))]
    private string _newProfileName = string.Empty;

    [ObservableProperty]
    private bool _hasProfiles;

    public bool HasSelectedProfile => SelectedProfile is not null;

    private bool CanSaveCurrentProfile => !string.IsNullOrWhiteSpace(NewProfileName) && NewProfileName.Trim().Length <= 48;
    private bool CanApplySelectedProfile => SelectedProfile is not null && CanWrite && !IsBusy;

    private void LoadProfilesFromStore()
    {
        if (_profileStore is null)
            return;

        try
        {
            Profiles.Clear();
            foreach (var profile in _profileStore.Load())
                Profiles.Add(new ProfileItemViewModel(profile));

            HasProfiles = Profiles.Count > 0;
            SelectedProfile = Profiles.FirstOrDefault();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            ShowBanner(BannerKind.Warning, "Could not load profiles");
        }
    }

    private bool PersistProfiles()
    {
        if (_profileStore is null)
            return true;

        try
        {
            _profileStore.Save(Profiles.Select(p => p.Profile).ToArray());
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            ShowBanner(BannerKind.Warning, "Could not save profiles");
            return false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanSaveCurrentProfile))]
    private void SaveCurrentProfile()
    {
        var name = NewProfileName.Trim();
        if (string.IsNullOrEmpty(name))
            return;

        var touchBindings = new Dictionary<string, byte>(StringComparer.Ordinal);
        foreach (var zone in TouchZones)
        {
            if (zone.CurrentTargetCode is { } target)
                touchBindings[zone.SourceCode.ToString("X2")] = target;
        }

        var keyOverrides = new Dictionary<string, byte>(StringComparer.Ordinal);
        foreach (var key in Keys)
        {
            if (!key.IsProtected && key.FirmwareKeyCode is { } src && key.CurrentTargetCode != VerifiedCommands.TargetDefault)
                keyOverrides[src.ToString("X2")] = key.CurrentTargetCode;
        }

        var profile = new DeviceProfile
        {
            Name = name,
            LightingPreset = SelectedLightingPreset.Preset,
            LightingIsOff = LightingIsOff,
            LightR = LightR,
            LightG = LightG,
            LightB = LightB,
            BrightnessPercent = Math.Clamp(BrightnessPercent, 0, 100),
            ReactiveSpeed = SelectedReactiveSpeed.Value,
            TouchLedMode = SelectedTouchLedMode.Value,
            SleepTimer = SelectedSleepTimer.Value,
            BatteryWarning = SelectedBatteryWarning.Value,
            PowerSaveAction = SelectedPowerSaveAction.Value,
            TouchBindings = touchBindings,
            KeyOverrides = keyOverrides
        };

        var existingIndex = -1;
        for (var i = 0; i < Profiles.Count; i++)
        {
            if (string.Equals(Profiles[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                existingIndex = i;
                break;
            }
        }

        var vmItem = new ProfileItemViewModel(profile);
        if (existingIndex >= 0)
            Profiles[existingIndex] = vmItem;
        else
            Profiles.Add(vmItem);

        HasProfiles = Profiles.Count > 0;
        SelectedProfile = vmItem;

        if (!PersistProfiles())
            return;

        NewProfileName = string.Empty;
        ShowBanner(BannerKind.Success, L.Format("Msg_ProfileSaved", name));
    }

    [RelayCommand(CanExecute = nameof(CanApplySelectedProfile))]
    private void ApplySelectedProfile()
    {
        if (SelectedProfile is null || !CanWrite)
            return;

        var p = SelectedProfile.Profile;
        SetBusy(true, L["State_Busy_Profile"]);
        try
        {
            var commands = BuildCommandsForProfile(p);
            foreach (var cmd in commands)
            {
                var res = ExecuteCommand(cmd);
                if (!res.Succeeded)
                    return;
            }

            RefreshStatusInternal(silentIfError: true, announceConnectionChange: false);
            ShowBanner(BannerKind.Success, L.Format("Msg_ProfileApplied", p.Name));
        }
        finally
        {
            SetBusy(false);
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelectedProfile))]
    private void DeleteSelectedProfile()
    {
        if (SelectedProfile is null)
            return;

        var removed = SelectedProfile;
        Profiles.Remove(removed);
        HasProfiles = Profiles.Count > 0;
        SelectedProfile = Profiles.FirstOrDefault();

        if (!PersistProfiles())
            return;

        ShowBanner(BannerKind.Info, L.Format("Msg_ProfileDeleted", removed.Name));
    }

    private static List<VerifiedCommand> BuildCommandsForProfile(DeviceProfile p)
    {
        var cmds = new List<VerifiedCommand>();

        if (p.LightingIsOff)
        {
            cmds.Add(VerifiedCommands.SetLightingOffCommand());
        }
        else
        {
            cmds.Add(p.LightingPreset switch
            {
                LightingEffectPreset.Static => VerifiedCommands.SetLightingStaticCommand(p.LightR, p.LightG, p.LightB, (byte)Math.Clamp(p.BrightnessPercent, 0, 100)),
                LightingEffectPreset.Reactive => VerifiedCommands.SetLightingReactiveCommand(p.LightR, p.LightG, p.LightB, (byte)Math.Clamp(p.BrightnessPercent, 0, 100), p.ReactiveSpeed),
                _ => VerifiedCommands.SetLightingPresetCommand(p.LightingPreset)
            });
        }

        cmds.Add(VerifiedCommands.SetTouchLedModeCommand(p.TouchLedMode));
        cmds.Add(VerifiedCommands.SetSleepTimerCommand(p.SleepTimer));
        cmds.Add(VerifiedCommands.SetBatteryWarningCommand(p.BatteryWarning));
        cmds.Add(VerifiedCommands.SetPowerSaveActionCommand(p.PowerSaveAction));

        foreach (var (zoneHex, target) in p.TouchBindings)
        {
            if (byte.TryParse(zoneHex, System.Globalization.NumberStyles.AllowHexSpecifier, null, out var source))
                cmds.Add(BuildBindingCommand(source, target));
        }

        foreach (var (keyHex, target) in p.KeyOverrides)
        {
            if (byte.TryParse(keyHex, System.Globalization.NumberStyles.AllowHexSpecifier, null, out var source))
                cmds.Add(BuildBindingCommand(source, target));
        }

        return cmds;
    }

    private static VerifiedCommand BuildBindingCommand(byte source, byte target) =>
        target == VerifiedCommands.TargetDefault
            ? VerifiedCommands.ResetActionToDefaultCommand(source)
            : target == VerifiedCommands.TargetDisabled
                ? VerifiedCommands.DisableActionCommand(source)
                : VerifiedCommands.RemapActionCommand(source, target);
}

public sealed class ProfileItemViewModel
{
    internal ProfileItemViewModel(DeviceProfile profile)
    {
        Profile = profile;
        Name = profile.Name;
        Summary = BuildSummary(profile);
    }

    internal DeviceProfile Profile { get; }
    public string Name { get; }
    public string Summary { get; }

    public override string ToString() => Name;

    private static string BuildSummary(DeviceProfile p)
    {
        var light = p.LightingIsOff
            ? "LED Off"
            : $"{p.LightingPreset} {p.BrightnessPercent}%";
        var extras = new List<string> { light, AppCatalogs.FormatSleepRaw((byte)p.SleepTimer) };
        if (p.KeyOverrides.Count > 0)
            extras.Add($"{p.KeyOverrides.Count} key(s)");
        if (p.TouchBindings.Count > 0)
            extras.Add($"{p.TouchBindings.Count} touch");
        return string.Join(" · ", extras);
    }
}
