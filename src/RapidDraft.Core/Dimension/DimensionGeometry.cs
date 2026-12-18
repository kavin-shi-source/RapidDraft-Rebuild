using System.Drawing;
using System.Globalization;
using RapidDraft.Core.Geometry;

namespace RapidDraft.Core.Dimension;

/// <summary>
/// 标注几何：计算测量值 + 文字 + 通用绘制原语（线/箭头/弧/文字），供画布与导出共用。
/// 支持 Aligned（线性）、Radius、Diameter、Angle、ArcLength 五类。
/// </summary>
public sealed class DimensionGeometry
{
    public float Value { get; private set; }
    public string Text { get; private set; } = "";
    public float TextSize { get; private set; }
    public float ArrowSize { get; private set; }

    // 通用绘制原语（渲染器统一消费）
    public List<(PointF A, PointF B)> Lines { get; private set; } = new();
    public List<List<PointF>> Arrows { get; } = new();
    public List<List<PointF>> Arcs { get; } = new();
    public List<(PointF Position, float Rotation, string Text)> Texts { get; private set; } = new();

    // Aligned 专用（保留，供历史调用/测试）
    public PointF Start { get; private set; }
    public PointF End { get; private set; }
    public PointF Ext1Start { get; private set; }
    public PointF Ext1End { get; private set; }
    public PointF Ext2Start { get; private set; }
    public PointF Ext2End { get; private set; }
    public PointF TextPosition { get; private set; }
    public float TextRotation { get; private set; }
    public PointF Dir { get; private set; }
    public PointF Normal { get; private set; }

    /// <summary>实心箭头多边形（tip 为尖端，dir 为「张开方向」：底边在 tip + dir*size，尖端指向 -dir）。</summary>
    public static List<PointF> FilledArrow(PointF tip, PointF dir, float size)
    {
        float w = size * 0.4f;
        var basePoint = new PointF(tip.X + dir.X * size, tip.Y + dir.Y * size);
        return new List<PointF>
        {
            tip,
            new PointF(basePoint.X - dir.Y * w, basePoint.Y + dir.X * w),
            new PointF(basePoint.X + dir.Y * w, basePoint.Y - dir.X * w)
        };
    }

    public static DimensionGeometry Compute(DimensionItem item, DimensionStyle style)
    {
        var geometry = item.Kind switch
        {
            "Radius" => Radial(item, style),
            "Diameter" => Diameter(item, style),
            "Angle" => Angular(item, style),
            "ArcLength" => ArcLength(item, style),
            "Horizontal" or "Vertical" or "Aligned" => Aligned(item, style),
            _ => throw new InvalidDataException("未知标注类型：" + item.Kind)
        };
        if (item.TextDisplacement is PointF offset && float.IsFinite(offset.X) && float.IsFinite(offset.Y))
            geometry.DisplaceText(item.Kind, offset);
        return geometry;
    }

    // Layout candidates share immutable arc and arrow data. Only label and connector lists change.
    internal DimensionGeometry Candidate(string kind, PointF? displacement)
    {
        if (displacement is not PointF offset || offset == PointF.Empty ||
            !float.IsFinite(offset.X) || !float.IsFinite(offset.Y)) return this;
        var copy = (DimensionGeometry)MemberwiseClone();
        copy.Lines = new(Lines);
        copy.Texts = new(Texts);
        copy.DisplaceText(kind, offset);
        return copy;
    }

