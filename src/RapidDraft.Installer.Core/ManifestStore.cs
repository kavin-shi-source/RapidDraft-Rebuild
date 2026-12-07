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
        try
        {
            return File.Exists(ManifestPath)
                ? JsonSerializer.Deserialize<InstallManifest>(File.ReadAllText(ManifestPath), Json)
                : null;
        }
        catch
        {
            return null;
        }
    }

    public static void Save(InstallManifest manifest)
    {
        Directory.CreateDirectory(ProductDataDirectory);
        File.WriteAllText(ManifestPath, JsonSerializer.Serialize(manifest, Json));
    }
}
