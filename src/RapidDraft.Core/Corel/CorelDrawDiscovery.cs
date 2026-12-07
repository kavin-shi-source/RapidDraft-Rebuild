using System.Diagnostics;
using System.Globalization;
using Microsoft.Win32;

namespace RapidDraft.Core.Corel;

/// <summary>发现本机已安装的 CorelDRAW（扫 HKCR\CorelDRAW.Application.&lt;N&gt; → CLSID → LocalServer32）。</summary>
public static class CorelDrawDiscovery
{
    public static IReadOnlyList<CorelDrawInstallation> FindInstalled()
    {
        var dict = new Dictionary<string, CorelDrawInstallation>(StringComparer.OrdinalIgnoreCase);
        foreach (RegistryView view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            try
            {
                using RegistryKey root = RegistryKey.OpenBaseKey(RegistryHive.ClassesRoot, view);
                foreach (string name in root.GetSubKeyNames())
                {
                    const string prefix = "CorelDRAW.Application.";
                    if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                        || !int.TryParse(name.Substring(prefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out int version))
                    {
                        continue;
                    }
                    using RegistryKey? appKey = root.OpenSubKey(name);
                    using RegistryKey? clsid = appKey?.OpenSubKey("CLSID");
                    string? clsidValue = clsid?.GetValue(null) as string;
                    if (string.IsNullOrWhiteSpace(clsidValue))
                    {
                        continue;
                    }
                    using RegistryKey? server = root.OpenSubKey("CLSID\\" + clsidValue + "\\LocalServer32");
                    string exePath = ExtractExecutablePath(server?.GetValue(null) as string);
                    if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
                    {
                        continue;
                    }
                    FileVersionInfo info = FileVersionInfo.GetVersionInfo(exePath);
                    string displayName = string.IsNullOrWhiteSpace(info.FileDescription) ? $"CorelDRAW {version}" : info.FileDescription.Trim();
                    string productVersion = string.IsNullOrWhiteSpace(info.ProductVersion) ? version.ToString(CultureInfo.InvariantCulture) : info.ProductVersion.Trim();
                    dict[name] = new CorelDrawInstallation(name, version, displayName, productVersion, exePath);
                }
            }
            catch
            {
            }
        }
        return dict.Values
            .OrderByDescending(x => x.MajorVersion)
            .ThenBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>从 LocalServer32 命令行提取 exe 路径。</summary>
    public static string ExtractExecutablePath(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return "";
        }
        string text = Environment.ExpandEnvironmentVariables(commandLine.Trim());
        if (text.StartsWith('"'))
        {
            int end = text.IndexOf('"', 1);
            return end <= 1 ? "" : text.Substring(1, end - 1);
        }
        int exe = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return exe < 0 ? "" : text.Substring(0, exe + 4).Trim();
    }
}
