using System.ComponentModel;
using Falchion.App.Models;
using Falchion.Protocol;

namespace Falchion.App.Services;

public sealed class AppLocalizer : INotifyPropertyChanged
{
    private string _language = "en";

    public event PropertyChangedEventHandler? PropertyChanged;

    public static AppLocalizer Shared { get; } = new();

    public string Language
    {
        get => _language;
        set
        {
            var normalized = Normalize(value);
            if (string.Equals(_language, normalized, StringComparison.Ordinal))
                return;

            _language = normalized;
            Shared.LanguageInternal(normalized);
            NotifyChanged();
        }
    }

    private void LanguageInternal(string normalized)
    {
        if (string.Equals(_language, normalized, StringComparison.Ordinal))
            return;

        _language = normalized;
        NotifyChanged();
    }

    private void NotifyChanged()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsGerman)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsEnglish)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item"));
    }

    public bool IsGerman => string.Equals(_language, "de", StringComparison.Ordinal);
    public bool IsEnglish => !IsGerman;

    public string this[string key] => Get(key);

    public string Get(string key)
    {
        var table = IsGerman ? DeStrings : EnStrings;
        if (table.TryGetValue(key, out var localized))
            return localized;

        return EnStrings.TryGetValue(key, out var fallback) ? fallback : key;
    }

    public string Format(string key, params object[] args) =>
        string.Format(Get(key), args);

    public static string Normalize(string? language) =>
        string.Equals(language?.Trim(), "de", StringComparison.OrdinalIgnoreCase) ? "de" : "en";

    public string TranslateTarget(byte targetCode) => targetCode switch
    {
        VerifiedCommands.TargetDefault => Get("Target_Default"),
        VerifiedCommands.TargetDisabled => Get("Target_Disable"),
        VerifiedCommands.TargetMediaPlayPause => Get("Target_PlayPause"),
        VerifiedCommands.TargetMediaNext => Get("Target_NextTrack"),
        VerifiedCommands.TargetMediaPrev => Get("Target_PrevTrack"),
        VerifiedCommands.TargetMediaStop => Get("Target_Stop"),
        VerifiedCommands.TargetMediaVolumeUp => Get("Target_VolUp"),
        VerifiedCommands.TargetMediaVolumeDown => Get("Target_VolDown"),
        VerifiedCommands.TargetZoom => "Zoom",
        0x0F => Get("Key_Backspace"),
        0x1E => Get("Key_CapsLock"),
        0x2C => Get("Key_ShiftL"),
        0x39 => Get("Key_ShiftR"),
        0x3A => Get("Key_CtrlL"),
        0x40 => Get("Key_CtrlR"),
        0x3D => Get("Key_Space"),
        0x41 => Get("Key_Menu"),
        0x4B => Get("Key_Ins"),
        0x4C => Get("Key_Del"),
        0x50 => Get("Key_Home"),
        0x51 => Get("Key_End"),
        0x55 => Get("Key_PgUp"),
        0x56 => Get("Key_PgDn"),
        0x7D => Get("Key_ScrollLock"),
        _ => VerifiedCommands.VerifiedKeyTargetLabels.TryGetValue(targetCode, out var label)
            ? label
            : Get("Target_Unknown")
    };

    public string TranslateTouchZone(byte sourceCode) => sourceCode switch
    {
        VerifiedCommands.TouchSwipeUp => Get("Zone_SwipeUp"),
        VerifiedCommands.TouchTapTop => Get("Zone_TapTop"),
        VerifiedCommands.TouchTapMiddle => Get("Zone_TapMiddle"),
        VerifiedCommands.TouchTapBottom => Get("Zone_TapBottom"),
        VerifiedCommands.TouchSwipeDown => Get("Zone_SwipeDown"),
        _ => $"0x{sourceCode:X2}"
    };

    public string TranslateTouchLedMode(TouchLedMode mode) => mode switch
    {
        TouchLedMode.BatteryMode => Get("Touch_BatteryLevel"),
        TouchLedMode.SyncWithKeyboard => Get("Touch_Synced"),
        _ => mode.ToString()
    };

    public string TranslateSleepTimer(SleepTimerPreset preset) => preset switch
    {
        SleepTimerPreset.Minutes1 => Get("Sleep_1m"),
        SleepTimerPreset.Minutes2 => Get("Sleep_2m"),
        SleepTimerPreset.Minutes3 => Get("Sleep_3m"),
        SleepTimerPreset.Minutes5 => Get("Sleep_5m"),
        SleepTimerPreset.Minutes10 => Get("Sleep_10m"),
        SleepTimerPreset.Never => Get("Common_Never"),
        _ => "—"
    };

    public string TranslateSleepShort(byte? raw) => raw switch
    {
        null => "—",
        0x00 => Get("Sleep_Short_1m"),
        0x01 => Get("Sleep_Short_2m"),
        0x02 => Get("Sleep_Short_3m"),
        0x03 => Get("Sleep_Short_5m"),
        0x04 => Get("Sleep_Short_10m"),
        0xFF => Get("Common_Never"),
        _ => "—"
    };

    public string TranslateBatteryWarning(BatteryWarningPreset preset) => preset switch
    {
        BatteryWarningPreset.Never => Get("Common_Never"),
        BatteryWarningPreset.Percent10 => "10%",
        BatteryWarningPreset.Percent20 => "20%",
        BatteryWarningPreset.Percent30 => "30%",
        BatteryWarningPreset.Percent40 => "40%",
        BatteryWarningPreset.Percent50 => "50%",
        _ => "—"
    };

    public string TranslatePowerSave(PowerSaveAction action) => action switch
    {
        PowerSaveAction.Off => Get("Common_Off"),
        PowerSaveAction.TurnOffKeyboardLeds => Get("PowerSave_LedsOff"),
        PowerSaveAction.DimKeyboardLeds => Get("PowerSave_Dim"),
        _ => action.ToString()
    };

    public string TranslateReactiveSpeed(ReactiveSpeed speed) => speed switch
    {
        ReactiveSpeed.Slow => Get("Speed_Slow"),
        ReactiveSpeed.Normal => Get("Speed_Normal"),
        ReactiveSpeed.Fast => Get("Speed_Fast"),
        _ => speed.ToString()
    };

    public string TranslateSpeedLevel(LightingSpeedLevel level) => level switch
    {
        LightingSpeedLevel.Slow => Get("Speed_Slow"),
        LightingSpeedLevel.Normal => Get("Speed_Normal"),
        LightingSpeedLevel.Fast => Get("Speed_Fast"),
        _ => level.ToString()
    };

    public string TranslateDirection(LightingDirection dir) => dir switch
    {
        LightingDirection.Right => Get("Dir_Right"),
        LightingDirection.UpRight => Get("Dir_UpRight"),
        LightingDirection.Up => Get("Dir_Up"),
        LightingDirection.UpLeft => Get("Dir_UpLeft"),
        LightingDirection.Left => Get("Dir_Left"),
        LightingDirection.DownLeft => Get("Dir_DownLeft"),
        LightingDirection.Down => Get("Dir_Down"),
        LightingDirection.DownRight => Get("Dir_DownRight"),
        LightingDirection.Center => Get("Dir_Center"),
        _ => dir.ToString()
    };

    public string TranslateWidth(LightingWidth width) => width switch
    {
        LightingWidth.Low => Get("Width_Low"),
        LightingWidth.Normal => Get("Width_Normal"),
        LightingWidth.High => Get("Width_High"),
        _ => width.ToString()
    };

    public string TranslateDirectLedMode(DirectLedMode mode) => mode switch
    {
        DirectLedMode.Solid => Get("Direct_Mode_Solid"),
        DirectLedMode.WasdArrows => Get("Direct_Mode_WasdArrows"),
        _ => mode.ToString()
    };

    public string TranslateLightingPreset(LightingEffectPreset preset) => preset switch
    {
        LightingEffectPreset.Static => Get("Effect_Static"),
        LightingEffectPreset.Breathing => Get("Effect_Breathing"),
        LightingEffectPreset.ColorCycle => Get("Effect_ColorCycle"),
        LightingEffectPreset.Reactive => Get("Effect_Reactive"),
        LightingEffectPreset.Rainbow => Get("Effect_Rainbow"),
        LightingEffectPreset.Ripple => Get("Effect_Ripple"),
        LightingEffectPreset.StarryNight => Get("Effect_StarryNight"),
        LightingEffectPreset.Quicksand => Get("Effect_Quicksand"),
        LightingEffectPreset.Current => Get("Effect_Current"),
        LightingEffectPreset.Raindrop => Get("Effect_Raindrop"),
        _ => preset.ToString()
    };

    private static readonly Dictionary<string, string> EnStrings = new(StringComparer.Ordinal)
    {
        // Navigation
        ["Nav_Keys"] = "Keys",
        ["Nav_Touch"] = "Touch Bar",
        ["Nav_Lighting"] = "Lighting",
        ["Nav_Power"] = "Power",
        ["Nav_Info"] = "Info",

        // Common
        ["Common_Apply"] = "Apply",
        ["Common_Reset"] = "Reset",
        ["Common_Disable"] = "Disable",
        ["Common_Cancel"] = "Cancel",
        ["Common_Save"] = "Save",
        ["Common_Delete"] = "Delete",
        ["Common_Copy"] = "Copy",
        ["Common_Clear"] = "Clear",
        ["Common_Refresh"] = "Refresh",
        ["Common_On"] = "On",
        ["Common_Off"] = "Off",
        ["Common_Never"] = "Never",
        ["Common_Confirm"] = "Confirm",
        ["Common_Modified"] = "{0} modified",
        ["Common_View"] = "View",
        ["Common_Close"] = "Close",
        ["Common_Scan"] = "Scan Devices",
        ["Common_Open"] = "Open",
        ["Common_Export"] = "Export",
        ["Common_Import"] = "Import",
        ["Common_Rename"] = "Rename",
        ["Common_Update"] = "Update",
        ["Common_Remove"] = "Remove",
        ["Common_Details"] = "Details",
        ["Common_Unknown"] = "Unknown",

        // Dynamic connection / status strings
        ["Conn_NotConnected"] = "Not connected",
        ["Conn_Connected"] = "Connected",
        ["Conn_WirelessReadOnly"] = "Wireless · Read-only",
        ["Conn_Detail_Wired"] = "Wired (USB)",
        ["Conn_Detail_Wireless"] = "Wireless (read-only)",
        ["Write_WiredOnly"] = "Wired only",
        ["Write_ReadOnly"] = "Read-only",
        ["Charge_Charging"] = "Charging",
        ["Charge_OnBattery"] = "On battery",
        ["Sleep_Label"] = "Sleep",
        ["Bat_Low"] = "Low battery ({0}%)",
        ["Bat_Full"] = "Battery fully charged (100%).",
        ["Tray_Battery"] = "Battery: {0}",
        ["Tray_UpdateAvailable"] = "Update available",

        // Targets / Zones / Effects / Power options
        ["Target_Default"] = "Default",
        ["Target_Disable"] = "Disable",
        ["Target_Disabled"] = "Disabled",
        ["Target_Unknown"] = "Unknown",
        ["Target_PlayPause"] = "Play / Pause",
        ["Target_NextTrack"] = "Next Track",
        ["Target_PrevTrack"] = "Previous Track",
        ["Target_Stop"] = "Stop",
        ["Target_VolUp"] = "Volume Up",
        ["Target_VolDown"] = "Volume Down",
        ["Key_Backspace"] = "Backspace",
        ["Key_CapsLock"] = "Caps Lock",
        ["Key_ShiftL"] = "Shift L",
        ["Key_ShiftR"] = "Shift R",
        ["Key_CtrlL"] = "Ctrl L",
        ["Key_CtrlR"] = "Ctrl R",
        ["Key_Space"] = "Space",
        ["Key_Menu"] = "Menu",
        ["Key_Ins"] = "Ins",
        ["Key_Del"] = "Del",
        ["Key_Home"] = "Home",
        ["Key_End"] = "End",
        ["Key_PgUp"] = "PgUp",
        ["Key_PgDn"] = "PgDn",
        ["Key_ScrollLock"] = "Scroll Lock",
        ["Zone_SwipeUp"] = "Swipe Up",
        ["Zone_TapTop"] = "Tap Top",
        ["Zone_TapMiddle"] = "Tap Middle",
        ["Zone_TapBottom"] = "Tap Bottom",
        ["Zone_SwipeDown"] = "Swipe Down",
        ["Sleep_1m"] = "1 Minute",
        ["Sleep_2m"] = "2 Minutes",
        ["Sleep_3m"] = "3 Minutes",
        ["Sleep_5m"] = "5 Minutes",
        ["Sleep_10m"] = "10 Minutes",
        ["Sleep_Short_1m"] = "1 min",
        ["Sleep_Short_2m"] = "2 min",
        ["Sleep_Short_3m"] = "3 min",
        ["Sleep_Short_5m"] = "5 min",
        ["Sleep_Short_10m"] = "10 min",
        ["PowerSave_LedsOff"] = "LEDs Off",
        ["PowerSave_Dim"] = "Dim",
        ["Speed_Slow"] = "Slow",
        ["Speed_Normal"] = "Normal",
        ["Speed_Fast"] = "Fast",
        ["Dir_Right"] = "→ Right",
        ["Dir_UpRight"] = "↗ Up-Right",
        ["Dir_Up"] = "↑ Up",
        ["Dir_UpLeft"] = "↖ Up-Left",
        ["Dir_Left"] = "← Left",
        ["Dir_DownLeft"] = "↙ Down-Left",
        ["Dir_Down"] = "↓ Down",
        ["Dir_DownRight"] = "↘ Down-Right",
        ["Dir_Center"] = "⇔ Center / Split",
        ["Width_Low"] = "Narrow",
        ["Width_Normal"] = "Normal",
        ["Width_High"] = "Wide",
        ["Direct_Mode_Solid"] = "Solid Color",
        ["Direct_Mode_WasdArrows"] = "WASD + Arrows Accent",
        ["Effect_Static"] = "Static",
        ["Effect_Breathing"] = "Breathing",
        ["Effect_ColorCycle"] = "Color Cycle",
        ["Effect_Reactive"] = "Reactive",
        ["Effect_Rainbow"] = "Rainbow",
        ["Effect_Ripple"] = "Ripple",
        ["Effect_StarryNight"] = "Starry Night",
        ["Effect_Quicksand"] = "Quicksand",
        ["Effect_Current"] = "Current",
        ["Effect_Raindrop"] = "Raindrop",

        // Updates dynamic messages
        ["Upd_NotChecked"] = "Not checked yet",
        ["Upd_Checking"] = "Checking for updates…",
        ["Upd_Available"] = "New version v{0} available.",
        ["Upd_Banner"] = "Update available: v{0}",
        ["Upd_UpToDate"] = "You are up to date ({0}).",
        ["Upd_NoAsset"] = "No compatible Windows installer found in release.",
        ["Upd_Failed"] = "Update check failed.",
        ["Upd_Downloading"] = "Downloading v{0}…",
        ["Upd_DownloadingPct"] = "Downloading v{0} ({1:0}%)…",
        ["Upd_Starting"] = "Starting installer…",
        ["Upd_Canceled"] = "Download canceled.",
        ["Upd_Installing"] = "Installing update v{0}…",

        // Autostart hints
        ["Auto_DisabledInTm"] = "Disabled in Windows Task Manager. Enabling restores the entry.",
        ["Auto_StalePathWith"] = "Outdated path detected: {0}",
        ["Auto_StalePath"] = "Outdated autostart path detected.",
        ["Auto_MissingTray"] = "Autostart entry does not start minimized (--tray missing).",
        ["Auto_Unsupported"] = "Autostart is disabled in a development/test process.",
        ["Auto_Unavailable"] = "Autostart is currently unavailable.",

        // Status & State badges
        ["State_DeviceRead"] = "Read from device",
        ["State_LocalOnly"] = "Local state (cannot be read from device)",
        ["State_SessionOnly"] = "Session state (cannot be read from device)",
        ["State_Busy_Refresh"] = "Refreshing…",
        ["State_Busy_Write"] = "Sending command…",
        ["State_Busy_Profile"] = "Applying profile…",
        ["State_Busy_ResetAll"] = "Resetting keys…",
        ["State_Busy_SelfTest"] = "Running self-test…",

        // Keys view
        ["Keys_Title"] = "Keys",
        ["Keys_Legend_Default"] = "Default",
        ["Keys_Legend_Remapped"] = "Remapped",
        ["Keys_Legend_Disabled"] = "Disabled",
        ["Keys_Legend_Protected"] = "Protected",
        ["Keys_TargetAction"] = "Target Action",
        ["Keys_SearchTarget"] = "Filter actions…",
        ["Keys_PickKey"] = "Pick Key by Press",
        ["Keys_PickingKey"] = "Press any key… (Esc cancels)",
        ["Keys_PickNotMapped"] = "Key is not mapped in the DE-ISO layout.",
        ["Keys_ResetAll"] = "Reset All Modified",
        ["Keys_ResetAllConfirm"] = "Reset {0} modified key(s) to default?",
        ["Keys_FirmwareCode"] = "Firmware Code",
        ["Keys_HidUsage"] = "HID Usage",
        ["Keys_AuraAddress"] = "Aura Address",
        ["Keys_FnFunction"] = "Fn Function",
        ["Keys_Protected"] = "Protected",

        // Gaming Mode (host-side)
        ["Gaming_Title"] = "Gaming Mode (Host)",
        ["Gaming_Status_Off"] = "Off",
        ["Gaming_Status_Active"] = "Active (hook installed)",
        ["Gaming_Status_ActiveFullscreen"] = "Active (fullscreen apps only)",
        ["Gaming_Status_Inactive"] = "Hook inactive",
        ["Gaming_Status_NoLockSelected"] = "No lock selected",
        ["Gaming_Options"] = "Key Locks",
        ["Gaming_BlockWin"] = "Block Win keys (L/R)",
        ["Gaming_BlockAltTab"] = "Block Alt+Tab",
        ["Gaming_BlockAltF4"] = "Block Alt+F4",
        ["Gaming_FullscreenOnly"] = "Only in fullscreen apps",
        ["Gaming_Note"] = "Host-side only (no USB command, no admin rights). Always starts off; limited for elevated windows (UIPI).",
        ["Gaming_HookErrorPrefix"] = "Keyboard lock unavailable:",

        // Touch view
        ["Touch_Title"] = "Touch Bar",
        ["Touch_Action"] = "Action",
        ["Touch_BarLighting"] = "Bar Lighting",
        ["Touch_BatteryLevel"] = "Battery Level",
        ["Touch_Synced"] = "Synced",
        ["Touch_Note"] = "Last binding confirmed in this app (cannot be read back from device).",

        // Lighting view
        ["Lighting_Title"] = "Lighting",
        ["Lighting_TurnOff"] = "Turn Off",
        ["Lighting_Effect"] = "Effect",
        ["Lighting_Color"] = "Color",
        ["Lighting_Favorites"] = "Favorites",
        ["Lighting_AddFavorite"] = "Save Color",
        ["Lighting_Brightness"] = "Brightness",
        ["Lighting_Speed"] = "Speed",
        ["Lighting_DoubleColor"] = "Two-color mode",
        ["Lighting_SecondColor"] = "Second Color",
        ["Lighting_Random"] = "Random colors",
        ["Lighting_Direction"] = "Direction",
        ["Lighting_Width"] = "Width",
        ["Lighting_Background"] = "Background Color",
        ["Lighting_Stops"] = "Gradient Stops",
        ["Lighting_AddStop"] = "Add Stop",
        ["Lighting_RemoveStop"] = "Remove",
        ["Lighting_StopsReset"] = "Reset Stops",
        ["Lighting_StopsHint"] = "2–7 stops · position 0–100% · #RRGGBB (Rainbow 14k2/14k3).",
        ["Lighting_DirectTitle"] = "Per-Key RGB (Direct C0 81)",
        ["Lighting_DirectMode"] = "Pattern",
        ["Lighting_DirectPrimary"] = "Base Color",
        ["Lighting_DirectAccent"] = "Accent Color (WASD / Arrows)",
        ["Lighting_DirectApply"] = "Send Frame",
        ["Lighting_DirectExit"] = "Exit Direct Mode",
        ["Lighting_DirectHint"] = "Wired USB (0B05:193C) only · sends 10 × C0 81 packets and checks C0 82 90 ACK. Exiting sends a regular 51 2C command.",
        ["Msg_DirectLedApplied"] = "Direct RGB frame acknowledged ({0} ms).",
        ["Msg_DirectLedFailed"] = "Direct RGB frame failed: {0}",
        ["Msg_DirectLedUnsupported"] = "Direct per-key RGB is only supported on wired USB (0B05:193C).",
        ["Lighting_LivePreview"] = "Live preview (no flash save until Apply)",
        ["Lighting_LivePreviewHint"] = "Sends preview frames without 50 55 commit while connected over USB.",
        ["Lighting_NoFavorites"] = "No saved colors yet.",

        // Power view & Battery Intelligence
        ["Power_Title"] = "Power",
        ["Power_Device"] = "Device",
        ["Power_SleepTimer"] = "Sleep Timer",
        ["Power_BatteryWarning"] = "Battery Warning",
        ["Power_PowerSaveMode"] = "Power Save Mode",
        ["Power_BatHistory"] = "Battery History & Estimate",
        ["Power_BatEstimate_Remaining"] = "Est. remaining: {0}",
        ["Power_BatEstimate_ToFull"] = "Est. to full: {0}",
        ["Power_BatEstimate_Rate"] = "Rate: {0:0.0}%/h",
        ["Power_BatEstimate_NeedData"] = "Collecting data…",
        ["Power_BatCompare_On"] = "LEDs On: {0}",
        ["Power_BatCompare_Off"] = "LEDs Off: {0}",
        ["Power_Profiles"] = "Profiles",
        ["Power_ProfileNameWatermark"] = "Profile name (e.g. Work)",
        ["Power_RenameWatermark"] = "New name…",
        ["Power_SaveProfile"] = "Save Current",
        ["Power_ApplyProfile"] = "Apply Profile",
        ["Power_NoProfiles"] = "No saved profiles yet.",
        ["Power_SystemTray"] = "System Tray",
        ["Power_LowBatteryAlert"] = "Low battery alert",
        ["Power_FullBatteryAlert"] = "Notify when fully charged",
        ["Power_UpdateAlert"] = "Notify when update is available",
        ["Power_PollInterval"] = "Poll interval",
        ["Power_WarningThreshold"] = "Warning threshold",
        ["Power_KeepInTray"] = "Keep running in system tray on close",
        ["Power_StartWithWindows"] = "Start with Windows",
        ["Power_UpdatePath"] = "Update path",

        // Info view
        ["Info_Title"] = "Info",
        ["Info_Model"] = "Model",
        ["Info_Connection"] = "Connection",
        ["Info_Firmware"] = "Firmware",
        ["Info_Battery"] = "Battery",
        ["Info_Version"] = "Version",
        ["Info_Updates"] = "Updates",
        ["Info_CheckUpdates"] = "Check for Updates",
        ["Info_InstallUpdate"] = "Install Update",
        ["Info_OpenRelease"] = "Open Release",
        ["Info_SkipVersion"] = "Skip Version",
        ["Info_AutoCheckUpdates"] = "Automatically check for updates on startup",
        ["Info_LastUpdateCheck"] = "Last Update Check",
        ["Info_ReleaseNotes"] = "Release Notes",
        ["Info_Preferences"] = "Preferences",
        ["Info_Appearance"] = "Appearance",
        ["Theme_Light"] = "Light",
        ["Theme_Dark"] = "Dark",
        ["Theme_System"] = "System",
        ["Theme_SwitchToLight"] = "Switch to Light Mode",
        ["Theme_SwitchToDark"] = "Switch to Dark Mode",
        ["Info_Language"] = "Language",
        ["Info_RememberWindow"] = "Remember active tab and window position",
        ["Info_CrashLog"] = "Write local crash log on unexpected errors",
        ["Info_OpenDataFolder"] = "Open Data Folder",
        ["Info_BackupExport"] = "Export Backup",
        ["Info_BackupImport"] = "Import Backup",
        ["Info_Diagnostics"] = "Protocol & Diagnostics",
        ["Info_StatusError"] = "Status Error",
        ["Info_BatteryGaugeRaw"] = "Battery Gauge Raw",
        ["Info_ChargeFlagRaw"] = "Charge Flag Raw",
        ["Info_SleepRaw"] = "Sleep Raw Value",
        ["Info_LastUpdated"] = "Last Updated",
        ["Info_AutostartRegistry"] = "Autostart Entry",
        ["Info_Conflicts"] = "Potential Conflicts",
        ["Info_ConflictsNone"] = "None detected",
        ["Info_CrashLogStatus"] = "Crash Log",
        ["Info_CrashLogOpen"] = "Open Log",
        ["Info_CrashLogClear"] = "Clear Log",
        ["Info_DetectedDevices"] = "Detected 0B05 Interfaces",
        ["Info_CopyDiagnostics"] = "Copy Diagnostics",
        ["Info_ExportReport"] = "Export Report",
        ["Diag_SelfTestTitle"] = "Self-Test",
        ["Diag_SelfTestStageA"] = "Self-Test (Read-only)",
        ["Diag_SelfTestStageB"] = "Commit Echo (50 55)",
        ["Diag_SelfTestStageBConfirm"] = "Send a single 50 55 commit frame (no configuration change) over wired USB (0B05:193C) to verify echo integrity & timing? Reference: ~70–75 ms for 50 55, ~2–6 ms for config commands.",
        ["Diag_SelfTestNotRun"] = "Not run yet",
        ["Diag_SelfTestPass"] = "PASS",
        ["Diag_SelfTestPassWireless"] = "PASS (2.4 GHz caveats)",
        ["Diag_SelfTestFail"] = "FAIL",
        ["Diag_SelfTestRefHint"] = "Reference from USB captures: 50 55 echo ~70–75 ms · config commands ~2–6 ms.",
        ["Diag_SelfTestLogPrefix"] = "Self-Test",
        ["Info_CommandLog"] = "Command Log",
        ["Info_ErrorsOnly"] = "Errors only",
        ["Info_NoEntries"] = "No entries",
        ["Info_ClickToCopyHex"] = "Click to copy hex frame",
        ["Info_Sent"] = "TX",
        ["Info_Echo"] = "RX",
        ["Info_CommitEcho"] = "Commit RX",
        ["Info_Blocked"] = "Blocked",

        // Banners / Dynamic messages
        ["Msg_DiagnosticsCopied"] = "Diagnostics copied to clipboard.",
        ["Msg_HexCopied"] = "Hex frame copied to clipboard.",
        ["Msg_ReportExported"] = "Diagnostics report exported.",
        ["Msg_ConnectionChanged_Wired"] = "Connected via USB (write enabled · session reset).",
        ["Msg_ConnectionChanged_Wireless"] = "Switched to 2.4 GHz (read-only · session reset).",
        ["Msg_ConnectionChanged_Disconnected"] = "Keyboard disconnected (session reset).",
        ["Msg_ProfileSaved"] = "Profile saved: {0}",
        ["Msg_ProfileUpdated"] = "Profile updated: {0}",
        ["Msg_ProfileRenamed"] = "Profile renamed to: {0}",
        ["Msg_ProfileDeleted"] = "Profile deleted: {0}",
        ["Msg_ProfileApplied"] = "Profile applied: {0}",
        ["Msg_ProfilesExported"] = "Profiles exported ({0}).",
        ["Msg_ProfilesImported"] = "Imported {0} profile(s).",
        ["Msg_ProfileNameExists"] = "A profile with that name already exists.",
        ["Msg_BackupExported"] = "App backup exported.",
        ["Msg_BackupImported"] = "App backup imported (nothing written to keyboard).",
        ["Msg_BatteryHistoryCleared"] = "Battery history cleared.",
        ["Msg_ResetAllDone"] = "Reset {0} key(s) to default.",
        ["Msg_VersionSkipped"] = "Skipped v{0} for background checks.",
        ["Msg_CrashLogCleared"] = "Crash log cleared.",
        ["Msg_FavoriteAdded"] = "Color saved to favorites.",
        ["Msg_FavoriteLimit"] = "Maximum of 12 favorite colors reached.",
        ["Msg_OpenFolderFailed"] = "Could not open folder.",
        ["Msg_SelfTestPass"] = "Self-test {0} passed.",
        ["Msg_SelfTestPassWireless"] = "Read-only self-test passed (2.4 GHz fields remain partially unverified).",
        ["Msg_SelfTestFail"] = "Self-test {0} failed. See Diagnostics for details."
    };

    private static readonly Dictionary<string, string> DeStrings = new(StringComparer.Ordinal)
    {
        // Navigation
        ["Nav_Keys"] = "Tasten",
        ["Nav_Touch"] = "Touchbar",
        ["Nav_Lighting"] = "Beleuchtung",
        ["Nav_Power"] = "Energie",
        ["Nav_Info"] = "Info",

        // Common
        ["Common_Apply"] = "Übernehmen",
        ["Common_Reset"] = "Zurücksetzen",
        ["Common_Disable"] = "Deaktivieren",
        ["Common_Cancel"] = "Abbrechen",
        ["Common_Save"] = "Speichern",
        ["Common_Delete"] = "Löschen",
        ["Common_Copy"] = "Kopieren",
        ["Common_Clear"] = "Leeren",
        ["Common_Refresh"] = "Aktualisieren",
        ["Common_On"] = "Ein",
        ["Common_Off"] = "Aus",
        ["Common_Never"] = "Nie",
        ["Common_Confirm"] = "Bestätigen",
        ["Common_Modified"] = "{0} geändert",
        ["Common_View"] = "Anzeigen",
        ["Common_Close"] = "Schließen",
        ["Common_Scan"] = "Geräte prüfen",
        ["Common_Open"] = "Öffnen",
        ["Common_Export"] = "Exportieren",
        ["Common_Import"] = "Importieren",
        ["Common_Rename"] = "Umbenennen",
        ["Common_Update"] = "Aktualisieren",
        ["Common_Remove"] = "Entfernen",
        ["Common_Details"] = "Details",
        ["Common_Unknown"] = "Unbekannt",

        // Dynamic connection / status strings
        ["Conn_NotConnected"] = "Nicht verbunden",
        ["Conn_Connected"] = "Verbunden",
        ["Conn_WirelessReadOnly"] = "2,4 GHz · Nur Lesen",
        ["Conn_Detail_Wired"] = "Kabel (USB)",
        ["Conn_Detail_Wireless"] = "Funk (nur Lesen)",
        ["Write_WiredOnly"] = "Nur über USB-Kabel",
        ["Write_ReadOnly"] = "Nur Lesen",
        ["Charge_Charging"] = "Lädt",
        ["Charge_OnBattery"] = "Akkubetrieb",
        ["Sleep_Label"] = "Standby",
        ["Bat_Low"] = "Akku niedrig ({0}%)",
        ["Bat_Full"] = "Akku vollständig geladen (100 %).",
        ["Tray_Battery"] = "Akku: {0}",
        ["Tray_UpdateAvailable"] = "Update verfügbar",

        // Targets / Zones / Effects / Power options
        ["Target_Default"] = "Standard",
        ["Target_Disable"] = "Deaktivieren",
        ["Target_Disabled"] = "Deaktiviert",
        ["Target_Unknown"] = "Unbekannt",
        ["Target_PlayPause"] = "Wiedergabe / Pause",
        ["Target_NextTrack"] = "Nächster Titel",
        ["Target_PrevTrack"] = "Vorheriger Titel",
        ["Target_Stop"] = "Stopp",
        ["Target_VolUp"] = "Lauter",
        ["Target_VolDown"] = "Leiser",
        ["Key_Backspace"] = "Rücktaste",
        ["Key_CapsLock"] = "Feststelltaste",
        ["Key_ShiftL"] = "Umschalt L",
        ["Key_ShiftR"] = "Umschalt R",
        ["Key_CtrlL"] = "Strg L",
        ["Key_CtrlR"] = "Strg R",
        ["Key_Space"] = "Leertaste",
        ["Key_Menu"] = "Menü",
        ["Key_Ins"] = "Einfg",
        ["Key_Del"] = "Entf",
        ["Key_Home"] = "Pos1",
        ["Key_End"] = "Ende",
        ["Key_PgUp"] = "Bild ↑",
        ["Key_PgDn"] = "Bild ↓",
        ["Key_ScrollLock"] = "Rollen",
        ["Zone_SwipeUp"] = "Nach oben wischen",
        ["Zone_TapTop"] = "Oben tippen",
        ["Zone_TapMiddle"] = "Mitte tippen",
        ["Zone_TapBottom"] = "Unten tippen",
        ["Zone_SwipeDown"] = "Nach unten wischen",
        ["Sleep_1m"] = "1 Minute",
        ["Sleep_2m"] = "2 Minuten",
        ["Sleep_3m"] = "3 Minuten",
        ["Sleep_5m"] = "5 Minuten",
        ["Sleep_10m"] = "10 Minuten",
        ["Sleep_Short_1m"] = "1 Min.",
        ["Sleep_Short_2m"] = "2 Min.",
        ["Sleep_Short_3m"] = "3 Min.",
        ["Sleep_Short_5m"] = "5 Min.",
        ["Sleep_Short_10m"] = "10 Min.",
        ["PowerSave_LedsOff"] = "LEDs aus",
        ["PowerSave_Dim"] = "Dimmen",
        ["Speed_Slow"] = "Langsam",
        ["Speed_Normal"] = "Normal",
        ["Speed_Fast"] = "Schnell",
        ["Dir_Right"] = "→ Rechts",
        ["Dir_UpRight"] = "↗ Oben rechts",
        ["Dir_Up"] = "↑ Oben",
        ["Dir_UpLeft"] = "↖ Oben links",
        ["Dir_Left"] = "← Links",
        ["Dir_DownLeft"] = "↙ Unten links",
        ["Dir_Down"] = "↓ Unten",
        ["Dir_DownRight"] = "↘ Unten rechts",
        ["Dir_Center"] = "⇔ Mitte / Split",
        ["Width_Low"] = "Schmal",
        ["Width_Normal"] = "Normal",
        ["Width_High"] = "Breit",
        ["Direct_Mode_Solid"] = "Einfarbig",
        ["Direct_Mode_WasdArrows"] = "WASD + Pfeiltasten",
        ["Effect_Static"] = "Statisch",
        ["Effect_Breathing"] = "Atmend",
        ["Effect_ColorCycle"] = "Farbwechsel",
        ["Effect_Reactive"] = "Reaktiv",
        ["Effect_Rainbow"] = "Regenbogen",
        ["Effect_Ripple"] = "Welle",
        ["Effect_StarryNight"] = "Sternennacht",
        ["Effect_Quicksand"] = "Treibsand",
        ["Effect_Current"] = "Strömung",
        ["Effect_Raindrop"] = "Regentropfen",

        // Updates dynamic messages
        ["Upd_NotChecked"] = "Noch nicht geprüft",
        ["Upd_Checking"] = "Suche nach Updates…",
        ["Upd_Available"] = "Neue Version v{0} verfügbar.",
        ["Upd_Banner"] = "Update verfügbar: v{0}",
        ["Upd_UpToDate"] = "Du bist auf dem neuesten Stand ({0}).",
        ["Upd_NoAsset"] = "Kein passender Windows-Installer im Release gefunden.",
        ["Upd_Failed"] = "Update-Prüfung fehlgeschlagen.",
        ["Upd_Downloading"] = "Lade v{0} herunter…",
        ["Upd_DownloadingPct"] = "Lade v{0} herunter ({1:0}%)…",
        ["Upd_Starting"] = "Starte Installer…",
        ["Upd_Canceled"] = "Download abgebrochen.",
        ["Upd_Installing"] = "Installiere Update v{0}…",

        // Autostart hints
        ["Auto_DisabledInTm"] = "Im Windows Task-Manager deaktiviert. Aktivieren stellt den Eintrag wieder her.",
        ["Auto_StalePathWith"] = "Veralteter Pfad erkannt: {0}",
        ["Auto_StalePath"] = "Veralteter Autostart-Pfad erkannt.",
        ["Auto_MissingTray"] = "Autostart startet nicht minimiert (--tray fehlt).",
        ["Auto_Unsupported"] = "Autostart ist im Entwicklungs-/Testprozess deaktiviert.",
        ["Auto_Unavailable"] = "Autostart ist derzeit nicht verfügbar.",

        // Status & State badges
        ["State_DeviceRead"] = "Vom Gerät gelesen",
        ["State_LocalOnly"] = "Lokaler Stand (nicht vom Gerät lesbar)",
        ["State_SessionOnly"] = "Sitzungsstand (nicht vom Gerät lesbar)",
        ["State_Busy_Refresh"] = "Aktualisiere…",
        ["State_Busy_Write"] = "Sende Befehl…",
        ["State_Busy_Profile"] = "Wende Profil an…",
        ["State_Busy_ResetAll"] = "Setze Tasten zurück…",
        ["State_Busy_SelfTest"] = "Führe Selbsttest aus…",

        // Keys view
        ["Keys_Title"] = "Tasten",
        ["Keys_Legend_Default"] = "Standard",
        ["Keys_Legend_Remapped"] = "Belegt",
        ["Keys_Legend_Disabled"] = "Deaktiviert",
        ["Keys_Legend_Protected"] = "Geschützt",
        ["Keys_TargetAction"] = "Zielaktion",
        ["Keys_SearchTarget"] = "Aktionen filtern…",
        ["Keys_PickKey"] = "Per Tastendruck wählen",
        ["Keys_PickingKey"] = "Taste drücken… (Esc bricht ab)",
        ["Keys_PickNotMapped"] = "Taste ist im DE-ISO-Layout nicht zugeordnet.",
        ["Keys_ResetAll"] = "Alle geänderten zurücksetzen",
        ["Keys_ResetAllConfirm"] = "{0} geänderte Taste(n) auf Standard zurücksetzen?",
        ["Keys_FirmwareCode"] = "Firmware-Code",
        ["Keys_HidUsage"] = "HID-Usage",
        ["Keys_AuraAddress"] = "Aura-Adresse",
        ["Keys_FnFunction"] = "Fn-Funktion",
        ["Keys_Protected"] = "Geschützt",

        // Gaming Mode (host-side)
        ["Gaming_Title"] = "Gaming-Modus (Host)",
        ["Gaming_Status_Off"] = "Aus",
        ["Gaming_Status_Active"] = "Aktiv (Hook installiert)",
        ["Gaming_Status_ActiveFullscreen"] = "Aktiv (nur Vollbild-Apps)",
        ["Gaming_Status_Inactive"] = "Hook nicht aktiv",
        ["Gaming_Status_NoLockSelected"] = "Keine Sperre gewählt",
        ["Gaming_Options"] = "Tastensperren",
        ["Gaming_BlockWin"] = "Win-Tasten sperren (L/R)",
        ["Gaming_BlockAltTab"] = "Alt+Tab sperren",
        ["Gaming_BlockAltF4"] = "Alt+F4 sperren",
        ["Gaming_FullscreenOnly"] = "Nur bei Vollbild-Apps",
        ["Gaming_Note"] = "Nur hostseitig (kein USB-Befehl, keine Admin-Rechte). Startet immer aus; eingeschränkt bei Elevated-Fenstern (UIPI).",
        ["Gaming_HookErrorPrefix"] = "Tastensperre nicht verfügbar:",

        // Touch view
        ["Touch_Title"] = "Touchbar",
        ["Touch_Action"] = "Aktion",
        ["Touch_BarLighting"] = "Leisten-LED",
        ["Touch_BatteryLevel"] = "Akkustand",
        ["Touch_Synced"] = "Synchron",
        ["Touch_Note"] = "Zuletzt in dieser App bestätigte Belegung (nicht vom Gerät auslesbar).",

        // Lighting view
        ["Lighting_Title"] = "Beleuchtung",
        ["Lighting_TurnOff"] = "Ausschalten",
        ["Lighting_Effect"] = "Effekt",
        ["Lighting_Color"] = "Farbe",
        ["Lighting_Favorites"] = "Favoriten",
        ["Lighting_AddFavorite"] = "Farbe merken",
        ["Lighting_Brightness"] = "Helligkeit",
        ["Lighting_Speed"] = "Geschwindigkeit",
        ["Lighting_DoubleColor"] = "Zweifarben-Modus",
        ["Lighting_SecondColor"] = "Zweite Farbe",
        ["Lighting_Random"] = "Zufallsfarben",
        ["Lighting_Direction"] = "Richtung",
        ["Lighting_Width"] = "Breite",
        ["Lighting_Background"] = "Hintergrundfarbe",
        ["Lighting_Stops"] = "Farbverlaufs-Stops",
        ["Lighting_AddStop"] = "Stop hinzufügen",
        ["Lighting_RemoveStop"] = "Entfernen",
        ["Lighting_StopsReset"] = "Standard-Stops",
        ["Lighting_StopsHint"] = "2–7 Stops · Position 0–100 % · #RRGGBB (Regenbogen 14k2/14k3).",
        ["Lighting_DirectTitle"] = "Per-Key RGB (Direkt C0 81)",
        ["Lighting_DirectMode"] = "Muster",
        ["Lighting_DirectPrimary"] = "Grundfarbe",
        ["Lighting_DirectAccent"] = "Akzentfarbe (WASD / Pfeile)",
        ["Lighting_DirectApply"] = "Frame senden",
        ["Lighting_DirectExit"] = "Direktmodus beenden",
        ["Lighting_DirectHint"] = "Nur über USB-Kabel (0B05:193C) · sendet 10 × C0 81-Pakete und prüft C0 82 90-ACK. Beenden sendet einen regulären 51 2C-Befehl.",
        ["Msg_DirectLedApplied"] = "Direkt-RGB-Frame bestätigt ({0} ms).",
        ["Msg_DirectLedFailed"] = "Direkt-RGB-Frame fehlgeschlagen: {0}",
        ["Msg_DirectLedUnsupported"] = "Per-Key-RGB im Direktmodus ist nur über USB-Kabel (0B05:193C) verfügbar.",
        ["Lighting_LivePreview"] = "Live-Vorschau (ohne Flash-Speicherung bis Übernehmen)",
        ["Lighting_LivePreviewHint"] = "Sendet Vorschau-Frames über USB ohne 50 55-Commit.",
        ["Lighting_NoFavorites"] = "Noch keine Favoriten gespeichert.",

        // Power view & Battery Intelligence
        ["Power_Title"] = "Energie",
        ["Power_Device"] = "Gerät",
        ["Power_SleepTimer"] = "Standby-Timer",
        ["Power_BatteryWarning"] = "Akkuwarnung",
        ["Power_PowerSaveMode"] = "Energiesparmodus",
        ["Power_BatHistory"] = "Akkuverlauf & Schätzung",
        ["Power_BatEstimate_Remaining"] = "Gesch. Restlaufzeit: {0}",
        ["Power_BatEstimate_ToFull"] = "Gesch. bis voll: {0}",
        ["Power_BatEstimate_Rate"] = "Rate: {0:0.0} %/Std.",
        ["Power_BatEstimate_NeedData"] = "Sammle Daten…",
        ["Power_BatCompare_On"] = "LEDs an: {0}",
        ["Power_BatCompare_Off"] = "LEDs aus: {0}",
        ["Power_Profiles"] = "Profile",
        ["Power_ProfileNameWatermark"] = "Profilname (z. B. Arbeit)",
        ["Power_RenameWatermark"] = "Neuer Name…",
        ["Power_SaveProfile"] = "Aktuelles speichern",
        ["Power_ApplyProfile"] = "Profil anwenden",
        ["Power_NoProfiles"] = "Noch keine Profile gespeichert.",
        ["Power_SystemTray"] = "System-Tray",
        ["Power_LowBatteryAlert"] = "Warnung bei niedrigem Akku",
        ["Power_FullBatteryAlert"] = "Hinweis wenn vollständig geladen",
        ["Power_UpdateAlert"] = "Hinweis bei neuem Update",
        ["Power_PollInterval"] = "Abfrage-Intervall",
        ["Power_WarningThreshold"] = "Warnschwelle",
        ["Power_KeepInTray"] = "Beim Schließen im Tray weiterlaufen",
        ["Power_StartWithWindows"] = "Mit Windows starten",
        ["Power_UpdatePath"] = "Pfad aktualisieren",

        // Info view
        ["Info_Title"] = "Info",
        ["Info_Model"] = "Modell",
        ["Info_Connection"] = "Verbindung",
        ["Info_Firmware"] = "Firmware",
        ["Info_Battery"] = "Akku",
        ["Info_Version"] = "Version",
        ["Info_Updates"] = "Updates",
        ["Info_CheckUpdates"] = "Nach Updates suchen",
        ["Info_InstallUpdate"] = "Update installieren",
        ["Info_OpenRelease"] = "Release öffnen",
        ["Info_SkipVersion"] = "Version überspringen",
        ["Info_AutoCheckUpdates"] = "Beim Start automatisch nach Updates suchen",
        ["Info_LastUpdateCheck"] = "Letzte Update-Prüfung",
        ["Info_ReleaseNotes"] = "Release Notes",
        ["Info_Preferences"] = "Einstellungen",
        ["Info_Appearance"] = "Erscheinungsbild",
        ["Theme_Light"] = "Hell",
        ["Theme_Dark"] = "Dunkel",
        ["Theme_System"] = "System",
        ["Theme_SwitchToLight"] = "Zu hellem Modus wechseln",
        ["Theme_SwitchToDark"] = "Zu dunklem Modus wechseln",
        ["Info_Language"] = "Sprache",
        ["Info_RememberWindow"] = "Letzten Tab und Fensterposition merken",
        ["Info_CrashLog"] = "Kompaktes Crash-Log bei unerwarteten Fehlern",
        ["Info_OpenDataFolder"] = "Datenordner öffnen",
        ["Info_BackupExport"] = "Backup exportieren",
        ["Info_BackupImport"] = "Backup importieren",
        ["Info_Diagnostics"] = "Protokoll & Diagnose",
        ["Info_StatusError"] = "Status-Fehler",
        ["Info_BatteryGaugeRaw"] = "Akku-Stufe (Rohwert)",
        ["Info_ChargeFlagRaw"] = "Lade-Flag (Rohwert)",
        ["Info_SleepRaw"] = "Standby-Rohwert",
        ["Info_LastUpdated"] = "Zuletzt aktualisiert",
        ["Info_AutostartRegistry"] = "Autostart-Eintrag",
        ["Info_Conflicts"] = "Mögliche Konflikte",
        ["Info_ConflictsNone"] = "Keine erkannt",
        ["Info_CrashLogStatus"] = "Crash-Log",
        ["Info_CrashLogOpen"] = "Log öffnen",
        ["Info_CrashLogClear"] = "Log leeren",
        ["Info_DetectedDevices"] = "Erkannte 0B05-Interfaces",
        ["Info_CopyDiagnostics"] = "Diagnose kopieren",
        ["Info_ExportReport"] = "Bericht exportieren",
        ["Diag_SelfTestTitle"] = "Selbsttest",
        ["Diag_SelfTestStageA"] = "Selbsttest (nur Lesen)",
        ["Diag_SelfTestStageB"] = "Commit-Echo (50 55)",
        ["Diag_SelfTestStageBConfirm"] = "Einzelnes 50 55-Commit-Frame (ohne Konfigurationsänderung) über USB-Kabel (0B05:193C) senden, um Echo-Integrität und Laufzeit zu prüfen? Referenzwert: ~70–75 ms bei 50 55, ~2–6 ms bei Konfig-Befehlen.",
        ["Diag_SelfTestNotRun"] = "Noch nicht ausgeführt",
        ["Diag_SelfTestPass"] = "OK",
        ["Diag_SelfTestPassWireless"] = "OK (2,4-GHz-Hinweise)",
        ["Diag_SelfTestFail"] = "FEHLER",
        ["Diag_SelfTestRefHint"] = "Referenzwert aus USB-Captures: 50 55-Echo ~70–75 ms · Konfig-Befehle ~2–6 ms.",
        ["Diag_SelfTestLogPrefix"] = "Selbsttest",
        ["Info_CommandLog"] = "Befehlsprotokoll",
        ["Info_ErrorsOnly"] = "Nur Fehler",
        ["Info_NoEntries"] = "Keine Einträge",
        ["Info_ClickToCopyHex"] = "Klicken zum Kopieren des Hex-Frames",
        ["Info_Sent"] = "TX",
        ["Info_Echo"] = "RX",
        ["Info_CommitEcho"] = "Commit RX",
        ["Info_Blocked"] = "Blockiert",

        // Banners / Dynamic messages
        ["Msg_DiagnosticsCopied"] = "Diagnose in die Zwischenablage kopiert.",
        ["Msg_HexCopied"] = "Hex-Frame in die Zwischenablage kopiert.",
        ["Msg_ReportExported"] = "Diagnosebericht exportiert.",
        ["Msg_ConnectionChanged_Wired"] = "Per USB verbunden (Schreiben aktiv · Sitzung zurückgesetzt).",
        ["Msg_ConnectionChanged_Wireless"] = "Auf 2,4 GHz gewechselt (nur Lesen · Sitzung zurückgesetzt).",
        ["Msg_ConnectionChanged_Disconnected"] = "Tastatur getrennt (Sitzung zurückgesetzt).",
        ["Msg_ProfileSaved"] = "Profil gespeichert: {0}",
        ["Msg_ProfileUpdated"] = "Profil aktualisiert: {0}",
        ["Msg_ProfileRenamed"] = "Profil umbenannt in: {0}",
        ["Msg_ProfileDeleted"] = "Profil gelöscht: {0}",
        ["Msg_ProfileApplied"] = "Profil angewendet: {0}",
        ["Msg_ProfilesExported"] = "Profile exportiert ({0}).",
        ["Msg_ProfilesImported"] = "{0} Profil(e) importiert.",
        ["Msg_ProfileNameExists"] = "Ein Profil mit diesem Namen existiert bereits.",
        ["Msg_BackupExported"] = "App-Backup exportiert.",
        ["Msg_BackupImported"] = "App-Backup importiert (nichts an die Tastatur gesendet).",
        ["Msg_BatteryHistoryCleared"] = "Akkuverlauf geleert.",
        ["Msg_ResetAllDone"] = "{0} Taste(n) auf Standard zurückgesetzt.",
        ["Msg_VersionSkipped"] = "v{0} wird bei Hintergrundprüfungen übersprungen.",
        ["Msg_CrashLogCleared"] = "Crash-Log geleert.",
        ["Msg_FavoriteAdded"] = "Farbe zu den Favoriten hinzugefügt.",
        ["Msg_FavoriteLimit"] = "Maximal 12 Favoritenfarben möglich.",
        ["Msg_OpenFolderFailed"] = "Ordner konnte nicht geöffnet werden.",
        ["Msg_SelfTestPass"] = "Selbsttest {0} bestanden.",
        ["Msg_SelfTestPassWireless"] = "Read-only-Selbsttest bestanden (2,4-GHz-Felder teilweise unbestätigt).",
        ["Msg_SelfTestFail"] = "Selbsttest {0} fehlgeschlagen. Details in der Diagnose."
    };
}
