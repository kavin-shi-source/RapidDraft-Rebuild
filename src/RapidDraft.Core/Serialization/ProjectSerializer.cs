using System.Text.Json;

namespace RapidDraft.Core.Serialization;

public static class ProjectSerializer
{
    public static readonly JsonSerializerOptions Options = new JsonSerializerOptions
    {
        WriteIndented = true,
        Converters = { new PointFConverter(), new RectangleFConverter() }
    };

    public static bool SamePath(string? a, string? b) => a != null && b != null &&
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

    public static bool ConflictsWithOpen(string? current, string? opening, string target) =>
        SamePath(target, opening) && !SamePath(current, opening);

    public static string Serialize(ProjectFile file) => JsonSerializer.Serialize(file, Options);

    public static (ProjectFile File, string Version) ReadVersion(string path)
    {
        using var stream = File.OpenRead(path);
        string version = Fingerprint(stream);
        stream.Position = 0;
        using var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks: true);
        return (Deserialize(reader.ReadToEnd()), version);
    }

    private static string Fingerprint(Stream stream) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));

    public static void Save(string path, ProjectFile file) => SaveVersion(path, file, null);

    /// <summary>Check the saved version immediately before publishing the staged drawing.</summary>
    public static string SaveVersion(string path, ProjectFile file, string? expectedVersion)
    {
        string target = Path.GetFullPath(path);
        string stage = Path.Combine(Path.GetDirectoryName(target)!, ".3AD-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            string version;
            using (var stream = new FileStream(stage, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                JsonSerializer.Serialize(stream, file, Options);
                stream.Flush(flushToDisk: true);
                stream.Position = 0;
                version = Fingerprint(stream);
            }
            if (expectedVersion != null)
            {
                if (!File.Exists(target)) throw new IOException("原文件已移动或删除，请用 Ctrl+Shift+S 另存为。");
                using var current = File.OpenRead(target);
                if (Fingerprint(current) != expectedVersion)
                    throw new IOException("磁盘上的工程已被其他窗口或程序更改。请用 Ctrl+Shift+S 另存为其他文件。");
            }
            if (expectedVersion != null || File.Exists(target)) File.Replace(stage, target, null);
            else File.Move(stage, target);
            return version;
        }
        finally
        {
            if (File.Exists(stage)) File.Delete(stage);
        }
    }

    public static ProjectFile Deserialize(string json) =>
        JsonSerializer.Deserialize<ProjectFile>(json, Options)
        ?? throw new InvalidDataException("工程文件内容为空。");
}
