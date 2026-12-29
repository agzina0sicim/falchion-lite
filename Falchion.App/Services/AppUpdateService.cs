using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace Falchion.App.Services;

public enum UpdateCheckStatus
{
    UpToDate,
    UpdateAvailable,
    NoCompatibleAsset,
    Failed
}

public sealed record UpdateReleaseInfo(
    Version Version,
    string VersionDisplay,
    string TagName,
    string ReleaseUrl,
    string AssetName,
    string DownloadUrl,
    long AssetSize,
    string? ExpectedSha256,
    string? ChecksumsAssetUrl,
    string? ReleaseNotes);

public sealed record UpdateCheckResult(
    UpdateCheckStatus Status,
    Version CurrentVersion,
    UpdateReleaseInfo? Release = null,
    string? ErrorMessage = null);

public interface IAppUpdateService
{
    Version CurrentVersion { get; }
    string CurrentVersionDisplay { get; }
    Task<UpdateCheckResult> CheckForUpdateAsync(CancellationToken cancellationToken = default);
    Task<string> DownloadInstallerAsync(
        UpdateReleaseInfo release,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);
    bool LaunchInstaller(string installerPath, out string? errorMessage);
    bool OpenReleasePage(string? url, out string? errorMessage);
}

internal sealed class NullAppUpdateService : IAppUpdateService
{
    public static readonly NullAppUpdateService Instance = new();

    public Version CurrentVersion { get; } = AppIdentity.GetCurrentVersion();
    public string CurrentVersionDisplay { get; } = AppIdentity.GetCurrentVersionDisplay();

    public Task<UpdateCheckResult> CheckForUpdateAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new UpdateCheckResult(UpdateCheckStatus.UpToDate, CurrentVersion));

    public Task<string> DownloadInstallerAsync(
        UpdateReleaseInfo release,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Updates are disabled.");

    public bool LaunchInstaller(string installerPath, out string? errorMessage)
    {
        errorMessage = "Updates are disabled.";
        return false;
    }

    public bool OpenReleasePage(string? url, out string? errorMessage)
    {
        errorMessage = "Updates are disabled.";
        return false;
    }
}

internal sealed class GitHubUpdateService : IAppUpdateService
{
    private const long MaxInstallerBytes = 200L * 1024 * 1024;
    private const long MaxChecksumsBytes = 64L * 1024;
    private const int MaxRedirects = 5;

