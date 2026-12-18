namespace RapidDraft.Installer.Core;

/// <summary>安装根目录映射（与原版 InstallationPaths 对齐）。</summary>
public static class InstallationPaths
{
    public static IReadOnlyList<string> Languages { get; } = Array.AsReadOnly(new[] { "CHS", "ENU" });

    public static IReadOnlyList<string> ProfileRoots(string localAppData, string year)
    {
        if (year.Length != 4 || year.Any(c => c < '0' || c > '9'))
        {
            throw new InvalidDataException("Max 年份无效。");
        }
        return Languages
            .Select(lang => Path.Combine(localAppData, "Autodesk", "3dsMax", year + " - 64bit", lang))
            .ToArray();
    }

    /// <summary>各 payload 根（Plugin/Scripts/Startup/UserMacros/UserIcons）→ 目标目录列表。</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> CreateRoots(
        string maxRoot, string localAppData, string year)
    {
        IReadOnlyList<string> profiles = ProfileRoots(localAppData, year);
        return new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["Plugin"] = new[] { Path.Combine(maxRoot, "plugins") },
            ["Scripts"] = new[] { Path.Combine(maxRoot, "scripts") },
            ["Startup"] = new[] { Path.Combine(maxRoot, "scripts", "startup") },
            ["UserMacros"] = profiles.Select(p => Path.Combine(p, "usermacros")).ToArray(),
            ["UserIcons"] = profiles.Select(p => Path.Combine(p, "usericons")).ToArray()
        };
    }

    /// <summary>Limit shared Max folders to product-owned locations or named plugin/startup files.</summary>
    public static bool IsManagedPath(string path, string maxRoot, string localAppData, string year)
    {
        if (!Path.IsPathFullyQualified(path) || !Path.IsPathFullyQualified(maxRoot)) return false;
        string full = Path.GetFullPath(path);
        var roots = CreateRoots(maxRoot, localAppData, year);
        bool Below(string root) => full.StartsWith(Path.GetFullPath(root) + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);
        if (Below(Path.Combine(maxRoot, "scripts", "RapidDraft")) ||
            Below(Path.Combine(maxRoot, "plugins", "RapidDraft")) ||
            roots["UserMacros"].Concat(roots["UserIcons"]).Any(Below)) return true;
        string? directory = Path.GetDirectoryName(full);
        return Path.GetFileName(full).StartsWith("RapidDraft", StringComparison.OrdinalIgnoreCase) &&
            (string.Equals(directory, roots["Plugin"][0], StringComparison.OrdinalIgnoreCase) ||
             string.Equals(directory, roots["Startup"][0], StringComparison.OrdinalIgnoreCase));
    }

    public static void CheckProfile(InstalledVersionRecord record, string localAppData)
    {
        if (!string.IsNullOrEmpty(record.ProfileRoot) &&
            !string.Equals(Path.GetFullPath(record.ProfileRoot), Path.GetFullPath(localAppData), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("请使用原安装账户处理宏和图标，原配置目录为 " + record.ProfileRoot);
    }
}
