using System.Text.Json.Serialization;

namespace RapidDraft.Core.Document;

public sealed class SpaceBoxInfo
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("min")]
    public float[] Min { get; set; } = Array.Empty<float>();

    [JsonPropertyName("max")]
    public float[] Max { get; set; } = Array.Empty<float>();

    [JsonPropertyName("distances")]
    public float[] Distances { get; set; } = Array.Empty<float>();

    [JsonPropertyName("unfoldWalls")]
    public bool UnfoldWalls { get; set; } = true;
}
