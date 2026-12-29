using System.IO;
using System.Runtime.Versioning;
using System.Security;
using Microsoft.Win32;

namespace Falchion.App.Services;

internal static class AutostartConstants
{
    public const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string StartupApprovedRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    public const string ValueName = AppIdentity.Name;
    public const string TrayArgument = StartupArguments.TrayFlag;
}

internal enum AutostartState
{
    Disabled,
    Enabled,
    DisabledInTaskManager,
    StalePath,
    MissingTrayArgument,
    UnsupportedHost,
    Unavailable
}

internal sealed record AutostartStatus(
    bool IsActive,
    AutostartState State,
    string? RegisteredCommand = null,
    string? RegisteredExecutablePath = null,
    string? CurrentExecutablePath = null,
    string? ErrorMessage = null)
{
    public bool NeedsPathRepair => State is AutostartState.StalePath or AutostartState.MissingTrayArgument;
}

internal sealed record AutostartChangeResult(
    bool Succeeded,
    AutostartStatus Status,
    string? ErrorMessage = null);

internal interface IAutostartService
{
    AutostartStatus GetStatus();
    AutostartChangeResult SetEnabled(bool enabled);
}

internal interface IAutostartRegistry
{
    string? ReadRunValue(string valueName);
    byte[]? ReadStartupApprovedValue(string valueName);
    void WriteRunValue(string valueName, string commandLine);
    void DeleteRunValue(string valueName);
    void DeleteStartupApprovedValue(string valueName);
}

internal sealed class NullAutostartService : IAutostartService
{
    public static readonly NullAutostartService Instance = new();

    public AutostartStatus GetStatus() => new(false, AutostartState.Disabled);

    public AutostartChangeResult SetEnabled(bool enabled) => new(true, GetStatus());
}

internal sealed class WindowsAutostartService : IAutostartService
{
    private static readonly string[] BlockedHostNames =
    [
        "dotnet",
        "dotnet.exe",
        "testhost",
        "testhost.exe",
        "testhost.x86.exe",
        "vstest.console.exe",
        "devenv.exe",
        "rider64.exe"
    ];

    private static readonly string[] BlockedHostPrefixes =
    [
        "dotnet.",
        "testhost",
        "vstest.console",
        "resharpertestrunner"
    ];

    private readonly IAutostartRegistry? _registry;
    private readonly Func<string?> _processPathProvider;
    private readonly Func<string, bool> _fileExists;
    private readonly Func<bool> _isWindows;

    public WindowsAutostartService()
        : this(
            OperatingSystem.IsWindows() ? new CurrentUserAutostartRegistry() : null,
            () => Environment.ProcessPath,
            File.Exists,
            OperatingSystem.IsWindows)
    {
    }

    internal WindowsAutostartService(
        IAutostartRegistry? registry,
        Func<string?> processPathProvider,
        Func<string, bool> fileExists,
        Func<bool> isWindows)
    {
        _registry = registry;
        _processPathProvider = processPathProvider;
        _fileExists = fileExists;
        _isWindows = isWindows;
    }

