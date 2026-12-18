using RapidDraft.Installer.Core;
using Xunit;

namespace RapidDraft.Core.Tests;

public class ManifestStoreTests : IDisposable
{
    private readonly string _dir;

    public ManifestStoreTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "rd-manifest-" + Guid.NewGuid().ToString("N"));
        ManifestStore.ProductDataDirectory = _dir;
    }

    public void Dispose()
    {
        ManifestStore.ProductDataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "RapidDraft");
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        var manifest = new InstallManifest
        {
            Product = "RapidDraft",
            Version = "3.3.7",
            Installations =
            {
                new InstalledVersionRecord
                {
                    Year = "2026",
                    MaxRoot = @"C:\Max2026",
                    ScriptFolderName = "RapidDraft",
                    Files = { @"C:\Max2026\scripts\RapidDraft\RapidDraft.Main.ms" }
                }
            }
        };
        ManifestStore.Save(manifest);

        var loaded = ManifestStore.Load();
        Assert.NotNull(loaded);
        Assert.Equal("3.3.7", loaded!.Version);
        Assert.Equal("2026", Assert.Single(loaded.Installations).Year);
        Assert.Single(loaded.Installations[0].Files);
    }

    [Fact]
    public void Uninstall_DeletesListedFiles()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "rd-uninst-" + Guid.NewGuid().ToString("N"));
        try
        {
            string scriptsDir = Path.Combine(tmp, "max", "scripts", "RapidDraft");
            Directory.CreateDirectory(scriptsDir);
            string file = Path.Combine(scriptsDir, "RapidDraft.Main.ms");
            File.WriteAllText(file, "-- test");

            var manifest = new InstallManifest
            {
                Installations =
                {
                    new InstalledVersionRecord
                    {
                        Year = "2026",
                        MaxRoot = Path.Combine(tmp, "max"),
                        ScriptFolderName = "RapidDraft",
                        Files = { file }
                    }
                }
            };
            manifest.Installations[0].Sha256[file] = InstallerCore.Hash(file);
            ManifestStore.Save(manifest);
            InstallerUninstaller.Uninstall(ManifestStore.Load()!);
            Assert.False(File.Exists(ManifestStore.ManifestPath));

            Assert.False(File.Exists(file));
            Assert.False(Directory.Exists(scriptsDir));
        }
        finally
        {
            if (Directory.Exists(tmp)) Directory.Delete(tmp, recursive: true);
        }
    }

    [Fact]
    public void MultiVersionUpgradeRollsBackOnLockedSecondTarget()
    {
        string payload = Path.Combine(_dir, "payload");
        string local = Path.Combine(_dir, "profiles");
        string script = "Scripts/RapidDraft/RapidDraft.Main.ms";
        foreach (var relative in new[] { script, "Scripts/RapidDraft/RapidDraft.App.exe",
            "Scripts/RapidDraft/RapidDraft.Bridge.dll", "Scripts/RapidDraft/Uninstall.ps1",
            "UserMacros/RapidDraft-RapidDraft.mcr", "UserIcons/Kavin3AD_16i.bmp", "UserIcons/Kavin3AD_16a.bmp",
            "UserIcons/Kavin3AD_24i.bmp", "UserIcons/Kavin3AD_24a.bmp" })
        {
            string file = Path.Combine(payload, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "initial");
        }
        var first = new DetectedMaxInstallation("2025", Path.Combine(_dir, "max25"));
        var second = new DetectedMaxInstallation("2026", Path.Combine(_dir, "max26"));
        var both = new[] { first, second };
        // Fail after copying all targets, during manifest publication.
        Directory.CreateDirectory(ManifestStore.ManifestPath);
        Assert.ThrowsAny<Exception>(() => InstallerCore.InstallSelected(both, local, payload, out _));
        Assert.False(File.Exists(Path.Combine(first.InstallDirectory, script)));
        Assert.False(File.Exists(Path.Combine(second.InstallDirectory, script)));
        Directory.Delete(ManifestStore.ManifestPath);
        InstallerCore.InstallSelected(both, local, payload, out _);
        File.WriteAllText(Path.Combine(payload, script), "upgrade");
        string firstFile = Path.Combine(first.InstallDirectory, "scripts/RapidDraft/RapidDraft.Main.ms");
        string secondFile = Path.Combine(second.InstallDirectory, "scripts/RapidDraft/RapidDraft.Main.ms");
        string oldManifest = File.ReadAllText(ManifestStore.ManifestPath);
        File.WriteAllText(secondFile, "custom");
        var conflict = Assert.ThrowsAny<IOException>(() => InstallerCore.InstallSelected(both, local, payload, out _));
        Assert.Contains(Path.GetFullPath(secondFile), conflict.Message);
        Assert.Equal("custom", File.ReadAllText(secondFile));
        Assert.Equal("initial", File.ReadAllText(firstFile));
        Assert.Equal(oldManifest, File.ReadAllText(ManifestStore.ManifestPath));
        File.WriteAllText(secondFile, "initial");
        using (File.Open(secondFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Assert.ThrowsAny<IOException>(() => InstallerCore.InstallSelected(both, local, payload, out _));
        Assert.Equal(oldManifest, File.ReadAllText(ManifestStore.ManifestPath));
        Assert.Equal("initial", File.ReadAllText(firstFile));
        InstallerCore.InstallSelected(new[] { first }, local, payload, out _);
        Assert.Equal(2, ManifestStore.Load()!.Installations.Count);
        Assert.Equal("upgrade", File.ReadAllText(firstFile));
        Assert.Equal("initial", File.ReadAllText(secondFile));
    }
}
