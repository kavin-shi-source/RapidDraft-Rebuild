using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace RapidDraft.Installer.Core;

/// <summary>检测本机 3ds Max 安装（注册表 + 常用目录 + 手动目录）。与原版逻辑对齐。</summary>
public static class MaxInstallationDetector
{
    public static IReadOnlyList<DetectedMaxInstallation> Detect(IReadOnlyDictionary<string, string> versions)
        => Resolve(versions, ReadCandidates(versions), ReadExecutableMajor);

    /// <summary>把候选路径解析为受支持年份的安装。readMajor 返回 3dsmax.exe 的 FileMajorPart。</summary>
    public static IReadOnlyList<DetectedMaxInstallation> Resolve(
        IReadOnlyDictionary<string, string> versions,
        IEnumerable<MaxPathCandidate> candidates,
        Func<string, int?> readMajor)
    {
        var dict = new Dictionary<string, DetectedMaxInstallation>(StringComparer.OrdinalIgnoreCase);
        var majors = new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase);

        foreach (MaxPathCandidate candidate in candidates)
        {
            string? dir = NormalizeDirectory(candidate.Path);
            if (dir == null)
            {
                continue;
            }
            string exe = Path.Combine(dir, "3dsmax.exe");
            if (!majors.TryGetValue(exe, out int? major))
            {
                try
                {
                    major = readMajor(exe);
                }
                catch
                {
                    major = null;
                }
                majors[exe] = major;
            }
            if (major.HasValue && major.Value > 0)
            {
                string year = (major.Value + 1998).ToString(CultureInfo.InvariantCulture);
                if (versions.ContainsKey(year) && (candidate.Year == null || candidate.Year == year))
                {
                    dict.TryAdd(year, new DetectedMaxInstallation(year, dir, candidate.Source));
                }
            }
        }
        return dict.Values.OrderBy(x => x.Year, StringComparer.Ordinal).ToArray();
    }

    public static string? NormalizeDirectory(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        try
        {
            string path = Environment.ExpandEnvironmentVariables(value.Trim().Trim('"'));
            if (!Path.IsPathFullyQualified(path))
            {
                return null;
            }
            path = Path.GetFullPath(path);
            if (Path.GetExtension(path).Equals(".exe", StringComparison.OrdinalIgnoreCase))
            {
                path = Path.GetDirectoryName(path)!;
            }
            return Path.TrimEndingDirectorySeparator(path);
        }
        catch
        {
            return null;
        }
    }

    public static string? UninstallYear(string? displayName, IReadOnlyDictionary<string, string> versions)
    {
        var match = Regex.Match(
            displayName ?? "",
            "^(?:Autodesk\\s+)?3ds\\s+Max\\s+(?<year>\\d{4})(?:\\s*\\((?:64-bit|64 bit|x64)\\))?$",
            RegexOptions.IgnoreCase);
        string year = match.Groups["year"].Value;
        if (!match.Success || !versions.ContainsKey(year))
        {
            return null;
        }
        return year;
    }

    private static int? ReadExecutableMajor(string executable)
    {
        if (!File.Exists(executable))
        {
            return null;
        }
        var info = System.Diagnostics.FileVersionInfo.GetVersionInfo(executable);
        return info.FileMajorPart > 0 ? info.FileMajorPart : null;
    }

    private static IEnumerable<MaxPathCandidate> ReadCandidates(IReadOnlyDictionary<string, string> versions)
    {
        var list = new List<MaxPathCandidate>();
        RegistryHive[] hives = { RegistryHive.LocalMachine, RegistryHive.CurrentUser };
        foreach (RegistryHive hive in hives)
        {
            foreach (RegistryView view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                try
                {
                    using RegistryKey key = RegistryKey.OpenBaseKey(hive, view);
                    foreach (KeyValuePair<string, string> version in versions)
                    {
                        try
                        {
                            using RegistryKey? sub = key.OpenSubKey("SOFTWARE\\Autodesk\\3dsMax\\" + version.Value);
                            foreach (string name in new[] { "InstallDir", "InstallLocation", "InstallPath" })
                            {
                                list.Add(new MaxPathCandidate(version.Key, sub?.GetValue(name) as string, $"{hive}/{view}/Autodesk/{name}"));
                            }
                        }
                        catch
                        {
                        }
                    }
                    try
                    {
                        using RegistryKey? uninstall = key.OpenSubKey("SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall");
                        foreach (string name in uninstall?.GetSubKeyNames() ?? Array.Empty<string>())
                        {
                            try
                            {
                                using RegistryKey? item = uninstall!.OpenSubKey(name);
                                string? year = UninstallYear(item?.GetValue("DisplayName") as string, versions);
                                if (year != null)
                                {
                                    string? loc = item!.GetValue("InstallLocation") as string;
                                    list.Add(new MaxPathCandidate(year, loc, $"{hive}/{view}/Uninstall"));
                                    if (NormalizeDirectory(loc) is string norm)
                                    {
                                        list.Add(new MaxPathCandidate(year, Path.Combine(norm, "3ds Max " + year), $"{hive}/{view}/Uninstall/child"));
                                    }
                                }
                            }
                            catch
                            {
                            }
                        }
                    }
                    catch
                    {
                    }
                }
                catch
                {
                }
            }
        }
        // 常用目录（各盘 Program Files）
        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            if (drive.DriveType != DriveType.Fixed || !drive.IsReady)
            {
                continue;
            }
            foreach (string year in versions.Keys)
            {
                foreach (string programFiles in new[] { "Program Files", "Program Files (x86)" })
                {
                    list.Add(new MaxPathCandidate(year, Path.Combine(drive.RootDirectory.FullName, programFiles, "Autodesk", "3ds Max " + year), "常用安装目录"));
                }
            }
        }
        return list;
    }
}
