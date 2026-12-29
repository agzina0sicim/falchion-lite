using System.IO;
using System.Text;

namespace Falchion.App.Services;

internal sealed class CrashLogService(string directory)
{
    private const string FileName = "crash.log";
    private const int MaxBytes = 64 * 1024;

    private readonly object _gate = new();
    private readonly string _path = Path.Combine(directory, FileName);

    public string FilePath => _path;
    public bool IsEnabled { get; set; } = true;

    public static CrashLogService ForCurrentUser()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrEmpty(root))
            throw new IOException("AppData folder is not available.");
        return new CrashLogService(Path.Combine(root, AppIdentity.AppDataFolderName));
    }

    public void Record(string source, Exception? exception)
    {
        if (!IsEnabled || exception is null)
            return;

        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(directory);
                var entry = BuildEntry(source, exception);
                var existing = File.Exists(_path) ? File.ReadAllText(_path, Encoding.UTF8) : string.Empty;
                var combined = existing + entry;

                if (Encoding.UTF8.GetByteCount(combined) > MaxBytes)
                {
                    var bytes = Encoding.UTF8.GetBytes(combined);
                    var start = bytes.Length - MaxBytes;
                    while (start < bytes.Length && (bytes[start] & 0xC0) == 0x80)
                        start++;
                    combined = "[truncated]\n" + Encoding.UTF8.GetString(bytes, start, bytes.Length - start);
                }

                var tempPath = Path.Combine(directory, Path.GetRandomFileName());
                File.WriteAllText(tempPath, combined, Encoding.UTF8);
                File.Move(tempPath, _path, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Never crash while trying to record a crash.
            }
        }
    }

    public string GetSummary()
    {
        lock (_gate)
        {
            try
            {
                if (!File.Exists(_path))
                    return "None";

                var info = new FileInfo(_path);
                var entries = File.ReadLines(_path).Count(l => l.StartsWith("=== ", StringComparison.Ordinal));
                return $"{entries} entry(s), {info.Length} bytes";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return "Unavailable";
            }
        }
    }

    public bool HasEntries()
    {
        lock (_gate)
        {
            try
            {
                return File.Exists(_path) && new FileInfo(_path).Length > 0;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }

    public bool Clear()
    {
        lock (_gate)
        {
            try
            {
                if (File.Exists(_path))
                    File.Delete(_path);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }

    private static string BuildEntry(string source, Exception ex)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"=== {DateTimeOffset.UtcNow:O} [{source}] v{AppIdentity.GetCurrentVersionDisplay()} ===");
        sb.AppendLine($"OS: {Environment.OSVersion} | .NET {Environment.Version}");
        sb.AppendLine($"{ex.GetType().FullName}: {DiagnosticsReportBuilder.RedactUserProfile(ex.Message)}");
        if (!string.IsNullOrEmpty(ex.StackTrace))
            sb.AppendLine(DiagnosticsReportBuilder.RedactUserProfile(ex.StackTrace));
        if (ex.InnerException is { } inner)
            sb.AppendLine($"Inner {inner.GetType().FullName}: {DiagnosticsReportBuilder.RedactUserProfile(inner.Message)}");
        sb.AppendLine();
        return sb.ToString();
    }
}
