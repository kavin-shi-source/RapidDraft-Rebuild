using System.Drawing;

namespace RapidDraft.Core.Hatch;

/// <summary>用户在画布上创建的一块填充：一个闭合区域 + 图案 + 比例/旋转/原点。</summary>
public sealed class HatchItem
{
    public string Id { get; set; } = "";

    public List<PointF> Region { get; set; } = new List<PointF>();
    public List<List<PointF>> Holes { get; set; } = new();
    public bool IsSolid => string.Equals(Pattern.Name,"Solid",StringComparison.OrdinalIgnoreCase);
    public bool Contains(PointF p)=>RapidDraft.Core.Geometry.Polygon.Contains(Region,p)&&!Holes.Any(h=>RapidDraft.Core.Geometry.Polygon.Contains(h,p));

    public PatPattern Pattern { get; set; } = PatHatchPatterns.Cross(100f);

    public float Scale { get; set; } = 1f;

    public float Rotation { get; set; }

    public PointF Origin { get; set; }

    public List<HatchSegment> Segments(float defaultScale)
    {
        float s = Scale > 0f ? Scale : defaultScale;
        return HatchFill.Generate(Pattern, Region, s, Rotation, Origin,Holes);
    }

    public HatchItem Clone() => new HatchItem
    {
        Id = Id,
        Region = new List<PointF>(Region),
        Holes=Holes.Select(h=>new List<PointF>(h)).ToList(),
        Pattern = Pattern.Clone(),
        Scale = Scale,
        Rotation = Rotation,
        Origin = Origin
    };

    public void Translate(float dx, float dy)
    {
        for (int i = 0; i < Region.Count; i++)
        {
            Region[i] = new PointF(Region[i].X + dx, Region[i].Y + dy);
        }
        foreach(var hole in Holes)for(int i=0;i<hole.Count;i++)hole[i]=new PointF(hole[i].X+dx,hole[i].Y+dy);
        Origin = new PointF(Origin.X + dx, Origin.Y + dy);
    }
}
