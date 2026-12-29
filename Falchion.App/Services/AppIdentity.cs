using System.Reflection;

namespace Falchion.App.Services;

internal static class AppIdentity
{
    public const string Name = "Falchion-Lite";
    public const string DisplayName = "Falchion Lite";
    public const string AppDataFolderName = Name;

    public const string GitHubOwner = "agzina0sicim";
    public const string GitHubRepo = "falchion-lite";
    public const string GitHubRepoUrl = $"https://github.com/{GitHubOwner}/{GitHubRepo}";
    public const string GitHubReleasesUrl = $"{GitHubRepoUrl}/releases";
    public const string GitHubLatestReleaseApiUrl = $"https://api.github.com/repos/{GitHubOwner}/{GitHubRepo}/releases/latest";

    public static Version GetCurrentVersion()
    {
        var assembly = typeof(AppIdentity).Assembly;
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (TryParseNormalizedVersion(informational, out var parsed))
            return parsed;

        var assemblyVersion = assembly.GetName().Version;
        return assemblyVersion is null
            ? new Version(0, 0, 0, 0)
            : NormalizeVersion(assemblyVersion);
    }

    public static string GetCurrentVersionDisplay()
    {
        var v = GetCurrentVersion();
        return v.Revision > 0
            ? $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}"
            : $"{v.Major}.{v.Minor}.{v.Build}";
    }

    public static bool TryParseNormalizedVersion(string? raw, out Version version)
    {
        version = new Version(0, 0, 0, 0);
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var span = raw.AsSpan().Trim();
        var plusIndex = span.IndexOf('+');
        if (plusIndex >= 0)
            span = span[..plusIndex];

        if (span.Length > 0 && (span[0] == 'v' || span[0] == 'V'))
            span = span[1..];

        // Reject prerelease suffixes such as "-beta.1" for strict stable release matching.
        if (span.IndexOf('-') >= 0 || span.IsEmpty)
            return false;

        var text = span.ToString();
        if (!Version.TryParse(text, out var parsed) || parsed is null)
            return false;

        version = NormalizeVersion(parsed);
        return true;
    }

    private static Version NormalizeVersion(Version v) =>
        new(
            Math.Max(0, v.Major),
            Math.Max(0, v.Minor),
            Math.Max(0, v.Build),
            Math.Max(0, v.Revision));
}
