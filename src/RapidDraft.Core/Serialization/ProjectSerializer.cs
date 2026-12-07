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

    public static ProjectFile Deserialize(string json) =>
        JsonSerializer.Deserialize<ProjectFile>(json, Options)
        ?? throw new InvalidDataException("工程文件内容为空。");
}