    /// <summary>Relocate only the label and connect it to its original dimension.</summary>
    private void DisplaceText(string kind, PointF offset)
    {
        if (Texts.Count == 0 || (offset.X == 0 && offset.Y == 0)) return;
        PointF old = TextPosition;
        PointF anchor = kind is "Aligned" or "Horizontal" or "Vertical"
            ? new PointF((Start.X + End.X) / 2f, (Start.Y + End.Y) / 2f) : old;
        TextPosition = new PointF(old.X + offset.X, old.Y + offset.Y);
        var t = Texts[0];
        Texts[0] = (TextPosition, t.Rotation, t.Text);
        var box = DimensionCollisionLayout.LabelBounds(TextPosition, t.Rotation, t.Text, TextSize, 0f);
        if (!box.Contains(anchor))
        {
            float dx = anchor.X - TextPosition.X, dy = anchor.Y - TextPosition.Y;
            float tx = Math.Abs(dx) > 1e-6f ? box.Width / (2f * Math.Abs(dx)) : float.PositiveInfinity;
            float ty = Math.Abs(dy) > 1e-6f ? box.Height / (2f * Math.Abs(dy)) : float.PositiveInfinity;
            float k = Math.Min(tx, ty);
            if (k < 1f) Lines.Add((anchor, new PointF(TextPosition.X + dx * k, TextPosition.Y + dy * k)));
        }
    }

    // ---------- 线性（对齐）标注 ----------

    private static DimensionGeometry Aligned(DimensionItem item, DimensionStyle style)
    {
        var g = new DimensionGeometry();
        float dx = item.Second.X - item.First.X;
        float dy = item.Second.Y - item.First.Y;
        if (item.Kind == "Horizontal") dy = 0;
        if (item.Kind == "Vertical") dx = 0;
        float len = MathF.Sqrt(dx * dx + dy * dy);

        g.Dir = len > 1e-6f ? new PointF(dx / len, dy / len) : new PointF(1f, 0f);
        g.Normal = new PointF(-g.Dir.Y, g.Dir.X);
        g.Value = len;

        float offset = (item.LinePosition.X - item.First.X) * g.Normal.X
                     + (item.LinePosition.Y - item.First.Y) * g.Normal.Y;
        float secondOffset = (item.LinePosition.X - item.Second.X) * g.Normal.X
                           + (item.LinePosition.Y - item.Second.Y) * g.Normal.Y;
        float sign = offset >= 0f ? 1f : -1f;
        float secondSign = secondOffset >= 0f ? 1f : -1f;

        g.Start = new PointF(item.First.X + g.Normal.X * offset, item.First.Y + g.Normal.Y * offset);
        g.End = new PointF(item.Second.X + g.Normal.X * secondOffset, item.Second.Y + g.Normal.Y * secondOffset);

        float origin = sign * style.OriginOffset;
        float beyond = sign * style.ExtensionBeyond;
        g.Ext1Start = new PointF(item.First.X + g.Normal.X * origin, item.First.Y + g.Normal.Y * origin);
        g.Ext1End = new PointF(g.Start.X + g.Normal.X * beyond, g.Start.Y + g.Normal.Y * beyond);
        float secondOrigin = secondSign * style.OriginOffset;
        float secondBeyond = secondSign * style.ExtensionBeyond;
        g.Ext2Start = new PointF(item.Second.X + g.Normal.X * secondOrigin, item.Second.Y + g.Normal.Y * secondOrigin);
        g.Ext2End = new PointF(g.End.X + g.Normal.X * secondBeyond, g.End.Y + g.Normal.Y * secondBeyond);

        float midX = (g.Start.X + g.End.X) / 2f;
        float midY = (g.Start.Y + g.End.Y) / 2f;
        g.TextSize = item.TextSize;
        // TextPosition is the center in every renderer. Reserve half a text height
        // plus clearance; for short spans also clear the extension-line ends.
        float textOffset = g.TextSize * Math.Clamp(style.TextGapFactor,0.65f,10f);
        g.Text = ResolveText(item, FormatLength(g.Value,style));
        float estimatedWidth = g.Text.Length * g.TextSize;
        if (len < estimatedWidth + 2f * g.TextSize)
            textOffset += Math.Max(0f, style.ExtensionBeyond);
        g.TextPosition = new PointF(midX + g.Normal.X * sign * textOffset, midY + g.Normal.Y * sign * textOffset);
        g.TextRotation = NormalizeTextAngle(MathF.Atan2(g.Dir.Y, g.Dir.X));
        g.ArrowSize = Math.Min(ArrowSizeFor(item,style), len * 0.45f);

        g.Lines.Add((g.Ext1Start, g.Ext1End));
        g.Lines.Add((g.Ext2Start, g.Ext2End));
        // 尺寸线两端各退一个箭头长（对齐原版 DimensionLineStart）
        float arrowLen = style.ArrowType == 0 ? g.ArrowSize : 0f;
        var lineStart = new PointF(g.Start.X + g.Dir.X * arrowLen, g.Start.Y + g.Dir.Y * arrowLen);
        var lineEnd = new PointF(g.End.X - g.Dir.X * arrowLen, g.End.Y - g.Dir.Y * arrowLen);
        g.Lines.Add((lineStart, lineEnd));
        AddMarker(g,g.Start,g.Dir,g.ArrowSize,style);
        AddMarker(g,g.End,new PointF(-g.Dir.X,-g.Dir.Y),g.ArrowSize,style);
        g.Texts.Add((g.TextPosition, g.TextRotation, g.Text));
        return g;
    }

