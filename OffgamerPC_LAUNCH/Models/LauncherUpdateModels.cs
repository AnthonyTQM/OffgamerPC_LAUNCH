using System;

namespace OffgamerPC_LAUNCH.Models
{
    /// <summary>
    /// Archivo instalable publicado como parte de una version.
    /// </summary>
    public sealed class LauncherUpdateAsset
    {
        public string Name { get; init; } = string.Empty;
        public Uri DownloadUrl { get; init; } = new("about:blank");
        public long Size { get; init; }
        public string Sha256 { get; init; } = string.Empty;
        public Uri? ChecksumDownloadUrl { get; init; }
    }

    /// <summary>
    /// Resultado normalizado de consultar la ultima version estable.
    /// </summary>
    public sealed class LauncherUpdateInfo
    {
        public Version CurrentVersion { get; init; } = new(0, 0, 0);
        public Version LatestVersion { get; init; } = new(0, 0, 0);
        public bool IsUpdateAvailable => LatestVersion > CurrentVersion;
        public string ReleaseNotes { get; init; } = string.Empty;
        public Uri ReleasePageUrl { get; init; } = new("about:blank");
        public LauncherUpdateAsset? InstallerAsset { get; init; }
    }
}
