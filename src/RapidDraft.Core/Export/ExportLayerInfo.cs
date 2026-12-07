namespace RapidDraft.Core.Export;

/// <summary>导出图层定义（对应 export-layers.json）。</summary>
public sealed class ExportLayerInfo
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    /// <summary>线宽（毫米）。</summary>
    public float WidthScale { get; set; } = 0.2f;

    public bool Dashed { get; set; }

    /// <summary>淡显百分比（0~100）。</summary>
    public float Fade { get; set; } = 100f;
}