    // ---------- 半径标注：First=圆心, Second=弧上点 ----------

    private static DimensionGeometry Radial(DimensionItem item, DimensionStyle style)
    {
        var g = new DimensionGeometry();
        g.TextSize = item.TextSize;
        g.ArrowSize = ArrowSizeFor(item,style);
        float r = Circle3.Distance(item.First, item.Second);
        g.Value = r;
        g.Text = ResolveText(item,"R"+FormatLength(r,style));

        PointF dir = Normalize(new PointF(item.Second.X - item.First.X, item.Second.Y - item.First.Y));

        // 圆心十字（±35*scale，对齐原版）
        float cross = g.TextSize * 0.25f;
        g.Lines.Add((new PointF(item.First.X - cross, item.First.Y), new PointF(item.First.X + cross, item.First.Y)));
        g.Lines.Add((new PointF(item.First.X, item.First.Y - cross), new PointF(item.First.X, item.First.Y + cross)));

        g.Lines.Add((item.First, item.Second));
        AddMarker(g,item.Second,new PointF(-dir.X,-dir.Y),g.ArrowSize,style);

        var textPoint = new PointF(item.Second.X + dir.X * g.TextSize * 0.4f, item.Second.Y + dir.Y * g.TextSize * 0.4f);
        g.TextPosition = textPoint;
        g.TextRotation = NormalizeTextAngle(MathF.Atan2(dir.Y, dir.X));
        g.Texts.Add((textPoint, g.TextRotation, g.Text));
        return g;
    }

    // ---------- 直径标注：First=圆心, Second=弧上点 ----------

    private static DimensionGeometry Diameter(DimensionItem item, DimensionStyle style)
    {
        var g = new DimensionGeometry();
        g.TextSize = item.TextSize;
        g.ArrowSize = ArrowSizeFor(item,style);
        float r = Circle3.Distance(item.First, item.Second);
        g.Value = 2f * r;
        g.Text = ResolveText(item,"⌀"+FormatLength(2f*r,style));

        PointF dir = Normalize(new PointF(item.Second.X - item.First.X, item.Second.Y - item.First.Y));
        var opposite = new PointF(item.First.X - dir.X * r, item.First.Y - dir.Y * r);

        // 圆心十字（±35*scale）
        float cross = g.TextSize * 0.25f;
        g.Lines.Add((new PointF(item.First.X - cross, item.First.Y), new PointF(item.First.X + cross, item.First.Y)));
        g.Lines.Add((new PointF(item.First.X, item.First.Y - cross), new PointF(item.First.X, item.First.Y + cross)));

        g.Lines.Add((opposite, item.Second));
        AddMarker(g,item.Second,new PointF(-dir.X,-dir.Y),g.ArrowSize,style);
        AddMarker(g,opposite,dir,g.ArrowSize,style);

        var textPoint = new PointF(item.Second.X + dir.X * g.TextSize * 0.4f, item.Second.Y + dir.Y * g.TextSize * 0.4f);
        g.TextPosition = textPoint;
        g.TextRotation = NormalizeTextAngle(MathF.Atan2(dir.Y, dir.X));
        g.Texts.Add((textPoint, g.TextRotation, g.Text));
        return g;
    }

