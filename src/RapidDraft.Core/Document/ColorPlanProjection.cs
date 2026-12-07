using System.Text.Json.Serialization;

namespace RapidDraft.Core.Document;

public sealed class ColorPlanProjection
{
    [JsonPropertyName("view")]
    public string View { get; set; } = "";

    [JsonPropertyName("right")]
    public float[] Right { get; set; } = new float[3] { 1f, 0f, 0f };

    [JsonPropertyName("up")]
    public float[] Up { get; set; } = new float[3] { 0f, 0f, 1f };

    [JsonPropertyName("direction")]
    public float[] Direction { get; set; } = new float[3] { 0f, 1f, 0f };

    [JsonPropertyName("eye")]
    public float[] Eye { get; set; } = new float[3];

    [JsonPropertyName("focal")]
    public float Focal { get; set; }

    [JsonPropertyName("perspective")]
    public bool Perspective { get; set; }
}
