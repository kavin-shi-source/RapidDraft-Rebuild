using RapidDraft.Installer.Core;
using Xunit;

namespace RapidDraft.Core.Tests;

public class InstallerTests
{
    private static Dictionary<string, string> Versions() => new()
    {
        ["2025"] = "27.0",
        ["2026"] = "28.0",
        ["2027"] = "29.0"
    };

    [Fact]
    public void NormalizeDirectory_HandlesExeQuotesAndInvalid()
    {
        Assert.Equal(@"C:\Autodesk\3ds Max 2026", MaxInstallationDetector.NormalizeDirectory(@"C:\Autodesk\3ds Max 2026\3dsmax.exe"));
        Assert.Equal(@"C:\Autodesk\3ds Max 2026", MaxInstallationDetector.NormalizeDirectory(@"""C:\Autodesk\3ds Max 2026"""));
        Assert.Equal(@"C:\Autodesk\3ds Max 2026", MaxInstallationDetector.NormalizeDirectory(@"C:\Autodesk\3ds Max 2026\"));
        Assert.Null(MaxInstallationDetector.NormalizeDirectory("relative\\path"));
        Assert.Null(MaxInstallationDetector.NormalizeDirectory("   "));
        Assert.Null(MaxInstallationDetector.NormalizeDirectory(null));
    }

    [Fact]
    public void UninstallYear_MatchesSupported()
    {
        var v = Versions();
        Assert.Equal("2026", MaxInstallationDetector.UninstallYear("Autodesk 3ds Max 2026 (64-bit)", v));
        Assert.Equal("2025", MaxInstallationDetector.UninstallYear("3ds Max 2025", v));
        Assert.Null(MaxInstallationDetector.UninstallYear("3ds Max", v));
        Assert.Null(MaxInstallationDetector.UninstallYear("Autodesk 3ds Max 2020 (64-bit)", v));
    }

    [Fact]
    public void Resolve_DetectsDedupsAndFilters()
    {
        var candidates = new[]
        {
            new MaxPathCandidate("2026", @"C:\Autodesk\3ds Max 2026", "reg"),
            new MaxPathCandidate("2026", @"C:\Autodesk\3ds Max 2026", "reg2"), // 重复
            new MaxPathCandidate(null, @"C:\Autodesk\3ds Max 2027", "common"),
            new MaxPathCandidate("2025", @"C:\Autodesk\3ds Max 2025", "reg"),
            new MaxPathCandidate("2024", @"C:\Autodesk\3ds Max 2024", "reg") // 不支持
        };

        static int? ReadMajor(string exe)
        {
            string name = Path.GetFileName(Path.GetDirectoryName(exe)!)!;
            return int.Parse(name.Replace("3ds Max ", "")) - 1998;
        }

        var result = MaxInstallationDetector.Resolve(Versions(), candidates, ReadMajor);

        Assert.Equal(3, result.Count);
        Assert.Equal("2025", result[0].Year);
        Assert.Equal("2026", result[1].Year);
        Assert.Equal("2027", result[2].Year);
        Assert.All(result, r => Assert.True(r.InstallDirectory.Contains("3ds Max")));
    }

    [Fact]
    public void CreateRoots_MapsAllRoots()
    {
        var roots = InstallationPaths.CreateRoots(@"C:\Max2026", @"C:\Users\x\AppData\Local", "2026");
        Assert.Equal(@"C:\Max2026\plugins", Assert.Single(roots["Plugin"]));
        Assert.Equal(@"C:\Max2026\scripts", Assert.Single(roots["Scripts"]));
        Assert.Equal(@"C:\Max2026\scripts\startup", Assert.Single(roots["Startup"]));
        Assert.Equal(2, roots["UserMacros"].Count);
        Assert.Equal(2, roots["UserIcons"].Count);
        Assert.EndsWith(@"Autodesk\3dsMax\2026 - 64bit\CHS\usermacros", roots["UserMacros"][0]);
    }

    [Fact]
    public void Install_CopiesPayloadToRoots()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "rd-install-" + Guid.NewGuid().ToString("N"));
        try
        {
            string payload = Path.Combine(tmp, "payload");
            string maxRoot = Path.Combine(tmp, "max");
            string appData = Path.Combine(tmp, "appdata");
            Directory.CreateDirectory(Path.Combine(payload, "Scripts", "RapidDraft"));
            Directory.CreateDirectory(Path.Combine(payload, "UserMacros"));
            File.WriteAllText(Path.Combine(payload, "Scripts", "RapidDraft", "RapidDraft.Main.ms"), "-- test");
            File.WriteAllText(Path.Combine(payload, "UserMacros", "RapidDraft-RapidDraft.mcr"), "-- macro");

            var installed = InstallerCore.Install(maxRoot, appData, "2026", payload);

            Assert.Equal(3, installed.Count); // Scripts 1 + UserMacros 2(CHS/ENU)
            Assert.Contains(installed, p => p.EndsWith(@"scripts\RapidDraft\RapidDraft.Main.ms"));
            Assert.Equal(2, installed.Count(p => p.EndsWith("RapidDraft-RapidDraft.mcr")));
        }
        finally
        {
            if (Directory.Exists(tmp)) Directory.Delete(tmp, recursive: true);
        }
    }