    public AutostartStatus GetStatus()
    {
        var currentExe = NormalizePathOrNull(_processPathProvider());
        if (!_isWindows() || _registry is null)
            return new AutostartStatus(false, AutostartState.Unavailable, CurrentExecutablePath: currentExe,
                ErrorMessage: "Autostart is only supported on Windows.");

        string? registeredCommand;
        byte[]? approvedData;
        try
        {
            registeredCommand = _registry.ReadRunValue(AutostartConstants.ValueName);
            approvedData = _registry.ReadStartupApprovedValue(AutostartConstants.ValueName);
        }
        catch (Exception ex) when (IsRegistryError(ex))
        {
            return new AutostartStatus(false, AutostartState.Unavailable, CurrentExecutablePath: currentExe,
                ErrorMessage: "Could not read autostart status from registry.");
        }

        if (string.IsNullOrWhiteSpace(registeredCommand))
        {
            return IsValidExecutablePath(currentExe)
                ? new AutostartStatus(false, AutostartState.Disabled, CurrentExecutablePath: currentExe)
                : new AutostartStatus(false, AutostartState.UnsupportedHost, CurrentExecutablePath: currentExe,
                    ErrorMessage: "Autostart can only be registered from the compiled app executable.");
        }

        var (parsedExe, hasTrayArg) = ParseCommandLine(registeredCommand);
        var normalizedRegisteredExe = NormalizePathOrNull(parsedExe);

        if (!IsApprovedEnabled(approvedData))
        {
            return new AutostartStatus(
                IsActive: false,
                State: AutostartState.DisabledInTaskManager,
                RegisteredCommand: registeredCommand,
                RegisteredExecutablePath: normalizedRegisteredExe,
                CurrentExecutablePath: currentExe,
                ErrorMessage: "Disabled in Windows Task Manager.");
        }

        if (normalizedRegisteredExe is null || !_fileExists(normalizedRegisteredExe))
        {
            return new AutostartStatus(
                IsActive: true,
                State: AutostartState.StalePath,
                RegisteredCommand: registeredCommand,
                RegisteredExecutablePath: normalizedRegisteredExe ?? parsedExe,
                CurrentExecutablePath: currentExe,
                ErrorMessage: "Registered app path no longer exists.");
        }

        if (IsValidExecutablePath(currentExe) &&
            !string.Equals(normalizedRegisteredExe, currentExe, StringComparison.OrdinalIgnoreCase))
        {
            return new AutostartStatus(
                IsActive: true,
                State: AutostartState.StalePath,
                RegisteredCommand: registeredCommand,
                RegisteredExecutablePath: normalizedRegisteredExe,
                CurrentExecutablePath: currentExe,
                ErrorMessage: "Autostart points to a different app path.");
        }

        if (!hasTrayArg)
        {
            return new AutostartStatus(
                IsActive: true,
                State: AutostartState.MissingTrayArgument,
                RegisteredCommand: registeredCommand,
                RegisteredExecutablePath: normalizedRegisteredExe,
                CurrentExecutablePath: currentExe,
                ErrorMessage: "Autostart entry is missing --tray.");
        }

        return new AutostartStatus(
            IsActive: true,
            State: AutostartState.Enabled,
            RegisteredCommand: registeredCommand,
            RegisteredExecutablePath: normalizedRegisteredExe,
            CurrentExecutablePath: currentExe);
    }

    public AutostartChangeResult SetEnabled(bool enabled)
    {
        if (!_isWindows() || _registry is null)
        {
            const string msg = "Autostart is only supported on Windows.";
            return new AutostartChangeResult(false, GetStatus(), msg);
        }

        if (enabled)
        {
            var currentExe = NormalizePathOrNull(_processPathProvider());
            if (!IsValidExecutablePath(currentExe))
            {
                const string msg = "Autostart cannot be enabled for a development or test host process.";
                return new AutostartChangeResult(false, GetStatus(), msg);
            }

            if (!_fileExists(currentExe!))
            {
                const string msg = "The running executable could not be found.";
                return new AutostartChangeResult(false, GetStatus(), msg);
            }

            var commandLine = BuildCommandLine(currentExe!);
            try
            {
                _registry.WriteRunValue(AutostartConstants.ValueName, commandLine);
                _registry.DeleteStartupApprovedValue(AutostartConstants.ValueName);
            }
            catch (Exception ex) when (IsRegistryError(ex))
            {
                const string msg = "Could not save autostart entry to registry.";
                return new AutostartChangeResult(false, GetStatus(), msg);
            }

            return new AutostartChangeResult(true, GetStatus());
        }

        try
        {
            _registry.DeleteRunValue(AutostartConstants.ValueName);
            _registry.DeleteStartupApprovedValue(AutostartConstants.ValueName);
        }
        catch (Exception ex) when (IsRegistryError(ex))
        {
            const string msg = "Could not remove autostart entry from registry.";
            return new AutostartChangeResult(false, GetStatus(), msg);
        }

        return new AutostartChangeResult(true, GetStatus());
    }

    internal static string BuildCommandLine(string executablePath) =>
        $"\"{executablePath}\" {AutostartConstants.TrayArgument}";

