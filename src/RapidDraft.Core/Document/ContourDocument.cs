using System.Text.Json.Serialization;

namespace RapidDraft.Core.Document;

public sealed class ContourDocument
{
    [JsonPropertyName("source")]
    public string Source { get; set; } = "3ds Max";

    [JsonPropertyName("scenePath")]
    public string ScenePath { get; set; } = "";

    [JsonPropertyName("unit")]
    public string Unit { get; set; } = "mm";

    [JsonPropertyName("colorPlanEnabled")]
    public bool ColorPlanEnabled { get; set; }

    [JsonPropertyName("colorPlanAssets")]
    public List<ColorPlanAsset> ColorPlanAssets { get; set; } = new List<ColorPlanAsset>();

    [JsonPropertyName("drawingObjects")]
    public List<DrawingObjectInfo> DrawingObjects { get; set; } = new List<DrawingObjectInfo>();

    [JsonPropertyName("spaceBoxes")]
    public List<SpaceBoxInfo> SpaceBoxes { get; set; } = new List<SpaceBoxInfo>();

    [JsonPropertyName("polylines")]
    public List<ContourPolyline> Polylines { get; set; } = new List<ContourPolyline>();
}
