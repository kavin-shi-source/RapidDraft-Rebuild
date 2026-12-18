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

    /// <summary>Stream to a private staging file and publish atomically beside the destination.</summary>
    public static void Save(string path, ProjectFile file)
    {
        string target = Path.GetFullPath(path);
        string stage = Path.Combine(Path.GetDirectoryName(target)!, ".3AD-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var stream = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, file, Options);
                stream.Flush(flushToDisk: true);
            }
            if (File.Exists(target)) File.Replace(stage, target, null);
            else File.Move(stage, target);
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
