using System.Text.Json.Serialization;

namespace RapidDraft.Core.Document;

public sealed class ColorPlanAsset
{
    [JsonPropertyName("surfaceVersion")]
    public int SurfaceVersion { get; set; }

    [JsonPropertyName("vertices")]
    public List<float[]> Vertices { get; set; } = new List<float[]>();

    [JsonPropertyName("faceNormals")]
    public List<float[]> FaceNormals { get; set; } = new List<float[]>();

    [JsonPropertyName("triangles")]
    public List<float[]> Triangles { get; set; } = new List<float[]>();

    [JsonPropertyName("materials")]
    public List<ColorPlanSurfaceMaterial> Materials { get; set; } = new List<ColorPlanSurfaceMaterial>();

    [JsonPropertyName("projections")]
    public List<ColorPlanProjection> Projections { get; set; } = new List<ColorPlanProjection>();

    [JsonPropertyName("objectId")]
    public string ObjectId { get; set; } = "";

    [JsonPropertyName("groupId")]
    public string GroupId { get; set; } = "";

    [JsonPropertyName("texturePath")]
    public string TexturePath { get; set; } = "";

    [JsonPropertyName("color")]
    public float[] Color { get; set; } = new float[4] { 180f, 180f, 180f, 255f };
}
