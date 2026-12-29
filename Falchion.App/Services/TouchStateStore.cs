using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Falchion.App.Models;
using Falchion.Protocol;

namespace Falchion.App.Services;

internal sealed class TouchStateStore(string directory)
{
    private const string FileName = "touch-state.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true
    };

    private static readonly HashSet<byte> ValidTouchSources =
        AppCatalogs.TouchZones.Select(z => z.SourceCode).ToHashSet();

    private readonly string _path = Path.Combine(directory, FileName);

    public static TouchStateStore ForCurrentUser()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrEmpty(root))
            throw new IOException("AppData folder is not available.");
        return new TouchStateStore(Path.Combine(root, AppIdentity.AppDataFolderName));
    }

    public Dictionary<byte, byte> Load()
    {
        TouchStateFile data;
        try
        {
            using var input = File.OpenRead(_path);
            data = JsonSerializer.Deserialize<TouchStateFile>(input, Options)
                ?? throw new JsonException("Empty touch state.");
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return [];
        }

        if (data.Bindings is null)
            throw new JsonException("Missing touch bindings.");

        var result = new Dictionary<byte, byte>(data.Bindings.Count);
        foreach (var (sourceKey, target) in data.Bindings)
        {
            if (sourceKey.Length != 2 ||
                !byte.TryParse(sourceKey, System.Globalization.NumberStyles.AllowHexSpecifier, null, out var source) ||
                !string.Equals(sourceKey, source.ToString("X2"), StringComparison.Ordinal) ||
                !ValidTouchSources.Contains(source))
            {
                throw new JsonException($"Invalid touch zone '{sourceKey}'.");
            }

            if (!VerifiedCommands.KnownTargetCodes.Contains(target))
                throw new JsonException($"Invalid touch target 0x{target:X2}.");

            result[source] = target;
        }

        return result;
    }

    public void Save(IReadOnlyDictionary<byte, byte> bindings)
    {
        Directory.CreateDirectory(directory);
        var payload = new TouchStateFile
        {
            Bindings = bindings
                .OrderBy(pair => pair.Key)
                .ToDictionary(pair => pair.Key.ToString("X2"), pair => pair.Value)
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

    private sealed record TouchStateFile
    {
        public Dictionary<string, byte>? Bindings { get; init; }
    }
}
