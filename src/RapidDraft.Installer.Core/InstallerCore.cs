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
        var plan = new CopyPlan();
        var files = plan.AddPayload(maxRoot, localAppData, year, payloadDir, null);
        using var batch = new CopyBatch();
        plan.Apply(batch);
        batch.Commit();
        return files;
    }

    private sealed class CopyPlan
    {
        private readonly Dictionary<string, (string Source, string? Expected)> _entries =
            new(StringComparer.OrdinalIgnoreCase);

        public List<string> AddPayload(string maxRoot, string profile, string year, string payload,
            InstalledVersionRecord? record)
        {
            var installed = new List<string>();
            foreach (var (key, roots) in InstallationPaths.CreateRoots(maxRoot, profile, year))
            {
                string source = Path.Combine(payload, key);
                if (!Directory.Exists(source)) continue;
                foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
                foreach (string root in roots)
                {
                    string target = Path.GetFullPath(Path.Combine(root, Path.GetRelativePath(source, file)));
                    if (!InstallationPaths.IsManagedPath(target, maxRoot, profile, year))
                        throw new InvalidDataException("文件不在可管理的安装范围内：" + target);
                    string? expected = null;
                    if (record != null && record.Files.Contains(target, StringComparer.OrdinalIgnoreCase))
                        record.Sha256.TryGetValue(target, out expected);
                    Add(file, target, expected);
                    installed.Add(target);
                }
            }
            if (installed.Count == 0) throw new InvalidDataException("没有可安装的文件。");
            return installed;
        }

        public void Add(string source, string target, string? expected)
        {
            if (_entries.TryGetValue(target, out var other) &&
                (!string.Equals(source, other.Source, StringComparison.OrdinalIgnoreCase) ||
                 !string.Equals(expected, other.Expected, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("多个安装记录指向同一目标：" + target);
            _entries[target] = (source, expected);
        }

        public void Apply(CopyBatch batch)
        {
            var conflicts = new List<string>();
            foreach (var (target, entry) in _entries)
            {
                for (string? part = target; part != null; part = Path.GetDirectoryName(part))
                    if ((File.Exists(part) || Directory.Exists(part)) &&
                        File.GetAttributes(part).HasFlag(FileAttributes.ReparsePoint))
                        throw new IOException("安装目标包含链接：" + part);
                if (Directory.Exists(target) || File.Exists(target) &&
                    (entry.Expected == null || !Hash(target).Equals(entry.Expected, StringComparison.OrdinalIgnoreCase)))
                    conflicts.Add(target);
            }
            if (conflicts.Count != 0)
                throw new IOException("以下文件已修改或无法确认归属，尚未写入任何文件。请先备份并移出冲突文件：" +
                    Environment.NewLine + string.Join(Environment.NewLine, conflicts));
            foreach (var (target, entry) in _entries) batch.Copy(entry.Source, target, entry.Expected);
        }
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
        var plan = new CopyPlan();
        var updates = new List<(InstalledVersionRecord Record, List<string> Files)>();
        var previousScripts = manifest.Installations.SelectMany(r => r.Sha256)
            .Where(pair => Path.GetFileName(pair.Key).Equals("Uninstall.ps1", StringComparison.OrdinalIgnoreCase))
            .Select(pair => pair.Value).ToList();
        foreach (var prior in manifest.Installations) InstallationPaths.CheckProfile(prior, localAppData);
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
            record.Sha256 = new Dictionary<string,string>(record.Sha256, StringComparer.OrdinalIgnoreCase);
            record.ProfileRoot = Path.GetFullPath(localAppData);
            var files = plan.AddPayload(root, localAppData, target.Year, payload, record);
            updates.Add((record, files));
            count += files.Count;
        }
        if (count == 0) throw new InvalidOperationException("没有安装目标。");
        string source = Path.Combine(payload, "Scripts/RapidDraft/Uninstall.ps1");
        string global = Path.Combine(ManifestStore.ProductDataDirectory, "RapidDraft.Uninstall.ps1");
        string? expected = manifest.UninstallerSha256;
        if (expected == null && File.Exists(global))
        {
            // Pre-upgrade installers deployed two identical copies of the removal script.
            string actual = Hash(global);
            if (previousScripts.Contains(actual, StringComparer.OrdinalIgnoreCase) || Hash(source) == actual)
                expected = actual;
        }
        plan.Add(source, global, expected);
        using var batch = new CopyBatch();
        plan.Apply(batch);
        foreach (var (record, files) in updates)
        {
            foreach (var file in files) record.Sha256[file] = Hash(file);
            record.Files = record.Files.Union(files, StringComparer.OrdinalIgnoreCase).ToList();
        }
        manifest.UninstallerSha256 = Hash(global);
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

        public void Copy(string source, string target, string? expected)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            string stage = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            string? backup = null;
            try
            {
                File.Copy(source, stage);
                if (File.Exists(target))
                {
                    if (expected == null || !Hash(target).Equals(expected, StringComparison.OrdinalIgnoreCase))
                        throw new IOException("安装期间目标文件发生变化：" + target);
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