    // ---------- 角度标注：First=顶点, Second=射线1端点, Third=射线2端点 ----------

    private static DimensionGeometry Angular(DimensionItem item, DimensionStyle style)
    {
        var g = new DimensionGeometry();
        g.TextSize = item.TextSize;
        g.ArrowSize = ArrowSizeFor(item,style);
        float rad = AngleMath.Between(item.First, item.Second, item.Third);
        float deg = AngleMath.ToDegrees(rad);
        g.Value = deg;
        g.Text = ResolveText(item, FormatNumber(deg,style)+"°");

        float radius = item.AngularPlacement is PointF placement
            ? Circle3.Distance(item.First, placement) : item.TextSize * 0.5f;
        radius = Math.Max(radius, 0.001f);
        float ext = radius + Math.Max(0, style.ExtensionBeyond);
        PointF d1 = Normalize(new PointF(item.Second.X - item.First.X, item.Second.Y - item.First.Y));
        PointF d2 = Normalize(new PointF(item.Third.X - item.First.X, item.Third.Y - item.First.Y));
        var e1 = new PointF(item.First.X + d1.X * ext, item.First.Y + d1.Y * ext);
        var e2 = new PointF(item.First.X + d2.X * ext, item.First.Y + d2.Y * ext);

        g.Lines.Add((item.First, e1));
        g.Lines.Add((item.First, e2));

        float a1 = MathF.Atan2(d1.Y, d1.X);
        float a2 = MathF.Atan2(d2.Y, d2.X);
        float diff = Circle3.Normalize(a2 - a1);
        bool ccw = diff <= MathF.PI;
        float sweep = ccw ? diff : MathF.Tau - diff;
        float signedSweep = ccw ? sweep : -sweep;
        var arc = Circle3.SampleArc(item.First, radius, a1, signedSweep, 48);
        g.Arcs.Add(arc);
        AddArcArrows(g,item.First,arc[0],arc[^1],signedSweep,radius,style);

        float midA = a1 + (ccw ? sweep / 2f : -sweep / 2f);
        var textPoint = new PointF(item.First.X + MathF.Cos(midA) * (radius + g.TextSize * 0.6f), item.First.Y + MathF.Sin(midA) * (radius + g.TextSize * 0.6f));
        g.TextPosition = textPoint;
        g.TextRotation = 0f;
        g.Texts.Add((textPoint, 0f, g.Text));
        return g;
    }

    // ---------- 弧长标注：First=起点, Second=中点, Third=终点 ----------

    private static DimensionGeometry ArcLength(DimensionItem item, DimensionStyle style)
    {
        var g = new DimensionGeometry();
        g.TextSize = item.TextSize;
        g.ArrowSize = ArrowSizeFor(item,style);
        g.Text = item.UserText ?? "";
        g.Value = 0f;

        if (Circle3.TryFit(item.First, item.Second, item.Third, out PointF center, out float radius))
        {
            float a0 = MathF.Atan2(item.First.Y - center.Y, item.First.X - center.X);
            float a1 = MathF.Atan2(item.Second.Y - center.Y, item.Second.X - center.X);
            float a2 = MathF.Atan2(item.Third.Y - center.Y, item.Third.X - center.X);
            float sweep = Circle3.SweepThrough(a0, a2, a1);
            float len = radius * Math.Abs(sweep);
            g.Value = len;
            g.Text = ResolveText(item,"⌒"+FormatLength(len,style));

            g.Lines.Add((center, item.First));
            g.Lines.Add((center, item.Third));
            g.Arcs.Add(Circle3.SampleArc(center, radius, a0, sweep, 48));

            AddArcArrows(g,center,item.First,item.Third,sweep,radius,style);

            g.TextPosition = item.Second;
            g.TextRotation = 0f;
            g.Texts.Add((item.Second, 0f, g.Text));
        }
        return g;
    }

