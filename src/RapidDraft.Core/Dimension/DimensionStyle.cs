namespace RapidDraft.Core.Dimension;

/// <summary>标注样式（对应 dimension-style.json，PascalCase 字段名与原版一致）。</summary>
public sealed class DimensionStyle
{
    /// <summary>0=实心箭头，1=圆点，2=建筑斜线。</summary>
    public int ArrowType { get; set; }

    public float ExtensionBeyond { get; set; } = 70f;

    public float OriginOffset { get; set; } = 70f;

    public bool ShowUnit { get; set; } = true;

    /// <summary>Default model-space text height for newly created dimensions (mm).</summary>
    public float DefaultTextSize { get; set; } = 140f;

    public static bool IsValidTextSize(float size) => float.IsFinite(size) && size >= 1f && size <= 100000f;
}
