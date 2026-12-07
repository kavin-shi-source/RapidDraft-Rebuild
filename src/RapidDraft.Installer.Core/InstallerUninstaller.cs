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

    /// <summary>按清单删除已安装文件与 scripts\RapidDraft 目录，并删除清单。</summary>
    public static void Uninstall(InstallManifest manifest)
    {
        foreach (InstalledVersionRecord record in manifest.Installations)
        {
            foreach (string file in record.Files.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (File.Exists(file))
                {
                    try { File.Delete(file); } catch { }
                }
            }
            string dir = Path.Combine(record.MaxRoot, "scripts", record.ScriptFolderName);
            if (Directory.Exists(dir))
            {
                try { Directory.Delete(dir, recursive: true); } catch { }
            }
        }
        if (File.Exists(ManifestStore.ManifestPath))
        {
            try { File.Delete(ManifestStore.ManifestPath); } catch { }
        }
    }
}