    private static void AddArcArrows(DimensionGeometry g, PointF center, PointF start, PointF end, float sweep, float radius, DimensionStyle style)
    {
        if (Math.Abs(sweep) <= 1e-6f) return;
        float sign = MathF.Sign(sweep);
        PointF a = Normalize(new PointF(start.X - center.X, start.Y - center.Y));
        PointF b = Normalize(new PointF(end.X - center.X, end.Y - center.Y));
        float size = Math.Min(g.ArrowSize, Math.Min(radius * 0.5f, radius * Math.Abs(sweep) * 0.4f));
        AddMarker(g,start,new PointF(-a.Y*sign,a.X*sign),size,style);
        AddMarker(g,end,new PointF(b.Y*sign,-b.X*sign),size,style);
    }

    private static float ArrowSizeFor(DimensionItem item,DimensionStyle style) =>
        style.ArrowSize>0 && float.IsFinite(style.ArrowSize) ? style.ArrowSize : item.TextSize*0.7f;

    private static string FormatNumber(float value,DimensionStyle style) =>
        value.ToString("F"+Math.Clamp(style.Precision,0,6),CultureInfo.InvariantCulture);

    private static string FormatLength(float mm,DimensionStyle style)
    {
        string unit=style.DisplayUnit is "cm" or "m" ? style.DisplayUnit : "mm";
        float factor=unit=="m"?1000f:unit=="cm"?10f:1f;
        return FormatNumber(mm/factor,style)+(style.ShowUnit?" "+unit:"");
    }

    private static void AddMarker(DimensionGeometry g,PointF tip,PointF dir,float size,DimensionStyle style)
    {
        if(size<=0)return;
        if(style.ArrowType==1)
        {
            // Triangulated disc: the existing CAD SOLID writer consumes triangles.
            float radius=size*0.35f;
            var ring=Circle3.SampleArc(tip,radius,0,MathF.Tau,16);
            for(int i=0;i<ring.Count-1;i++)g.Arrows.Add(new List<PointF>{tip,ring[i],ring[i+1]});
        }
        else if(style.ArrowType==2)
        {
            var tick=Normalize(new PointF(dir.X-dir.Y,dir.Y+dir.X));
            g.Lines.Add((new PointF(tip.X-tick.X*size/2,tip.Y-tick.Y*size/2),
                new PointF(tip.X+tick.X*size/2,tip.Y+tick.Y*size/2)));
        }
        else g.Arrows.Add(FilledArrow(tip,dir,size));
    }

    private static string ResolveText(DimensionItem item, string measured) =>
        string.IsNullOrWhiteSpace(item.UserText) ? measured : item.UserText.Replace("<>", measured, StringComparison.Ordinal);

    private static PointF Normalize(PointF v)
    {
        float len = MathF.Sqrt(v.X * v.X + v.Y * v.Y);
        return len > 1e-9f ? new PointF(v.X / len, v.Y / len) : new PointF(1f, 0f);
    }

    /// <summary>把文字角度归一化到 [-90°, 90°]（对齐原版 ManualDimensionTextAngle，避免斜向文字倒置）。</summary>
    private static float NormalizeTextAngle(float rad)
    {
        float deg = rad * 180f / MathF.PI;
        if (deg > 90f)
        {
            deg -= 180f;
        }
        else if (deg < -90f)
        {
            deg += 180f;
        }
        return deg * MathF.PI / 180f;
    }
}