    [Fact]
    public void UninstallPreservesUnknownModifiedAndLegacyFiles()
    {
        string tmp = Directory.CreateTempSubdirectory("3ad-owned-").FullName;
        try
        {
            Assert.Throws<InvalidDataException>(() => InstallerCore.ValidatePayload(tmp));
            string dir = Directory.CreateDirectory(Path.Combine(tmp, "scripts", "RapidDraft")).FullName;
            var record = new InstalledVersionRecord { Year = "2026", MaxRoot = tmp };
            string managed = Path.Combine(dir, "managed.ms"), custom = Path.Combine(dir, "custom.ms");
            string user = Path.Combine(dir, "user.rdproj"), legacy = Path.Combine(dir, "old.pat");
            foreach (var file in new[] { managed, custom, user, legacy }) File.WriteAllText(file, "original");
            record.Files.AddRange(new[] { managed, custom, legacy });
            record.Sha256[managed] = record.Sha256[custom] = InstallerCore.Hash(managed);
            File.WriteAllText(custom, "changed");
            using (File.Open(managed, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Assert.ThrowsAny<IOException>(() => InstallerUninstaller.RemoveOwnedFiles(record, tmp));
            InstallerUninstaller.RemoveOwnedFiles(record, tmp);
            Assert.False(File.Exists(managed));
            Assert.Equal("changed", File.ReadAllText(custom));
            Assert.True(File.Exists(user) && File.Exists(legacy));
            record.Files.Add(user = Path.Combine(tmp, "outside"));
            record.Sha256[user] = "invalid";
            Assert.Throws<InvalidDataException>(() => InstallerUninstaller.RemoveOwnedFiles(record, tmp));
        }
        finally { Directory.Delete(tmp, true); }
    }

    [Fact]
    public void InstallRejectsUnmanagedFilesBeforeWritingAndMatchesUninstallRoots()
    {
        var tmp = Directory.CreateTempSubdirectory("3ad-check-").FullName;
        try
        {
            var max = Path.Combine(tmp, "Max");
            var payload = Path.Combine(tmp, "payload");
            var profile = Path.Combine(tmp, "profile");
            string plugin = Path.Combine(max, "plugins", "RapidDraft.dlu");
            string startup = Path.Combine(max, "scripts", "startup", "RapidDraft.ms");
            foreach (string file in new[] { plugin, Path.Combine(payload,"Plugin","RapidDraft.dlu"),
                                           Path.Combine(payload,"Startup","RapidDraft.ms") })
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, file);
            }
            Assert.Throws<IOException>(() => InstallerCore.Install(max, profile, "2026", payload));
            Assert.Equal(plugin, File.ReadAllText(plugin));
            Assert.False(File.Exists(startup));
            File.Delete(plugin);
            var files = InstallerCore.Install(max, profile, "2026", payload);
            var record = new InstalledVersionRecord { MaxRoot = max, Year = "2026", ProfileRoot = profile,
                Files = files.ToList(), Sha256 = files.ToDictionary(file => file, InstallerCore.Hash) };
            Assert.Throws<InvalidDataException>(() => InstallerUninstaller.RemoveOwnedFiles(record, tmp));
            Assert.True(File.Exists(startup));
            InstallerUninstaller.RemoveOwnedFiles(record, profile);
            Assert.False(File.Exists(plugin) || File.Exists(startup));
        }
        finally { Directory.Delete(tmp, true); }
    }
}
