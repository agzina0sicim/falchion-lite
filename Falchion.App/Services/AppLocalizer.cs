using System.ComponentModel;

namespace Falchion.App.Services;

public sealed class AppLocalizer : INotifyPropertyChanged
{
    private string _language = "en";

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Language
    {
        get => _language;
        set
        {
            var normalized = Normalize(value);
            if (string.Equals(_language, normalized, StringComparison.Ordinal))
                return;

            _language = normalized;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsGerman)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsEnglish)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item"));
        }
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
        ["Common_Confirm"] = "Confirm",
        ["Common_Modified"] = "{0} modified",
        ["Common_View"] = "View",
        ["Common_Close"] = "Close",
        ["Common_Scan"] = "Scan Devices",
        ["Common_Open"] = "Open",
        ["Common_Export"] = "Export",
        ["Common_Details"] = "Details",

        // Status & State badges
        ["State_DeviceRead"] = "Read from device",
        ["State_LocalOnly"] = "Local state (cannot be read from device)",
        ["State_SessionOnly"] = "Session state (cannot be read from device)",
        ["State_Busy_Refresh"] = "Refreshing…",
        ["State_Busy_Write"] = "Sending command…",
        ["State_Busy_Profile"] = "Applying profile…",
        ["State_Busy_ResetAll"] = "Resetting keys…",

        // Keys view
        ["Keys_Title"] = "Keys",
        ["Keys_Legend_Default"] = "Default",
        ["Keys_Legend_Remapped"] = "Remapped",
        ["Keys_Legend_Disabled"] = "Disabled",
        ["Keys_Legend_Protected"] = "Protected",
        ["Keys_TargetAction"] = "Target Action",
        ["Keys_SearchTarget"] = "Filter actions…",
        ["Keys_ResetAll"] = "Reset All Modified",
        ["Keys_ResetAllConfirm"] = "Reset {0} modified key(s) to default?",
        ["Keys_FirmwareCode"] = "Firmware Code",
        ["Keys_HidUsage"] = "HID Usage",
        ["Keys_AuraAddress"] = "Aura Address",
        ["Keys_FnFunction"] = "Fn Function",
        ["Keys_Protected"] = "Protected",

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
        ["Lighting_LivePreview"] = "Live preview (no flash save until Apply)",
        ["Lighting_LivePreviewHint"] = "Sends preview frames without 50 55 commit while connected over USB.",
        ["Lighting_NoFavorites"] = "No saved colors yet.",

        // Power view
        ["Power_Title"] = "Power",
        ["Power_Device"] = "Device",
        ["Power_SleepTimer"] = "Sleep Timer",
        ["Power_BatteryWarning"] = "Battery Warning",
        ["Power_PowerSaveMode"] = "Power Save Mode",
        ["Power_Profiles"] = "Profiles",
        ["Power_ProfileNameWatermark"] = "Profile name (e.g. Work)",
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
        ["Info_Language"] = "Language",
        ["Info_RememberWindow"] = "Remember active tab and window position",
        ["Info_CrashLog"] = "Write local crash log on unexpected errors",
        ["Info_OpenDataFolder"] = "Open Data Folder",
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
        ["Msg_ProfileDeleted"] = "Profile deleted: {0}",
        ["Msg_ProfileApplied"] = "Profile applied: {0}",
        ["Msg_ResetAllDone"] = "Reset {0} key(s) to default.",
        ["Msg_VersionSkipped"] = "Skipped v{0} for background checks.",
        ["Msg_CrashLogCleared"] = "Crash log cleared.",
        ["Msg_FavoriteAdded"] = "Color saved to favorites.",
        ["Msg_FavoriteLimit"] = "Maximum of 12 favorite colors reached.",
        ["Msg_OpenFolderFailed"] = "Could not open folder."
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
        ["Common_Confirm"] = "Bestätigen",
        ["Common_Modified"] = "{0} geändert",
        ["Common_View"] = "Anzeigen",
        ["Common_Close"] = "Schließen",
        ["Common_Scan"] = "Geräte prüfen",
        ["Common_Open"] = "Öffnen",
        ["Common_Export"] = "Exportieren",
        ["Common_Details"] = "Details",

        // Status & State badges
        ["State_DeviceRead"] = "Vom Gerät gelesen",
        ["State_LocalOnly"] = "Lokaler Stand (nicht vom Gerät lesbar)",
        ["State_SessionOnly"] = "Sitzungsstand (nicht vom Gerät lesbar)",
        ["State_Busy_Refresh"] = "Aktualisiere…",
        ["State_Busy_Write"] = "Sende Befehl…",
        ["State_Busy_Profile"] = "Wende Profil an…",
        ["State_Busy_ResetAll"] = "Setze Tasten zurück…",

        // Keys view
        ["Keys_Title"] = "Tasten",
        ["Keys_Legend_Default"] = "Standard",
        ["Keys_Legend_Remapped"] = "Belegt",
        ["Keys_Legend_Disabled"] = "Deaktiviert",
        ["Keys_Legend_Protected"] = "Geschützt",
        ["Keys_TargetAction"] = "Zielaktion",
        ["Keys_SearchTarget"] = "Aktionen filtern…",
        ["Keys_ResetAll"] = "Alle geänderten zurücksetzen",
        ["Keys_ResetAllConfirm"] = "{0} geänderte Taste(n) auf Standard zurücksetzen?",
        ["Keys_FirmwareCode"] = "Firmware-Code",
        ["Keys_HidUsage"] = "HID-Usage",
        ["Keys_AuraAddress"] = "Aura-Adresse",
        ["Keys_FnFunction"] = "Fn-Funktion",
        ["Keys_Protected"] = "Geschützt",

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
        ["Lighting_LivePreview"] = "Live-Vorschau (ohne Flash-Speicherung bis Übernehmen)",
        ["Lighting_LivePreviewHint"] = "Sendet Vorschau-Frames über USB ohne 50 55-Commit.",
        ["Lighting_NoFavorites"] = "Noch keine Favoriten gespeichert.",

        // Power view
        ["Power_Title"] = "Energie",
        ["Power_Device"] = "Gerät",
        ["Power_SleepTimer"] = "Standby-Timer",
        ["Power_BatteryWarning"] = "Akkuwarnung",
        ["Power_PowerSaveMode"] = "Energiesparmodus",
        ["Power_Profiles"] = "Profile",
        ["Power_ProfileNameWatermark"] = "Profilname (z. B. Arbeit)",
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
        ["Info_Language"] = "Sprache",
        ["Info_RememberWindow"] = "Letzten Tab und Fensterposition merken",
        ["Info_CrashLog"] = "Kompaktes Crash-Log bei unerwarteten Fehlern",
        ["Info_OpenDataFolder"] = "Datenordner öffnen",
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
        ["Msg_ProfileDeleted"] = "Profil gelöscht: {0}",
        ["Msg_ProfileApplied"] = "Profil angewendet: {0}",
        ["Msg_ResetAllDone"] = "{0} Taste(n) auf Standard zurückgesetzt.",
        ["Msg_VersionSkipped"] = "v{0} wird bei Hintergrundprüfungen übersprungen.",
        ["Msg_CrashLogCleared"] = "Crash-Log geleert.",
        ["Msg_FavoriteAdded"] = "Farbe zu den Favoriten hinzugefügt.",
        ["Msg_FavoriteLimit"] = "Maximal 12 Favoritenfarben möglich.",
        ["Msg_OpenFolderFailed"] = "Ordner konnte nicht geöffnet werden."
    };
}
