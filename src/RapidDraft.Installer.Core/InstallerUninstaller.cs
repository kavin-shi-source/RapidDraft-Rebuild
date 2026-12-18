using Microsoft.Win32;

namespace RapidDraft.Installer.Core;

/// <summary>卸载：删除已安装文件 + Windows 卸载注册项。</summary>
public static class InstallerUninstaller
{
    private const string UninstallRegistryPath = "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\RapidDraft";

    public static void Register(InstallManifest manifest)
    {
        using RegistryKey key = Registry.LocalMachine.CreateSubKey(UninstallRegistryPath, writable: true)
            ?? throw new InvalidOperationException("无法创建卸载注册项。");
        key.SetValue("DisplayName", manifest.Product);
        key.SetValue("DisplayVersion", manifest.Version);
        key.SetValue("Publisher", "RapidDraft");
        key.SetValue("InstallLocation", ManifestStore.ProductDataDirectory);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);

        string ps1 = Path.Combine(ManifestStore.ProductDataDirectory, "RapidDraft.Uninstall.ps1");
        string powershell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
        key.SetValue("UninstallString", $"\"{powershell}\" -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{ps1}\"");
    }

    public static void Unregister()
    {
        try
        {
            Registry.LocalMachine.DeleteSubKeyTree(UninstallRegistryPath, throwOnMissingSubKey: false);
        }
        catch
        {
        }
    }

    /// <summary>Only remove unchanged files owned by a hashed installation record.</summary>
    public static void Uninstall(InstallManifest manifest)
    {
        foreach (var record in manifest.Installations)
            RemoveOwnedFiles(record, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        if (File.Exists(ManifestStore.ManifestPath)) File.Delete(ManifestStore.ManifestPath);
    }

    public static void RemoveOwnedFiles(InstalledVersionRecord record, string localAppData)
    {
        if (!Path.IsPathFullyQualified(record.MaxRoot) || record.ScriptFolderName != "RapidDraft")
            throw new InvalidDataException("无效的安装根目录。");
        var roots = InstallationPaths.CreateRoots(record.MaxRoot, localAppData, record.Year);
        string scripts = Path.GetFullPath(Path.Combine(record.MaxRoot, "scripts", "RapidDraft"));
        var allowed = roots["UserMacros"].Concat(roots["UserIcons"]).Append(scripts).Select(Path.GetFullPath).ToArray();
        var pending = new List<string>();
        foreach (string path in record.Files.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!record.Sha256.TryGetValue(path, out string? expected)) continue;
            string file = Path.GetFullPath(path);
            if (!Path.IsPathFullyQualified(path) || !allowed.Any(root =>
                file.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("文件不属于安装目录：" + path);
            try
            {
                for (string? part = file; part != null; part = Path.GetDirectoryName(part))
                    if ((File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0)
                        throw new InvalidDataException("安装路径包含链接：" + part);
                if (InstallerCore.Hash(file).Equals(expected, StringComparison.OrdinalIgnoreCase)) pending.Add(file);
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
        foreach (string file in pending) File.Delete(file);
        if (Directory.Exists(scripts) && (File.GetAttributes(scripts) & FileAttributes.ReparsePoint) == 0 &&
            !Directory.EnumerateFileSystemEntries(scripts).Any()) Directory.Delete(scripts);
    }
}
