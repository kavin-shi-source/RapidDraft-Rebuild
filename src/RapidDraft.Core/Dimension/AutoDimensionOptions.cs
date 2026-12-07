using System.Drawing;

namespace RapidDraft.Core.Dimension;

/// <summary>自动标注链选项（对齐原版 AutomaticDimensionChainOptions）。</summary>
public sealed class AutoDimensionOptions
{
    /// <summary>生成顶部水平标注链。</summary>
    public bool Horizontal { get; set; } = true;

    /// <summary>生成右侧垂直标注链。</summary>
    public bool Vertical { get; set; } = true;

    /// <summary>首行尺寸线距对象包围盒的距离。</summary>
    public float Offset { get; set; } = 500f;

    /// <summary>行间距（整体尺寸在每对象尺寸外一行）。</summary>
    public float RowSpacing { get; set; } = 400f;

    public float TextSize { get; set; } = 140f;

    public bool IncludeOverall { get; set; } = true;

    public bool IncludeIndividual { get; set; } = true;

    /// <summary>Inclusive component-length filter in model millimetres; overall dimensions are independent.</summary>
    public float MinimumSize { get; set; } = 0f;
    public float? MaximumSize { get; set; }

    /// <summary>Suppress identical projected intervals and separate overlapping individual labels.</summary>
    public bool Compact { get; set; }
}
