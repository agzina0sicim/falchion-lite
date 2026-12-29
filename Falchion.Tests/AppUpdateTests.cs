using System.Net;
using System.Security.Cryptography;
using System.Text;
using Falchion.App.Models;
using Falchion.App.Services;
using Falchion.App.ViewModels;
using Falchion.Hid;

namespace Falchion.Tests;

public sealed class AppUpdateTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("FalchionUpdate-");

    [Theory]
    [InlineData("v1.0", 1, 0, 0, 0)]
    [InlineData("1.0.0", 1, 0, 0, 0)]
    [InlineData("v1.2.3+4c104d9", 1, 2, 3, 0)]
    [InlineData("V2.4.1.5", 2, 4, 1, 5)]
    public void ParsesAndNormalizesVersions(string raw, int major, int minor, int build, int rev)
    {
        Assert.True(AppIdentity.TryParseNormalizedVersion(raw, out var version));
        Assert.Equal(new Version(major, minor, build, rev), version);
    }

    [Theory]
    [InlineData("")]
    [InlineData("v1")]
    [InlineData("v1.2.0-beta.1")]
    [InlineData("latest")]
    public void RejectsInvalidOrPrereleaseVersions(string raw)
    {
        Assert.False(AppIdentity.TryParseNormalizedVersion(raw, out _));
    }

    [Fact]
    public async Task CheckDetectsUpToDateAndNormalizesTwoPartGitHubTag()
    {
        const string json = """
        {
          "tag_name": "v1.0",
          "draft": false,
          "prerelease": false,
          "html_url": "https://github.com/agzina0sicim/falchion-lite/releases/tag/v1.0",
          "assets": [
            {
              "name": "FalchionLite-Setup-1.0.0-win-x64.exe",
              "browser_download_url": "https://github.com/agzina0sicim/falchion-lite/releases/download/v1.0/FalchionLite-Setup-1.0.0-win-x64.exe",
              "size": 1234
            }
          ]
        }
        """;

        var service = CreateService(new Version(1, 0, 0, 0), _ => JsonResponse(json));
        var result = await service.CheckForUpdateAsync();
        Assert.Equal(UpdateCheckStatus.UpToDate, result.Status);
        Assert.Null(result.Release);
    }

    [Fact]
    public async Task CheckFindsInstallerAndChecksumsRegardlessOfAssetOrder()
    {
        const string json = """
        {
          "tag_name": "v1.2.0",
          "draft": false,
          "prerelease": false,
          "html_url": "https://github.com/agzina0sicim/falchion-lite/releases/tag/v1.2.0",
          "assets": [
            {
              "name": "FalchionLite-Setup-1.2.0-win-x64.exe",
              "browser_download_url": "https://github.com/agzina0sicim/falchion-lite/releases/download/v1.2.0/FalchionLite-Setup-1.2.0-win-x64.exe",
              "size": 12,
              "digest": "sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef"
            },
            {
              "name": "SHA256SUMS.txt",
              "browser_download_url": "https://github.com/agzina0sicim/falchion-lite/releases/download/v1.2.0/SHA256SUMS.txt",
              "size": 120
            }
          ]
        }
        """;

        var service = CreateService(new Version(1, 0, 0, 0), _ => JsonResponse(json));
        var result = await service.CheckForUpdateAsync();

        Assert.Equal(UpdateCheckStatus.UpdateAvailable, result.Status);
        Assert.NotNull(result.Release);
        Assert.Equal("1.2.0", result.Release!.VersionDisplay);
        Assert.Equal("FalchionLite-Setup-1.2.0-win-x64.exe", result.Release.AssetName);
        Assert.NotNull(result.Release.ChecksumsAssetUrl);
    }

    [Fact]
    public async Task CheckRejectsDraftPrereleaseAndUntrustedAssetHosts()
    {
        const string draftJson = """{"tag_name":"v2.0.0","draft":true,"prerelease":false,"assets":[]}""";
        var draftResult = await CreateService(new Version(1, 0, 0, 0), _ => JsonResponse(draftJson)).CheckForUpdateAsync();
        Assert.Equal(UpdateCheckStatus.UpToDate, draftResult.Status);

        const string untrustedJson = """
        {
          "tag_name": "v2.0.0",
          "draft": false,
          "prerelease": false,
          "html_url": "https://evil.example/release",
          "assets": [
            {
              "name": "FalchionLite-Setup-2.0.0-win-x64.exe",
              "browser_download_url": "https://evil.example/FalchionLite-Setup-2.0.0-win-x64.exe",
              "size": 100
            }
          ]
        }
        """;
        var untrustedResult = await CreateService(new Version(1, 0, 0, 0), _ => JsonResponse(untrustedJson)).CheckForUpdateAsync();
        Assert.Equal(UpdateCheckStatus.NoCompatibleAsset, untrustedResult.Status);
    }

    [Fact]
    public async Task CheckMapsRateLimitAndNotFoundErrors()
    {
        var limited = await CreateService(new Version(1, 0, 0, 0), _ => new HttpResponseMessage(HttpStatusCode.Forbidden)).CheckForUpdateAsync();
        Assert.Equal(UpdateCheckStatus.Failed, limited.Status);
        Assert.Contains("rate limit", limited.ErrorMessage);

        var missing = await CreateService(new Version(1, 0, 0, 0), _ => new HttpResponseMessage(HttpStatusCode.NotFound)).CheckForUpdateAsync();
        Assert.Equal(UpdateCheckStatus.Failed, missing.Status);
        Assert.Contains("No GitHub release", missing.ErrorMessage);
    }

    [Fact]
    public async Task DownloadFollowsAllowedRedirectVerifiesSha256AndLaunchesInstaller()
    {
        var payload = Encoding.UTF8.GetBytes("fake-installer-binary-content");
        var hash = Convert.ToHexString(SHA256.HashData(payload));
        string? launchedPath = null;
        string[]? launchedArgs = null;

        var service = CreateService(
            new Version(1, 0, 0, 0),
            req =>
            {
                if (req.RequestUri!.Host == "github.com")
                {
                    var redirect = new HttpResponseMessage(HttpStatusCode.Found);
                    redirect.Headers.Location = new Uri("https://release-assets.githubusercontent.com/dl/setup.exe");
                    return redirect;
                }

                if (req.RequestUri.AbsolutePath.EndsWith("SHA256SUMS.txt", StringComparison.Ordinal))
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent($"{hash.ToLowerInvariant()}  FalchionLite-Setup-1.1.0-win-x64.exe\n")
                    };

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(payload)
                };
            },
            launcher: (path, args) =>
            {
                launchedPath = path;
                launchedArgs = args;
                return (true, null);
            });

        var release = new UpdateReleaseInfo(
            new Version(1, 1, 0, 0),
            "1.1.0",
            "v1.1.0",
            "https://github.com/agzina0sicim/falchion-lite/releases/tag/v1.1.0",
            "FalchionLite-Setup-1.1.0-win-x64.exe",
            "https://github.com/agzina0sicim/falchion-lite/releases/download/v1.1.0/FalchionLite-Setup-1.1.0-win-x64.exe",
            payload.Length,
            $"sha256:{hash}",
            "https://release-assets.githubusercontent.com/dl/SHA256SUMS.txt",
            ReleaseNotes: null);

        var progressValues = new List<double>();
        var progress = new SyncProgress(progressValues.Add);
        var filePath = await service.DownloadInstallerAsync(release, progress);

        Assert.True(File.Exists(filePath));
        Assert.Equal(payload, await File.ReadAllBytesAsync(filePath));
        Assert.Equal(100, progressValues[^1]);

        Assert.True(service.LaunchInstaller(filePath, out var error));
        Assert.Null(error);
        Assert.Equal(filePath, launchedPath);
        Assert.NotNull(launchedArgs);
        Assert.Equal(["/SILENT", "/CLOSEAPPLICATIONS", "/NORESTART", "/RELAUNCH=1"], launchedArgs!);
    }

    [Fact]
    public async Task DownloadRejectsBadSha256MalformedDigestAndDisallowedRedirect()
    {
        var payload = Encoding.UTF8.GetBytes("installer-bytes");
        var wrongHash = new string('A', 64);

        var badHashService = CreateService(new Version(1, 0, 0, 0), _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(payload)
        });
        var badHashRelease = MakeRelease(payload.Length, $"sha256:{wrongHash}");
        await Assert.ThrowsAsync<InvalidDataException>(() => badHashService.DownloadInstallerAsync(badHashRelease));
        Assert.Empty(_directory.GetFiles());

        var malformedRelease = MakeRelease(payload.Length, "sha256:not-a-hash");
        await Assert.ThrowsAsync<InvalidDataException>(() => badHashService.DownloadInstallerAsync(malformedRelease));

        var badRedirectService = CreateService(new Version(1, 0, 0, 0), _ =>
        {
            var redirect = new HttpResponseMessage(HttpStatusCode.Found);
            redirect.Headers.Location = new Uri("https://evil.example/payload.exe");
            return redirect;
        });
        await Assert.ThrowsAsync<InvalidDataException>(() => badRedirectService.DownloadInstallerAsync(MakeRelease(payload.Length, null)));
        Assert.Empty(_directory.GetFiles());
    }

    [Fact]
    public async Task ViewModelShowsUpdateBannerAndInstallsWithoutHardwareCommands()
    {
        var wired = new MockCommandTransport();
        var release = MakeRelease(10, null);
        var fakeUpdater = new FakeUpdateService(
            new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, new Version(1, 0, 0, 0), release));

        var vm = new MainViewModel(wired, new DryRunCommandTransport(), updateService: fakeUpdater);
        var exitRequested = false;
        vm.UpdateExitRequested += () => exitRequested = true;

        await vm.CheckForUpdatesCommand.ExecuteAsync(null);
        Assert.True(vm.IsUpdateAvailable);
        Assert.True(vm.UpdateBannerVisible);
        Assert.Equal("Update available: v1.1.0", vm.UpdateBannerText);
        Assert.Contains("Update available", vm.TrayTooltipText);

        vm.ShowUpdateSectionCommand.Execute(null);
        Assert.Equal(AppSection.Log, vm.CurrentSection);

        await vm.InstallUpdateCommand.ExecuteAsync(null);
        Assert.True(exitRequested);
        Assert.Equal(1, fakeUpdater.DownloadCalls);
        Assert.Equal(1, fakeUpdater.LaunchCalls);
        Assert.Empty(wired.History);
    }

    [Fact]
    public async Task BackgroundCheckStaysSilentWhenOfflineOrUpToDate()
    {
        var fakeUpdater = new FakeUpdateService(
            new UpdateCheckResult(UpdateCheckStatus.Failed, new Version(1, 0, 0, 0), ErrorMessage: "Offline"));
        var vm = new MainViewModel(new MockCommandTransport(), new DryRunCommandTransport(), updateService: fakeUpdater);

        await vm.CheckForUpdatesInBackgroundAsync();
        Assert.False(vm.IsUpdateAvailable);
        Assert.False(vm.UpdateBannerVisible);
        Assert.False(vm.IsUpdateStatusError);
        Assert.Equal("Not checked yet", vm.UpdateStatusText);
    }

    [Fact]
    public void OpenUrlFallsBackForUntrustedUrl()
    {
        string? opened = null;
        var service = CreateService(
            new Version(1, 0, 0, 0),
            _ => new HttpResponseMessage(HttpStatusCode.OK),
            urlOpener: url =>
            {
                opened = url;
                return (true, null);
            });

        Assert.True(service.OpenReleasePage("https://evil.example/phish", out _));
        Assert.Equal(AppIdentity.GitHubReleasesUrl, opened);

        Assert.True(service.OpenReleasePage("https://github.com/agzina0sicim/falchion-lite/releases/tag/v1.1.0", out _));
        Assert.Equal("https://github.com/agzina0sicim/falchion-lite/releases/tag/v1.1.0", opened);
    }

    private GitHubUpdateService CreateService(
        Version currentVersion,
        Func<HttpRequestMessage, HttpResponseMessage> responder,
        Func<string, string[], (bool Succeeded, string? Error)>? launcher = null,
        Func<string, (bool Succeeded, string? Error)>? urlOpener = null) =>
        new(
            AppIdentity.GitHubLatestReleaseApiUrl,
            currentVersion,
            $"{currentVersion.Major}.{currentVersion.Minor}.{currentVersion.Build}",
            _directory.FullName,
            new StubHandler(responder),
            launcher ?? ((_, _) => (true, null)),
            urlOpener ?? (_ => (true, null)));

    private static UpdateReleaseInfo MakeRelease(long size, string? sha256) =>
        new(
            new Version(1, 1, 0, 0),
            "1.1.0",
            "v1.1.0",
            "https://github.com/agzina0sicim/falchion-lite/releases/tag/v1.1.0",
            "FalchionLite-Setup-1.1.0-win-x64.exe",
            "https://github.com/agzina0sicim/falchion-lite/releases/download/v1.1.0/FalchionLite-Setup-1.1.0-win-x64.exe",
            size,
            sha256,
            ChecksumsAssetUrl: null,
            ReleaseNotes: null);

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    public void Dispose()
    {
        if (_directory.Exists)
            _directory.Delete(recursive: true);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }

    private sealed class SyncProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }

    private sealed class FakeUpdateService(UpdateCheckResult result) : IAppUpdateService
    {
        public Version CurrentVersion { get; } = new(1, 0, 0, 0);
        public string CurrentVersionDisplay => "1.0.0";
        public int DownloadCalls { get; private set; }
        public int LaunchCalls { get; private set; }

        public Task<UpdateCheckResult> CheckForUpdateAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(result);

        public Task<string> DownloadInstallerAsync(
            UpdateReleaseInfo release,
            IProgress<double>? progress = null,
            CancellationToken cancellationToken = default)
        {
            DownloadCalls++;
            progress?.Report(100);
            return Task.FromResult(@"C:\Temp\FalchionLite-Setup-1.1.0-win-x64.exe");
        }

        public bool LaunchInstaller(string installerPath, out string? errorMessage)
        {
            LaunchCalls++;
            errorMessage = null;
            return true;
        }

        public bool OpenReleasePage(string? url, out string? errorMessage)
        {
            errorMessage = null;
            return true;
        }
    }
}
