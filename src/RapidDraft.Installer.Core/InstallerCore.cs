namespace RapidDraft.Installer.Core;

/// <summary>安装逻辑：把 payload 目录按根映射复制到 3ds Max 安装。</summary>
public static class InstallerCore
{
    /// <summary>
    /// payloadDir 下按根键（Plugin/Scripts/Startup/UserMacros/UserIcons）组织子目录，
    /// 复制到对应目标。返回已安装文件绝对路径列表。
    /// </summary>
    public static IReadOnlyList<string> Install(
        string maxRoot, string localAppData, string year, string payloadDir)
    {
        var roots = InstallationPaths.CreateRoots(maxRoot, localAppData, year);
        var installed = new List<string>();

        foreach (KeyValuePair<string, IReadOnlyList<string>> kv in roots)
        {
            string sourceDir = Path.Combine(payloadDir, kv.Key);
            if (!Directory.Exists(sourceDir))
            {
                continue;
            }
            foreach (string targetRoot in kv.Value)
            {
                foreach (string file in Directory.EnumerateFiles(sourceDir, "*", SearchOption.AllDirectories))
                {
                    string rel = Path.GetRelativePath(sourceDir, file);
                    string dest = Path.Combine(targetRoot, rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    File.Copy(file, dest, overwrite: true);
                    installed.Add(dest);
                }
            }
        }
        return installed;
    }
}
