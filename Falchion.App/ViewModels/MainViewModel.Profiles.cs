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
    [NotifyCanExecuteChangedFor(nameof(UpdateSelectedProfileCommand))]
    [NotifyCanExecuteChangedFor(nameof(RenameSelectedProfileCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteSelectedProfileCommand))]
    private ProfileItemViewModel? _selectedProfile;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCurrentProfileCommand))]
    private string _newProfileName = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RenameSelectedProfileCommand))]
    private string _renameProfileName = string.Empty;

    [ObservableProperty]
    private bool _hasProfiles;

    public bool HasSelectedProfile => SelectedProfile is not null;

    private bool CanSaveCurrentProfile => !string.IsNullOrWhiteSpace(NewProfileName) && NewProfileName.Trim().Length <= 48;
    private bool CanUpdateSelectedProfile => SelectedProfile is not null;
    private bool CanRenameSelectedProfile => SelectedProfile is not null && !string.IsNullOrWhiteSpace(RenameProfileName) && RenameProfileName.Trim().Length <= 48;
    private bool CanApplySelectedProfile => SelectedProfile is not null && CanWrite && !IsBusy;

    partial void OnSelectedProfileChanged(ProfileItemViewModel? value)
    {
        RenameProfileName = value?.Name ?? string.Empty;
    }

    private void LoadProfilesFromStore()
    {
        if (_profileStore is null)
            return;

        try
        {
            Profiles.Clear();
            foreach (var profile in _profileStore.Load())
                Profiles.Add(new ProfileItemViewModel(profile, L));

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

    private DeviceProfile CaptureCurrentProfile(string name)
    {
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

        return new DeviceProfile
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
    }

    [RelayCommand(CanExecute = nameof(CanSaveCurrentProfile))]
    private void SaveCurrentProfile()
    {
        var name = NewProfileName.Trim();
        if (string.IsNullOrEmpty(name))
            return;

        var profile = CaptureCurrentProfile(name);
        var existingIndex = FindProfileIndexByName(name);
        var vmItem = new ProfileItemViewModel(profile, L);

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

    [RelayCommand(CanExecute = nameof(CanUpdateSelectedProfile))]
    private void UpdateSelectedProfile()
    {
        if (SelectedProfile is null)
            return;

        var idx = Profiles.IndexOf(SelectedProfile);
        if (idx < 0)
            return;

        var updated = CaptureCurrentProfile(SelectedProfile.Name);
        var vmItem = new ProfileItemViewModel(updated, L);
        Profiles[idx] = vmItem;
        SelectedProfile = vmItem;

        if (!PersistProfiles())
            return;

        ShowBanner(BannerKind.Success, L.Format("Msg_ProfileUpdated", updated.Name));
    }

    [RelayCommand(CanExecute = nameof(CanRenameSelectedProfile))]
    private void RenameSelectedProfile()
    {
        if (SelectedProfile is null)
            return;

        var newName = RenameProfileName.Trim();
        if (string.IsNullOrEmpty(newName))
            return;

        var conflictIdx = FindProfileIndexByName(newName);
        var currentIdx = Profiles.IndexOf(SelectedProfile);
        if (conflictIdx >= 0 && conflictIdx != currentIdx)
        {
            ShowBanner(BannerKind.Warning, L["Msg_ProfileNameExists"]);
            return;
        }

        if (currentIdx < 0)
            return;

        var renamed = SelectedProfile.Profile with { Name = newName };
        var vmItem = new ProfileItemViewModel(renamed, L);
        Profiles[currentIdx] = vmItem;
        SelectedProfile = vmItem;

        if (!PersistProfiles())
            return;

        ShowBanner(BannerKind.Success, L.Format("Msg_ProfileRenamed", newName));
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

    public string ExportProfilesToJson() =>
        BackupService.ExportProfilesJson(Profiles.Select(p => p.Profile).ToArray());

    public bool ImportProfilesFromJson(string json)
    {
        try
        {
            var imported = BackupService.ImportProfilesJson(json);
            var count = 0;
            foreach (var profile in imported)
            {
                var existingIdx = FindProfileIndexByName(profile.Name);
                var item = new ProfileItemViewModel(profile, L);
                if (existingIdx >= 0)
                    Profiles[existingIdx] = item;
                else
                    Profiles.Add(item);
                count++;
            }

            HasProfiles = Profiles.Count > 0;
            SelectedProfile ??= Profiles.FirstOrDefault();
            if (!PersistProfiles())
                return false;

            ShowBanner(BannerKind.Success, L.Format("Msg_ProfilesImported", count));
            return true;
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException)
        {
            ShowBanner(BannerKind.Warning, ex.Message);
            return false;
        }
    }

    public string ExportFullBackupJson()
    {
        var settings = BuildCurrentSettings();
        return BackupService.SerializeBackup(
            settings,
            _savedTouchBindings,
            Profiles.Select(p => p.Profile).ToArray());
    }

    public bool ImportFullBackupJson(string json)
    {
        try
        {
            var (settings, touchBindings, profiles) = BackupService.ParseAndValidateBackup(json);

            if (settings is not null)
            {
                _loadingSettings = true;
                try
                {
                    ApplySettingsObject(settings, explicitSectionOverride: false);
                }
                finally
                {
                    _loadingSettings = false;
                }
                SaveSettings();
            }

            if (touchBindings is not null)
            {
                _savedTouchBindings.Clear();
                foreach (var (k, v) in touchBindings)
                    _savedTouchBindings[k] = v;
                _touchStateStore?.Save(_savedTouchBindings);
                ApplySavedTouchBindings();
            }

            if (profiles is not null)
            {
                Profiles.Clear();
                foreach (var p in profiles)
                    Profiles.Add(new ProfileItemViewModel(p, L));
                HasProfiles = Profiles.Count > 0;
                SelectedProfile = Profiles.FirstOrDefault();
                PersistProfiles();
            }

            NotifyLocalizedPropertiesChanged();
            ShowBanner(BannerKind.Success, L["Msg_BackupImported"]);
            return true;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ShowBanner(BannerKind.Warning, ex.Message);
            return false;
        }
    }

    private int FindProfileIndexByName(string name)
    {
        for (var i = 0; i < Profiles.Count; i++)
        {
            if (string.Equals(Profiles[i].Name, name, StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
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
    internal ProfileItemViewModel(DeviceProfile profile, AppLocalizer? localizer = null)
    {
        Profile = profile;
        Name = profile.Name;
        Summary = BuildSummary(profile, localizer ?? AppLocalizer.Shared);
    }

    internal DeviceProfile Profile { get; }
    public string Name { get; }
    public string Summary { get; }

    public override string ToString() => Name;

    private static string BuildSummary(DeviceProfile p, AppLocalizer loc)
    {
        var light = p.LightingIsOff
            ? loc["PowerSave_LedsOff"]
            : $"{loc.TranslateLightingPreset(p.LightingPreset)} {p.BrightnessPercent}%";
        var extras = new List<string> { light, loc.TranslateSleepShort((byte)p.SleepTimer) };
        if (p.KeyOverrides.Count > 0)
            extras.Add($"{p.KeyOverrides.Count} key(s)");
        if (p.TouchBindings.Count > 0)
            extras.Add($"{p.TouchBindings.Count} touch");
        return string.Join(" · ", extras);
    }
}
