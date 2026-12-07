using System.Text.Json.Serialization;

namespace RapidDraft.Core.Document;

public sealed class ProjectionDimensionAxis
{
    [JsonPropertyName("axis")]
    public string Axis { get; set; } = "";

    [JsonPropertyName("value")]
    public float Value { get; set; }

    [JsonPropertyName("a")]
    public float[] A { get; set; } = Array.Empty<float>();

    [JsonPropertyName("b")]
    public float[] B { get; set; } = Array.Empty<float>();
}
