using System.Text.Json.Serialization;

namespace RapidDraft.Core.Document;

public sealed class ContourPolyline
{
    [JsonPropertyName("objectId")]
    public string ObjectId { get; set; } = "";

    [JsonPropertyName("groupId")]
    public string GroupId { get; set; } = "";

    [JsonPropertyName("view")]
    public string View { get; set; } = "顶视图";

    [JsonPropertyName("closed")]
    public bool Closed { get; set; }

    [JsonPropertyName("hiddenLine")]
    public bool HiddenLine { get; set; }

    [JsonPropertyName("sectionBoundary")]
    public bool SectionBoundary { get; set; }

    [JsonPropertyName("sectionClip")]
    public float[] SectionClip { get; set; } = Array.Empty<float>();

    [JsonPropertyName("points")]
    public List<float[]> Points { get; set; } = new List<float[]>();

    [JsonPropertyName("arcSpans")]
    public List<ContourArcSpan> ArcSpans { get; set; } = new List<ContourArcSpan>();
}
