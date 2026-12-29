using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Falchion.App.Models;
using Falchion.Protocol;

namespace Falchion.App.Services;

internal sealed record DeviceProfile
{
    public string Name { get; init; } = string.Empty;
    public LightingEffectPreset LightingPreset { get; init; } = LightingEffectPreset.Static;
    public bool LightingIsOff { get; init; }
    public byte LightR { get; init; } = 0x2E;
    public byte LightG { get; init; } = 0xC4;
    public byte LightB { get; init; } = 0xD6;
    public int BrightnessPercent { get; init; } = 50;
    public ReactiveSpeed ReactiveSpeed { get; init; } = ReactiveSpeed.Normal;
    public TouchLedMode TouchLedMode { get; init; } = TouchLedMode.BatteryMode;
    public SleepTimerPreset SleepTimer { get; init; } = SleepTimerPreset.Minutes3;
    public BatteryWarningPreset BatteryWarning { get; init; } = BatteryWarningPreset.Percent20;
    public PowerSaveAction PowerSaveAction { get; init; } = PowerSaveAction.TurnOffKeyboardLeds;
    public Dictionary<string, byte> TouchBindings { get; init; } = [];
    public Dictionary<string, byte> KeyOverrides { get; init; } = [];
}

internal sealed class ProfileStore(string directory)
{
    private const string FileName = "profiles.json";
    private const int MaxProfiles = 24;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true
    };

    private static readonly HashSet<byte> ValidTouchSources =
        AppCatalogs.TouchZones.Select(z => z.SourceCode).ToHashSet();

    private static readonly HashSet<byte> ValidKeySources =
        DeIsoLayout.Keys.Where(k => k.FirmwareKeyCode.HasValue).Select(k => k.FirmwareKeyCode!.Value).ToHashSet();

    private readonly string _path = Path.Combine(directory, FileName);

    public static ProfileStore ForCurrentUser()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrEmpty(root))
            throw new IOException("AppData folder is not available.");
        return new ProfileStore(Path.Combine(root, AppIdentity.AppDataFolderName));
    }

    public List<DeviceProfile> Load()
    {
        ProfileFile data;
        try
        {
            using var input = File.OpenRead(_path);
            data = JsonSerializer.Deserialize<ProfileFile>(input, Options)
                ?? throw new JsonException("Empty profiles file.");
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return [];
        }

        if (data.Profiles is null)
            throw new JsonException("Missing profiles list.");

        return ValidateProfiles(data.Profiles);
    }

    public static List<DeviceProfile> ValidateProfiles(IReadOnlyList<DeviceProfile> rawProfiles)
    {
        if (rawProfiles.Count > MaxProfiles)
            throw new JsonException("Too many profiles.");

        var result = new List<DeviceProfile>(rawProfiles.Count);
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var profile in rawProfiles)
        {
            if (profile is null)
                throw new JsonException("Null profile entry.");

            var name = profile.Name?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(name) || name.Length > 48 || !seenNames.Add(name))
                throw new JsonException($"Invalid or duplicate profile name '{profile.Name}'.");

            if (!Enum.IsDefined(profile.LightingPreset) ||
                !Enum.IsDefined(profile.ReactiveSpeed) ||
                !Enum.IsDefined(profile.TouchLedMode) ||
                !Enum.IsDefined(profile.SleepTimer) ||
                !Enum.IsDefined(profile.BatteryWarning) ||
                !Enum.IsDefined(profile.PowerSaveAction))
            {
                throw new JsonException($"Profile '{name}' contains invalid enum values.");
            }

            var touchBindings = ValidateBindings(profile.TouchBindings, ValidTouchSources, "touch zone");
            var keyOverrides = ValidateBindings(profile.KeyOverrides, ValidKeySources, "key code");

            result.Add(profile with
            {
                Name = name,
                BrightnessPercent = Math.Clamp(profile.BrightnessPercent, 0, 100),
                TouchBindings = touchBindings,
                KeyOverrides = keyOverrides
            });
        }

        return result;
    }

    public void Save(IReadOnlyList<DeviceProfile> profiles)
    {
        Directory.CreateDirectory(directory);
        var payload = new ProfileFile
        {
            Profiles = profiles.Take(MaxProfiles).ToList()
        };

        var tempPath = Path.Combine(directory, Path.GetRandomFileName());
        var output = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (output)
                JsonSerializer.Serialize(output, payload, Options);
            File.Move(tempPath, _path, overwrite: true);
        }
        catch
        {
            File.Delete(tempPath);
            throw;
        }
    }

    private static Dictionary<string, byte> ValidateBindings(
        Dictionary<string, byte>? raw,
        HashSet<byte> allowedSources,
        string kind)
    {
        if (raw is null)
            return [];

        var validated = new Dictionary<string, byte>(raw.Count, StringComparer.Ordinal);
        foreach (var (sourceKey, target) in raw)
        {
            if (sourceKey.Length != 2 ||
                !byte.TryParse(sourceKey, System.Globalization.NumberStyles.AllowHexSpecifier, null, out var source) ||
                !string.Equals(sourceKey, source.ToString("X2"), StringComparison.Ordinal) ||
                !allowedSources.Contains(source))
            {
                throw new JsonException($"Invalid {kind} '{sourceKey}'.");
            }

            if (!VerifiedCommands.KnownTargetCodes.Contains(target))
                throw new JsonException($"Invalid target 0x{target:X2} for {kind} '{sourceKey}'.");

            validated[sourceKey] = target;
        }

        return validated;
    }

    private sealed record ProfileFile
    {
        public List<DeviceProfile>? Profiles { get; init; }
    }
}