    internal static (string? ExecutablePath, bool HasTrayArgument) ParseCommandLine(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
            return (null, false);

        var span = commandLine.AsSpan().Trim();
        string exe;
        ReadOnlySpan<char> rest;

        if (span[0] == '"')
        {
            var closingQuote = span[1..].IndexOf('"');
            if (closingQuote < 0)
                return (null, false);

            exe = span.Slice(1, closingQuote).ToString().Trim();
            rest = span[(closingQuote + 2)..];
        }
        else
        {
            var firstSpace = span.IndexOfAny(' ', '\t');
            if (firstSpace < 0)
            {
                exe = span.ToString();
                rest = ReadOnlySpan<char>.Empty;
            }
            else
            {
                exe = span[..firstSpace].ToString();
                rest = span[(firstSpace + 1)..];
            }
        }

        if (string.IsNullOrWhiteSpace(exe))
            return (null, false);

        var hasTray = false;
        var args = SplitArguments(rest);
        foreach (var token in args)
        {
            if (string.Equals(token, AutostartConstants.TrayArgument, StringComparison.OrdinalIgnoreCase))
            {
                hasTray = true;
                break;
            }
        }

        return (exe, hasTray);
    }

    internal static bool IsApprovedEnabled(byte[]? startupApprovedData)
    {
        if (startupApprovedData is null || startupApprovedData.Length == 0)
            return true;

        // Windows Task Manager stores 12-byte REG_BINARY: even first byte (0x02/0x06) = enabled, odd (0x03/0x07/0x01) = disabled.
        return (startupApprovedData[0] & 0x01) == 0;
    }

    internal static bool IsValidExecutablePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
            return false;

        var fileName = Path.GetFileName(path);
        if (string.IsNullOrWhiteSpace(fileName))
            return false;

        if (!fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            return false;

        foreach (var blocked in BlockedHostNames)
        {
            if (string.Equals(fileName, blocked, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        foreach (var prefix in BlockedHostPrefixes)
        {
            if (fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }

    private static string? NormalizePathOrNull(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        try
        {
            return Path.GetFullPath(path.Trim());
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    private static List<string> SplitArguments(ReadOnlySpan<char> input)
    {
        var tokens = new List<string>();
        var i = 0;

        while (i < input.Length)
        {
            while (i < input.Length && char.IsWhiteSpace(input[i]))
                i++;

            if (i >= input.Length)
                break;

            if (input[i] == '"')
            {
                i++;
                var start = i;
                while (i < input.Length && input[i] != '"')
                    i++;
                tokens.Add(input[start..i].ToString());
                if (i < input.Length)
                    i++;
            }
            else
            {
                var start = i;
                while (i < input.Length && !char.IsWhiteSpace(input[i]))
                    i++;
                tokens.Add(input[start..i].ToString());
            }
        }

        return tokens;
    }

    private static bool IsRegistryError(Exception ex) =>
        ex is UnauthorizedAccessException or SecurityException or IOException or ObjectDisposedException;

    [SupportedOSPlatform("windows")]
    private sealed class CurrentUserAutostartRegistry : IAutostartRegistry
    {
        public string? ReadRunValue(string valueName)
        {
            using var key = Registry.CurrentUser.OpenSubKey(AutostartConstants.RunKeyPath, writable: false);
            return key?.GetValue(valueName) as string;
        }

        public byte[]? ReadStartupApprovedValue(string valueName)
        {
            using var key = Registry.CurrentUser.OpenSubKey(AutostartConstants.StartupApprovedRunKeyPath, writable: false);
            return key?.GetValue(valueName) as byte[];
        }

        public void WriteRunValue(string valueName, string commandLine)
        {
            using var key = Registry.CurrentUser.CreateSubKey(AutostartConstants.RunKeyPath, writable: true)
                ?? throw new IOException("Could not open the autostart registry key.");
            key.SetValue(valueName, commandLine, RegistryValueKind.String);
        }

        public void DeleteRunValue(string valueName)
        {
            using var key = Registry.CurrentUser.OpenSubKey(AutostartConstants.RunKeyPath, writable: true);
            key?.DeleteValue(valueName, throwOnMissingValue: false);
        }

        public void DeleteStartupApprovedValue(string valueName)
        {
            using var key = Registry.CurrentUser.OpenSubKey(AutostartConstants.StartupApprovedRunKeyPath, writable: true);
            key?.DeleteValue(valueName, throwOnMissingValue: false);
        }
    }
}
