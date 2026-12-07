using System.Text.Json.Serialization;

namespace RapidDraft.Core.Document;

public sealed class ProjectionDimensionInfo
{
    [JsonPropertyName("objectId")]
    public string ObjectId { get; set; } = "";

    [JsonPropertyName("groupId")]
    public string GroupId { get; set; } = "";

    [JsonPropertyName("view")]
    public string View { get; set; } = "";

    [JsonPropertyName("center")]
    public float[] Center { get; set; } = Array.Empty<float>();

    [JsonPropertyName("axes")]
    public List<ProjectionDimensionAxis> Axes { get; set; } = new List<ProjectionDimensionAxis>();
}