    private static readonly HashSet<string> AllowedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "api.github.com",
        "github.com",
        "objects.githubusercontent.com",
        "release-assets.githubusercontent.com"
    };

    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(5);

    private readonly string _apiUrl;
    private readonly Version _currentVersion;
    private readonly string _currentVersionDisplay;
    private readonly string _downloadDirectory;
    private readonly HttpMessageHandler? _injectedHandler;
    private readonly Func<string, string[], (bool Succeeded, string? Error)> _processLauncher;
    private readonly Func<string, (bool Succeeded, string? Error)> _urlOpener;

    public GitHubUpdateService()
        : this(
            AppIdentity.GitHubLatestReleaseApiUrl,
            AppIdentity.GetCurrentVersion(),
            AppIdentity.GetCurrentVersionDisplay(),
            Path.Combine(Path.GetTempPath(), AppIdentity.Name, "updates"),
            injectedHandler: null,
            DefaultLaunchInstaller,
            DefaultOpenUrl)
    {
    }

    internal GitHubUpdateService(
        string apiUrl,
        Version currentVersion,
        string currentVersionDisplay,
        string downloadDirectory,
        HttpMessageHandler? injectedHandler,
        Func<string, string[], (bool Succeeded, string? Error)>? processLauncher = null,
        Func<string, (bool Succeeded, string? Error)>? urlOpener = null)
    {
        _apiUrl = apiUrl;
        _currentVersion = currentVersion;
        _currentVersionDisplay = currentVersionDisplay;
        _downloadDirectory = downloadDirectory;
        _injectedHandler = injectedHandler;
        _processLauncher = processLauncher ?? DefaultLaunchInstaller;
        _urlOpener = urlOpener ?? DefaultOpenUrl;
    }

    public Version CurrentVersion => _currentVersion;
    public string CurrentVersionDisplay => _currentVersionDisplay;

    public async Task<UpdateCheckResult> CheckForUpdateAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var client = CreateClient(RequestTimeout);
            using var response = await SendGetWithSafeRedirectsAsync(
                client,
                _apiUrl,
                acceptHeader: "application/vnd.github+json",
                completion: HttpCompletionOption.ResponseContentRead,
                cancellationToken).ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return new UpdateCheckResult(UpdateCheckStatus.Failed, _currentVersion,
                    ErrorMessage: "No GitHub release found yet.");

            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
                return new UpdateCheckResult(UpdateCheckStatus.Failed, _currentVersion,
                    ErrorMessage: "GitHub API rate limit reached. Please try again later.");

            if (!response.IsSuccessStatusCode)
                return new UpdateCheckResult(UpdateCheckStatus.Failed, _currentVersion,
                    ErrorMessage: $"GitHub check failed (HTTP {(int)response.StatusCode}).");

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);

            return ParseLatestRelease(doc.RootElement, _currentVersion);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return new UpdateCheckResult(UpdateCheckStatus.Failed, _currentVersion,
                ErrorMessage: "Could not connect to GitHub.");
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException)
        {
            return new UpdateCheckResult(UpdateCheckStatus.Failed, _currentVersion,
                ErrorMessage: "Could not read response from GitHub.");
        }
    }

    public async Task<string> DownloadInstallerAsync(
        UpdateReleaseInfo release,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsSafeFileName(release.AssetName) || !release.AssetName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Invalid installer filename.");

        if (!IsAllowedGitHubUrl(release.DownloadUrl))
            throw new InvalidDataException("Unsupported download source.");

        if (release.AssetSize is < 0 or > MaxInstallerBytes)
            throw new InvalidDataException("Installer size is outside the allowed range.");

        string? expectedHash = null;
        if (!string.IsNullOrWhiteSpace(release.ExpectedSha256))
        {
            if (!TryNormalizeSha256(release.ExpectedSha256, out expectedHash))
                throw new InvalidDataException("Invalid SHA-256 checksum in release.");
        }

        using var client = CreateClient(DownloadTimeout);

        if (!string.IsNullOrWhiteSpace(release.ChecksumsAssetUrl))
        {
            var checksumsHash = await TryFetchChecksumFromSumsFileAsync(
                client, release.ChecksumsAssetUrl, release.AssetName, cancellationToken).ConfigureAwait(false);

            if (checksumsHash is not null)
            {
                if (expectedHash is not null && !string.Equals(expectedHash, checksumsHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Checksums in release do not match.");
                expectedHash ??= checksumsHash;
            }
        }

        Directory.CreateDirectory(_downloadDirectory);
        var destinationPath = Path.Combine(_downloadDirectory, release.AssetName);
        var tempPath = Path.Combine(_downloadDirectory, $"{release.AssetName}.{Guid.NewGuid():N}.part");

        try
        {
            using var response = await SendGetWithSafeRedirectsAsync(
                client,
                release.DownloadUrl,
                acceptHeader: "application/octet-stream",
                completion: HttpCompletionOption.ResponseHeadersRead,
                cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
                throw new IOException($"Download failed (HTTP {(int)response.StatusCode}).");

            var totalBytes = release.AssetSize > 0
                ? release.AssetSize
                : response.Content.Headers.ContentLength ?? -1;

            if (totalBytes > MaxInstallerBytes)
                throw new InvalidDataException("Installer download is unexpectedly large.");

            long downloaded = 0;
            using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var network = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
            await using (var file = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                var buffer = new byte[81920];
                int read;
                while ((read = await network.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    downloaded += read;
                    if (downloaded > MaxInstallerBytes)
                        throw new InvalidDataException("Installer download exceeds size limit.");

                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    hasher.AppendData(buffer, 0, read);

                    if (totalBytes > 0)
                        progress?.Report(Math.Clamp(downloaded * 100.0 / totalBytes, 0, 100));
                }
            }

            if (downloaded == 0)
                throw new InvalidDataException("Downloaded file is empty.");

            if (release.AssetSize > 0 && downloaded != release.AssetSize)
                throw new InvalidDataException("Download was incomplete (file size mismatch).");

            if (expectedHash is not null)
            {
                var actualHash = Convert.ToHexString(hasher.GetHashAndReset());
                if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("SHA-256 checksum verification failed.");
            }

            progress?.Report(100);
            File.Move(tempPath, destinationPath, overwrite: true);
            return destinationPath;
        }
        catch
        {
            TryDeleteFile(tempPath);
            throw;
        }
    }

    public bool LaunchInstaller(string installerPath, out string? errorMessage)
    {
        try
        {
            var fullPath = Path.GetFullPath(installerPath);
            var expectedDir = Path.GetFullPath(_downloadDirectory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!fullPath.StartsWith(expectedDir, StringComparison.OrdinalIgnoreCase) ||
                !fullPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(fullPath))
            {
                errorMessage = "Downloaded installer was not found.";
                return false;
            }

            var (succeeded, error) = _processLauncher(fullPath, ["/SILENT", "/CLOSEAPPLICATIONS", "/NORESTART", "/RELAUNCH=1"]);
            errorMessage = error;
            return succeeded;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            errorMessage = "Could not launch installer.";
            return false;
        }
    }

    public bool OpenReleasePage(string? url, out string? errorMessage)
    {
        var target = IsAllowedRepoPageUrl(url) ? url! : AppIdentity.GitHubReleasesUrl;
        var (succeeded, error) = _urlOpener(target);
        errorMessage = error;
        return succeeded;
    }

    internal static UpdateCheckResult ParseLatestRelease(JsonElement root, Version currentVersion)
    {
        if (root.ValueKind != JsonValueKind.Object)
            return new UpdateCheckResult(UpdateCheckStatus.Failed, currentVersion,
                ErrorMessage: "Invalid release format.");

        if (GetBoolean(root, "draft") || GetBoolean(root, "prerelease"))
            return new UpdateCheckResult(UpdateCheckStatus.UpToDate, currentVersion);

        var tagName = GetString(root, "tag_name");
        if (!AppIdentity.TryParseNormalizedVersion(tagName, out var remoteVersion))
            return new UpdateCheckResult(UpdateCheckStatus.Failed, currentVersion,
                ErrorMessage: "Could not parse version number from GitHub release.");

        if (remoteVersion <= currentVersion)
            return new UpdateCheckResult(UpdateCheckStatus.UpToDate, currentVersion);

        var htmlUrl = GetString(root, "html_url");
        var safeReleaseUrl = IsAllowedRepoPageUrl(htmlUrl) ? htmlUrl! : AppIdentity.GitHubReleasesUrl;
        var notes = GetString(root, "body");

        if (!root.TryGetProperty("assets", out var assetsElement) || assetsElement.ValueKind != JsonValueKind.Array)
            return new UpdateCheckResult(UpdateCheckStatus.NoCompatibleAsset, currentVersion,
                ErrorMessage: $"Version v{FormatVersion(remoteVersion)} found, but no Windows installer is attached.");

        var selected = SelectInstallerAsset(assetsElement, out var checksumsUrl);
        if (selected is null)
            return new UpdateCheckResult(UpdateCheckStatus.NoCompatibleAsset, currentVersion,
                ErrorMessage: $"Version v{FormatVersion(remoteVersion)} found, but no compatible win-x64 installer is attached.");

        var release = new UpdateReleaseInfo(
            Version: remoteVersion,
            VersionDisplay: FormatVersion(remoteVersion),
            TagName: tagName!,
            ReleaseUrl: safeReleaseUrl,
            AssetName: selected.Value.Name,
            DownloadUrl: selected.Value.Url,
            AssetSize: selected.Value.Size,
            ExpectedSha256: selected.Value.Sha256,
            ChecksumsAssetUrl: checksumsUrl,
            ReleaseNotes: notes);

        return new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, currentVersion, Release: release);
    }

    internal static string? ParseChecksumForFile(string content, string targetFileName)
    {
        using var reader = new StringReader(content);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            var trimmed = line.Trim();
            if (trimmed.Length < 66 || trimmed.StartsWith('#'))
                continue;

            var sepIndex = trimmed.IndexOfAny([' ', '\t']);
            if (sepIndex != 64)
                continue;

            var hashCandidate = trimmed[..64];
            if (!IsHexString(hashCandidate))
                continue;

            var filePart = trimmed[(sepIndex + 1)..].Trim().TrimStart('*');
            var candidateName = Path.GetFileName(filePart);
            if (string.Equals(candidateName, targetFileName, StringComparison.OrdinalIgnoreCase))
                return hashCandidate.ToUpperInvariant();
        }

        return null;
    }

    internal static bool IsAllowedGitHubUrl(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return false;

        return string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
               AllowedHosts.Contains(uri.Host);
    }

    internal static bool IsAllowedRepoPageUrl(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return false;

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
            return false;

        var expectedPrefix = $"/{AppIdentity.GitHubOwner}/{AppIdentity.GitHubRepo}";
        return uri.AbsolutePath.Equals(expectedPrefix, StringComparison.OrdinalIgnoreCase) ||
               uri.AbsolutePath.StartsWith(expectedPrefix + "/", StringComparison.OrdinalIgnoreCase);
    }

    private async Task<string?> TryFetchChecksumFromSumsFileAsync(
        HttpClient client,
        string checksumsUrl,
        string assetName,
        CancellationToken cancellationToken)
    {
        if (!IsAllowedGitHubUrl(checksumsUrl))
            return null;

        try
        {
            using var response = await SendGetWithSafeRedirectsAsync(
                client,
                checksumsUrl,
                acceptHeader: "text/plain",
                completion: HttpCompletionOption.ResponseContentRead,
                cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
                return null;

            if (response.Content.Headers.ContentLength is > MaxChecksumsBytes)
                return null;

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            if (bytes.Length > MaxChecksumsBytes)
                return null;

            var text = System.Text.Encoding.UTF8.GetString(bytes);
            return ParseChecksumForFile(text, assetName);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return null;
        }
    }

    private async Task<HttpResponseMessage> SendGetWithSafeRedirectsAsync(
        HttpClient client,
        string initialUrl,
        string acceptHeader,
        HttpCompletionOption completion,
        CancellationToken cancellationToken)
    {
        var currentUrl = initialUrl;
        for (var hop = 0; hop <= MaxRedirects; hop++)
        {
            if (!IsAllowedGitHubUrl(currentUrl))
                throw new InvalidDataException("Redirect to disallowed host blocked.");

            using var request = new HttpRequestMessage(HttpMethod.Get, currentUrl);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(acceptHeader));
            var response = await client.SendAsync(request, completion, cancellationToken).ConfigureAwait(false);

            if (IsRedirectStatus(response.StatusCode) && response.Headers.Location is { } location)
            {
                var nextUri = location.IsAbsoluteUri ? location : new Uri(new Uri(currentUrl), location);
                response.Dispose();
                if (hop == MaxRedirects)
                    throw new InvalidDataException("Too many redirects while accessing GitHub.");
                currentUrl = nextUri.AbsoluteUri;
                continue;
            }

            return response;
        }

        throw new InvalidDataException("Too many redirects while accessing GitHub.");
    }

    private HttpClient CreateClient(TimeSpan timeout)
    {
        HttpMessageHandler handler;
        bool disposeHandler;
        if (_injectedHandler is not null)
        {
            handler = _injectedHandler;
            disposeHandler = false;
        }
        else
        {
            handler = new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                MaxConnectionsPerServer = 2,
                PooledConnectionLifetime = TimeSpan.FromMinutes(2)
            };
            disposeHandler = true;
        }

        var client = new HttpClient(handler, disposeHandler)
        {
            Timeout = timeout
        };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue(AppIdentity.Name, _currentVersionDisplay));
        return client;
    }

    private static (string Name, string Url, long Size, string? Sha256)? SelectInstallerAsset(
        JsonElement assets,
        out string? checksumsUrl)
    {
        checksumsUrl = null;
        (string Name, string Url, long Size, string? Sha256)? preferredMatch = null;
        (string Name, string Url, long Size, string? Sha256)? fallbackMatch = null;

        foreach (var asset in assets.EnumerateArray())
        {
            if (asset.ValueKind != JsonValueKind.Object)
                continue;

            var name = GetString(asset, "name");
            var url = GetString(asset, "browser_download_url");
            if (string.IsNullOrWhiteSpace(name) || !IsSafeFileName(name) || !IsAllowedGitHubUrl(url))
                continue;

            if (string.Equals(name, "SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
            {
                checksumsUrl = url;
                continue;
            }

            if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                !name.Contains("setup", StringComparison.OrdinalIgnoreCase) ||
                !name.Contains("win-x64", StringComparison.OrdinalIgnoreCase))
                continue;

            var size = GetInt64(asset, "size");
            // Preserve malformed digests so DownloadInstallerAsync fails closed instead of silently skipping verification.
            var rawDigest = GetString(asset, "digest");
            var sha256 = string.IsNullOrWhiteSpace(rawDigest) ? null : rawDigest;

            var candidate = (name, url!, size, sha256);
            if (name.StartsWith("FalchionLite-Setup-", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Falchion-Lite-Setup-", StringComparison.OrdinalIgnoreCase))
            {
                preferredMatch ??= candidate;
            }
            else
            {
                fallbackMatch ??= candidate;
            }
        }

        return preferredMatch ?? fallbackMatch;
    }

    private static bool TryNormalizeSha256(string raw, out string? normalized)
    {
        normalized = null;
        var span = raw.AsSpan().Trim();
        const string prefix = "sha256:";
        if (span.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            span = span[prefix.Length..];

        if (span.Length != 64 || !IsHexString(span))
            return false;

        normalized = span.ToString().ToUpperInvariant();
        return true;
    }

    private static bool IsHexString(ReadOnlySpan<char> value)
    {
        foreach (var ch in value)
        {
            if (!Uri.IsHexDigit(ch))
                return false;
        }

        return value.Length > 0;
    }

    private static bool IsSafeFileName(string name) =>
        !string.IsNullOrWhiteSpace(name) &&
        !name.Contains("..", StringComparison.Ordinal) &&
        name.IndexOfAny(['/', '\\', ':']) < 0 &&
        string.Equals(name, Path.GetFileName(name), StringComparison.Ordinal);

    private static bool IsRedirectStatus(HttpStatusCode code) =>
        code is HttpStatusCode.MovedPermanently
            or HttpStatusCode.Found
            or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect
            or HttpStatusCode.PermanentRedirect;

    private static string FormatVersion(Version version) =>
        version.Revision > 0
            ? $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}"
            : $"{version.Major}.{version.Minor}.{version.Build}";

    private static string? GetString(JsonElement obj, string property) =>
        obj.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool GetBoolean(JsonElement obj, string property) =>
        obj.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.True;

    private static long GetInt64(JsonElement obj, string property) =>
        obj.TryGetProperty(property, out var value) && value.TryGetInt64(out var parsed) ? parsed : 0;

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best-effort cleanup of partial download.
        }
    }

    private static (bool Succeeded, string? Error) DefaultLaunchInstaller(string path, string[] args)
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = false
            };
            foreach (var arg in args)
                startInfo.ArgumentList.Add(arg);

            var process = Process.Start(startInfo);
            return process is not null
                ? (true, null)
                : (false, "Could not start installer process.");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return (false, $"Could not launch installer: {ex.Message}");
        }
    }

    private static (bool Succeeded, string? Error) DefaultOpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
            return (true, null);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return (false, "Could not open browser.");
        }
    }
}
