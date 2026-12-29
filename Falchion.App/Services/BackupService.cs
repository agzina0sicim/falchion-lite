using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Falchion.App.Models;
using Falchion.Protocol;

namespace Falchion.App.Services;

internal sealed record AppBackupBundle
{
    public int FormatVersion { get; init; } = 1;
    public string ExportedUtc { get; init; } = DateTimeOffset.UtcNow.ToString("O");
    public string AppVersion { get; init; } = AppIdentity.GetCurrentVersionDisplay();
    public AppSettings? Settings { get; init; }
    public Dictionary<string, byte>? TouchBindings { get; init; }
    public List<DeviceProfile>? Profiles { get; init; }
}

internal static class BackupService
{
    private const int CurrentFormatVersion = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true
    };

    private static readonly HashSet<byte> ValidTouchSources =
        AppCatalogs.TouchZones.Select(z => z.SourceCode).ToHashSet();

    public static string SerializeBackup(
        AppSettings settings,
        IReadOnlyDictionary<byte, byte> touchBindings,
        IReadOnlyList<DeviceProfile> profiles)
    {
        var bundle = new AppBackupBundle
        {
            FormatVersion = CurrentFormatVersion,
            ExportedUtc = DateTimeOffset.UtcNow.ToString("O"),
            AppVersion = AppIdentity.GetCurrentVersionDisplay(),
            Settings = settings,
            TouchBindings = touchBindings
                .OrderBy(p => p.Key)
                .ToDictionary(p => p.Key.ToString("X2"), p => p.Value),
            Profiles = profiles.ToList()
        };
        return JsonSerializer.Serialize(bundle, Options);
    }

    public static (AppSettings? Settings, Dictionary<byte, byte>? TouchBindings, List<DeviceProfile>? Profiles) ParseAndValidateBackup(string json)
    {
        var bundle = JsonSerializer.Deserialize<AppBackupBundle>(json, Options)
            ?? throw new JsonException("Empty backup file.");

        if (bundle.FormatVersion != CurrentFormatVersion)
            throw new JsonException($"Unsupported backup format version: {bundle.FormatVersion}.");

        Dictionary<byte, byte>? validatedTouch = null;
        if (bundle.TouchBindings is not null)
        {
            validatedTouch = new Dictionary<byte, byte>(bundle.TouchBindings.Count);
            foreach (var (key, target) in bundle.TouchBindings)
            {
                if (key.Length != 2 ||
                    !byte.TryParse(key, System.Globalization.NumberStyles.AllowHexSpecifier, null, out var source) ||
                    !string.Equals(key, source.ToString("X2"), StringComparison.Ordinal) ||
                    !ValidTouchSources.Contains(source))
                {
                    throw new JsonException($"Invalid touch zone '{key}' in backup.");
                }

                if (!VerifiedCommands.KnownTargetCodes.Contains(target))
                    throw new JsonException($"Invalid touch target 0x{target:X2} in backup.");

                validatedTouch[source] = target;
            }
        }

        List<DeviceProfile>? validatedProfiles = null;
        if (bundle.Profiles is not null)
        {
            validatedProfiles = ProfileStore.ValidateProfiles(bundle.Profiles);
        }

        return (bundle.Settings, validatedTouch, validatedProfiles);
    }

    public static string ExportProfilesJson(IReadOnlyList<DeviceProfile> profiles)
    {
        var wrapper = new { profiles };
        return JsonSerializer.Serialize(wrapper, Options);
    }

    public static List<DeviceProfile> ImportProfilesJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object ||
            !doc.RootElement.TryGetProperty("profiles", out var profilesEl) ||
            profilesEl.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("Expected a JSON object with a 'profiles' array.");
        }

        var rawList = JsonSerializer.Deserialize<List<DeviceProfile>>(profilesEl.GetRawText(), Options)
            ?? throw new JsonException("Invalid profiles list.");

        return ProfileStore.ValidateProfiles(rawList);
    }

    public static async Task WriteTextFileAsync(string path, string content)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        await File.WriteAllTextAsync(path, content, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }
}
