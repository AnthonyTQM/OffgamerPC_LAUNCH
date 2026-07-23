using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using OffgamerPC_LAUNCH.Models;
using OffgamerPC_LAUNCH.Services;

namespace OffgamerPC_LAUNCH.Tests
{
    public class GitHubLauncherUpdateServiceTests
    {
        [Fact]
        public async Task CheckForUpdatesAsync_ParsesLatestStableMsi()
        {
            const string json = """
                {
                  "tag_name": "v1.2.0",
                  "body": "Cambios",
                  "html_url": "https://github.com/owner/repo/releases/tag/v1.2.0",
                  "assets": [
                    {
                      "name": "OffgamerPC Launcher Setup 1.2.0 win-x64.msi",
                      "browser_download_url": "https://github.com/owner/repo/releases/download/v1.2.0/setup.msi",
                      "size": 123,
                      "digest": "sha256:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
                    }
                  ]
                }
                """;

            using var client = new HttpClient(new StubHttpMessageHandler(_ =>
                JsonResponse(json)));
            using var service = new GitHubLauncherUpdateService(
                client,
                new Uri("https://github.com/owner/repo"),
                new Version(1, 1, 9),
                Path.GetTempPath());

            var result = await service.CheckForUpdatesAsync();

            Assert.True(result.IsUpdateAvailable);
            Assert.Equal(new Version(1, 2, 0), result.LatestVersion);
            Assert.NotNull(result.InstallerAsset);
            Assert.Equal(
                "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
                result.InstallerAsset!.Sha256);
        }

        [Fact]
        public async Task DownloadInstallerAsync_VerifiesChecksumBeforeReturningFile()
        {
            var installerBytes = Encoding.UTF8.GetBytes("verified test installer");
            var checksum = Convert.ToHexString(SHA256.HashData(installerBytes)).ToLowerInvariant();
            var testRoot = Path.Combine(Path.GetTempPath(), "OffgamerPC_UpdateTest_" + Guid.NewGuid().ToString("N"));

            try
            {
                using var client = new HttpClient(new StubHttpMessageHandler(request =>
                {
                    if (request.RequestUri?.AbsolutePath.EndsWith(".sha256", StringComparison.Ordinal) == true)
                    {
                        return new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = new StringContent(
                                $"{checksum}  setup.msi",
                                Encoding.UTF8,
                                "text/plain")
                        };
                    }

                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new ByteArrayContent(installerBytes)
                    };
                }));
                using var service = new GitHubLauncherUpdateService(
                    client,
                    new Uri("https://github.com/owner/repo"),
                    new Version(1, 0, 0),
                    testRoot);
                var update = CreateUpdateInfo(
                    checksum: string.Empty,
                    checksumUrl: new Uri("https://github.com/owner/repo/releases/download/v1.1.0/setup.msi.sha256"),
                    size: installerBytes.Length);

                var installerPath = await service.DownloadInstallerAsync(update);

                Assert.True(File.Exists(installerPath));
                Assert.Equal(installerBytes, await File.ReadAllBytesAsync(installerPath));
            }
            finally
            {
                if (Directory.Exists(testRoot))
                {
                    Directory.Delete(testRoot, recursive: true);
                }
            }
        }

        [Fact]
        public async Task DownloadInstallerAsync_RejectsModifiedInstaller()
        {
            var testRoot = Path.Combine(Path.GetTempPath(), "OffgamerPC_UpdateTest_" + Guid.NewGuid().ToString("N"));

            try
            {
                using var client = new HttpClient(new StubHttpMessageHandler(_ =>
                    new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new ByteArrayContent(Encoding.UTF8.GetBytes("modified"))
                    }));
                using var service = new GitHubLauncherUpdateService(
                    client,
                    new Uri("https://github.com/owner/repo"),
                    new Version(1, 0, 0),
                    testRoot);
                var update = CreateUpdateInfo(
                    checksum: new string('a', 64),
                    checksumUrl: null,
                    size: 0);

                await Assert.ThrowsAsync<InvalidDataException>(
                    () => service.DownloadInstallerAsync(update));
                Assert.False(File.Exists(Path.Combine(testRoot, "setup.msi")));
            }
            finally
            {
                if (Directory.Exists(testRoot))
                {
                    Directory.Delete(testRoot, recursive: true);
                }
            }
        }

        private static LauncherUpdateInfo CreateUpdateInfo(
            string checksum,
            Uri? checksumUrl,
            long size)
        {
            return new LauncherUpdateInfo
            {
                CurrentVersion = new Version(1, 0, 0),
                LatestVersion = new Version(1, 1, 0),
                ReleasePageUrl = new Uri("https://github.com/owner/repo/releases/tag/v1.1.0"),
                InstallerAsset = new LauncherUpdateAsset
                {
                    Name = "setup.msi",
                    DownloadUrl = new Uri("https://github.com/owner/repo/releases/download/v1.1.0/setup.msi"),
                    Size = size,
                    Sha256 = checksum,
                    ChecksumDownloadUrl = checksumUrl
                }
            };
        }

        private static HttpResponseMessage JsonResponse(string json)
        {
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        }

        private sealed class StubHttpMessageHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

            public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
            {
                _handler = handler;
            }

            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                return Task.FromResult(_handler(request));
            }
        }
    }
}
