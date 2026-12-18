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
}
