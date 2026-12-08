using System.Text.Json;

namespace RapidDraft.Core.Serialization;

public static class ProjectSerializer
{
    public static readonly JsonSerializerOptions Options = new JsonSerializerOptions
    {
        WriteIndented = true,
        Converters = { new PointFConverter(), new RectangleFConverter() }
    };

    public static string Serialize(ProjectFile file) => JsonSerializer.Serialize(file, Options);

    /// <summary>Serialize before writing and publish atomically beside the destination.</summary>
    public static void Save(string path, ProjectFile file)
    {
        string json = Serialize(file);
        string target = Path.GetFullPath(path);
        string stage = Path.Combine(Path.GetDirectoryName(target)!, ".3AD-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var stream = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                using (var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false), 4096, leaveOpen: true))
                    writer.Write(json);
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
