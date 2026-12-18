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
        using var batch = new CopyBatch();
        var files = CopyPayload(maxRoot, localAppData, year, payloadDir, batch);
        batch.Commit();
        return files;
    }

    private static IReadOnlyList<string> CopyPayload(
        string maxRoot, string localAppData, string year, string payloadDir, CopyBatch batch)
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
                    batch.Copy(file, dest);
                    installed.Add(dest);
                }
            }
        }
        if (installed.Count == 0) throw new InvalidDataException("没有可安装的文件。");
        return installed;
    }

    public static void ValidatePayload(string payload)
    {
        foreach (string file in new[]
        {
            "Scripts/RapidDraft/RapidDraft.App.exe", "Scripts/RapidDraft/RapidDraft.Main.ms",
            "Scripts/RapidDraft/RapidDraft.Bridge.dll", "Scripts/RapidDraft/Uninstall.ps1",
            "UserMacros/RapidDraft-RapidDraft.mcr", "UserIcons/Kavin3AD_16i.bmp",
            "UserIcons/Kavin3AD_16a.bmp", "UserIcons/Kavin3AD_24i.bmp", "UserIcons/Kavin3AD_24a.bmp"
        })
        {
            var info = new FileInfo(Path.Combine(payload, file));
            if (!info.Exists || info.Length == 0) throw new InvalidDataException("缺少安装文件：" + file);
        }
    }

    public static InstallManifest InstallSelected(IEnumerable<DetectedMaxInstallation> targets,
        string localAppData, string payload, out int count)
    {
        ValidatePayload(payload);
        var manifest = ManifestStore.Load() ?? new InstallManifest();
        manifest.Version = "3.3.7";
        manifest.InstalledAt = DateTimeOffset.Now;
        count = 0;
        using var batch = new CopyBatch();
        foreach (var target in targets)
        {
            string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(target.InstallDirectory));
            var record = manifest.Installations.FirstOrDefault(r => r.Year == target.Year &&
                string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(r.MaxRoot)), root, StringComparison.OrdinalIgnoreCase));
            if (record == null)
            {
                record = new InstalledVersionRecord { MaxRoot = root, Year = target.Year };
                manifest.Installations.Add(record);
            }
            var files = CopyPayload(root, localAppData, target.Year, payload, batch);
            foreach (var file in files) record.Sha256[file] = Hash(file);
            record.Files = record.Files.Union(files, StringComparer.OrdinalIgnoreCase).ToList();
            count += files.Count;
        }
        if (count == 0) throw new InvalidOperationException("没有安装目标。");
        batch.Copy(Path.Combine(payload, "Scripts/RapidDraft/Uninstall.ps1"),
            Path.Combine(ManifestStore.ProductDataDirectory, "RapidDraft.Uninstall.ps1"));
        ManifestStore.Save(manifest);
        batch.Commit();
        return manifest;
    }

    public static string Hash(string file)
    {
        using var input = File.OpenRead(file);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(input));
    }

    private sealed class CopyBatch : IDisposable
    {
        private readonly Stack<(string Target, string? Backup)> _changes = new();
        private bool _committed;

        public void Copy(string source, string target)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            string stage = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            string? backup = null;
            try
            {
                File.Copy(source, stage);
                if (File.Exists(target))
                {
                    backup = stage + ".bak";
                    File.Replace(stage, target, backup);
                }
                else File.Move(stage, target);
                _changes.Push((target, backup));
            }
            finally { File.Delete(stage); }
        }

        public void Commit() => _committed = true;

        public void Dispose()
        {
            var failures = new List<Exception>();
            foreach (var (target, backup) in _changes)
            {
                try
                {
                    if (_committed)
                    {
                        if (backup != null) File.Delete(backup);
                    }
                    else if (backup == null) File.Delete(target);
                    else File.Move(backup, target, true);
                }
                catch (Exception error)
                {
                    if (!_committed) failures.Add(error);
                    else System.Diagnostics.Trace.TraceWarning(error.Message);
                }
            }
            if (failures.Count > 0) throw new AggregateException("回滚未完成，请保留备份。", failures);
        }
    }
}
