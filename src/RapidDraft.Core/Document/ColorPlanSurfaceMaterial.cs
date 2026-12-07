using System.Text.Json.Serialization;

namespace RapidDraft.Core.Document;

public sealed class ColorPlanSurfaceMaterial
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("color")]
    public float[] Color { get; set; } = new float[4] { 180f, 180f, 180f, 255f };

    [JsonPropertyName("texturePath")]
    public string TexturePath { get; set; } = "";

    [JsonPropertyName("textureAmount")]
    public float TextureAmount { get; set; } = 1f;

    [JsonPropertyName("tileU")]
    public bool TileU { get; set; } = true;

    [JsonPropertyName("tileV")]
    public bool TileV { get; set; } = true;

    [JsonPropertyName("mirrorU")]
    public bool MirrorU { get; set; }

    [JsonPropertyName("mirrorV")]
    public bool MirrorV { get; set; }

    [JsonPropertyName("crop")]
    public float[] Crop { get; set; } = Array.Empty<float>();
}
