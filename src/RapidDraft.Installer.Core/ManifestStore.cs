using System.Text.Json;

namespace RapidDraft.Installer.Core;

/// <summary>安装清单（install-manifest.json）的读写，存储于 %ProgramData%\RapidDraft\。</summary>
public static class ManifestStore
{
    public static string ProductDataDirectory { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "RapidDraft");

    public static string ManifestPath => Path.Combine(ProductDataDirectory, "install-manifest.json");

    private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { WriteIndented = true };

    public static InstallManifest? Load()
    {
        if (!File.Exists(ManifestPath)) return null;
        return JsonSerializer.Deserialize<InstallManifest>(File.ReadAllText(ManifestPath), Json)
            ?? throw new InvalidDataException("原安装清单无效，已停止更新。");
    }

    public static void Save(InstallManifest manifest)
    {
        Directory.CreateDirectory(ProductDataDirectory);
        string temp = ManifestPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(manifest, Json));
            File.Move(temp, ManifestPath, overwrite: true);
        }
        finally { File.Delete(temp); }
    }
}
