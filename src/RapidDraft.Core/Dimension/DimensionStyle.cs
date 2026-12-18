namespace RapidDraft.Core.Dimension;

/// <summary>标注样式（对应 dimension-style.json，PascalCase 字段名与原版一致）。</summary>
public sealed class DimensionStyle
{
    /// <summary>0=实心箭头，1=圆点，2=建筑斜线。</summary>
    public int ArrowType { get; set; }

    public float ExtensionBeyond { get; set; } = 70f;

    public float OriginOffset { get; set; } = 70f;

    public bool ShowUnit { get; set; } = true;
    public string DisplayUnit { get; set; } = "mm";
    public int Precision { get; set; }
    public float ArrowSize { get; set; } // zero uses automatic size
    public float TextGapFactor { get; set; } = 0.8f;

    public DimensionStyle Copy() => (DimensionStyle)MemberwiseClone();

    public bool IsValid() => ArrowType is >=0 and <=2 && Precision is >=0 and <=6 && DisplayUnit is "mm" or "cm" or "m" &&
        IsValidTextSize(DefaultTextSize) && float.IsFinite(ExtensionBeyond) && ExtensionBeyond>=0 &&
        float.IsFinite(OriginOffset) && OriginOffset>=0 && float.IsFinite(ArrowSize) && ArrowSize>=0 &&
        float.IsFinite(TextGapFactor) && TextGapFactor>=0.65f && TextGapFactor<=10f;

    /// <summary>Default model-space text height for newly created dimensions (mm).</summary>
    public float DefaultTextSize { get; set; } = 140f;

    /// <summary>Automatically avoid label collisions when creating or editing dimensions.</summary>
    public bool AvoidTextOverlap { get; set; } = true;

    public static bool IsValidTextSize(float size) => float.IsFinite(size) && size >= 1f && size <= 100000f;
}
