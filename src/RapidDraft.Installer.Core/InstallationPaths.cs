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
}
