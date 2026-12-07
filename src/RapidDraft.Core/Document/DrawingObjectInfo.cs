using System.Text.Json.Serialization;

namespace RapidDraft.Core.Document;

public sealed class DrawingObjectInfo
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("views")]
    public List<string> Views { get; set; } = new List<string>();

    [JsonPropertyName("autoDimension")]
    public bool AutoDimension { get; set; }

    [JsonPropertyName("autoFrame")]
    public bool AutoFrame { get; set; }

    [JsonPropertyName("frameProjectName")]
    public string FrameProjectName { get; set; } = "";

    [JsonPropertyName("projectionDimensions")]
    public List<ProjectionDimensionInfo> ProjectionDimensions { get; set; } = new List<ProjectionDimensionInfo>();
}
