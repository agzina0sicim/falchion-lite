using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Falchion.App.Services;

internal sealed record AppSettings
{
    public bool TrayWarningEnabled { get; init; } = true;
    public int PollIntervalSeconds { get; init; } = 45;
    public int LowBatteryThresholdPercent { get; init; } = 15;
    public bool MinimizeToTrayOnClose { get; init; } = true;
    public bool AutoCheckUpdates { get; init; } = true;
}

internal sealed class AppSettingsStore(string directory)
{
    private const string FileName = "settings.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true
    };

    private readonly string _path = Path.Combine(directory, FileName);

    public static AppSettingsStore ForCurrentUser()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrEmpty(root))
            throw new IOException("AppData folder is not available.");
        return new AppSettingsStore(Path.Combine(root, AppIdentity.AppDataFolderName));
    }

    public AppSettings Load()
    {
        try
        {
            using var input = File.OpenRead(_path);
            return JsonSerializer.Deserialize<AppSettings>(input, Options)
                ?? throw new JsonException("Empty app settings.");
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(directory);
        var tempPath = Path.Combine(directory, Path.GetRandomFileName());
        var output = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (output)
                JsonSerializer.Serialize(output, settings, Options);
            File.Move(tempPath, _path, overwrite: true);
        }
        catch
        {
            File.Delete(tempPath);
            throw;
        }
    }
}
