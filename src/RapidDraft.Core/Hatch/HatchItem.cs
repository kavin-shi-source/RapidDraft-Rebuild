using System.Drawing;

namespace RapidDraft.Core.Hatch;

/// <summary>用户在画布上创建的一块填充：一个闭合区域 + 图案 + 比例/旋转/原点。</summary>
public sealed class HatchItem
{
    public string Id { get; set; } = "";

    public List<PointF> Region { get; set; } = new List<PointF>();

    public PatPattern Pattern { get; set; } = PatHatchPatterns.Cross(100f);

    public float Scale { get; set; } = 1f;

    public float Rotation { get; set; }

    public PointF Origin { get; set; }

    public List<HatchSegment> Segments(float defaultScale)
    {
        float s = Scale > 0f ? Scale : defaultScale;
        return HatchFill.Generate(Pattern, Region, s, Rotation, Origin);
    }

    public HatchItem Clone() => new HatchItem
    {
        Id = Id,
        Region = new List<PointF>(Region),
        Pattern = Pattern.Clone(),
        Scale = Scale,
        Rotation = Rotation,
        Origin = Origin
    };
}
