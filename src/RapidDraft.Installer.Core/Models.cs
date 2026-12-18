namespace RapidDraft.Installer.Core;

/// <summary>检测到的 3ds Max 安装。</summary>
public sealed record DetectedMaxInstallation(string Year, string InstallDirectory, string Source = "");

/// <summary>一个候选安装路径（来自注册表/常用目录/手动选择）。</summary>
public sealed record MaxPathCandidate(string? Year, string? Path, string Source);

/// <summary>包目录：产品名 + 支持的 Max 年份 → 注册表版本号。</summary>
public sealed class PackageCatalog
{
    public string ProductName { get; set; } = "kavin_shi‘s 3AD";
    public string ProductSubtitle { get; set; } = "施工图绘制系统";
    public string ScriptFolderName { get; set; } = "RapidDraft";
    public List<PackageVersion> Versions { get; set; } = new List<PackageVersion>();

    public static PackageCatalog Default() => new PackageCatalog
    {
        Versions =
        {
            new PackageVersion("2022", "24.0"),
            new PackageVersion("2023", "25.0"),
            new PackageVersion("2024", "26.0"),
            new PackageVersion("2025", "27.0"),
            new PackageVersion("2026", "28.0"),
            new PackageVersion("2027", "29.0")
        }
    };
}

public sealed record PackageVersion(string Year, string RegistryVersion);

/// <summary>已安装版本记录（写入 install-manifest.json）。</summary>
public sealed class InstalledVersionRecord
{
    public string Year { get; set; } = "";
    public string? ProfileRoot { get; set; }
    public string MaxRoot { get; set; } = "";
    public List<string> Files { get; set; } = new List<string>();
    public string ScriptFolderName { get; set; } = "RapidDraft";
    public Dictionary<string, string> Sha256 { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string>? AssetFiles { get; set; }
}

/// <summary>安装清单。</summary>
public sealed class InstallManifest
{
    public string Product { get; set; } = "RapidDraft";
    public string Version { get; set; } = "";
    public string? UninstallerSha256 { get; set; }
    public DateTimeOffset InstalledAt { get; set; }
    public List<InstalledVersionRecord> Installations { get; set; } = new List<InstalledVersionRecord>();
}
