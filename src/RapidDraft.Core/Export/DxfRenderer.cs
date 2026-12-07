using System.Drawing;
using System.Globalization;
using System.Text;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Hatch;
using RapidDraft.Core.Rendering;

namespace RapidDraft.Core.Export;

/// <summary>本地 DXF 渲染器（R2010 / AC1024）：LWPOLYLINE + LINE + SOLID + TEXT 实体，单图层 "0"，Y 轴向上（CAD 原生方向）。</summary>
public static class DxfRenderer
{
    private static string F(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);

    public static string Render(ExportSceneDto dto)
    {
        var sb = new StringBuilder();
        sb.Append("0\nSECTION\n2\nHEADER\n9\n$ACADVER\n1\nAC1024\n0\nENDSEC\n");
        sb.Append("0\nSECTION\n2\nTABLES\n0\nTABLE\n2\nLAYER\n70\n1\n");
        sb.Append("0\nLAYER\n2\n0\n70\n0\n62\n7\n6\nCONTINUOUS\n");
        sb.Append("0\nENDTAB\n0\nENDSEC\n");
        sb.Append("0\nSECTION\n2\nENTITIES\n");

        foreach (ColorPlanTriangle t in dto.ColorPlans)
        {
            AppendSolidEntity(sb, new List<PointF> { t.P1, t.P2, t.P3 });
        }

        foreach (ExportPolylineDto p in dto.Polylines)
        {
            sb.Append("0\nLWPOLYLINE\n8\n0\n");
            sb.Append("90\n").Append(p.Points.Count).Append('\n');
            sb.Append("70\n").Append(p.Closed ? 1 : 0).Append('\n');
            sb.Append("43\n").Append(F(p.Width)).Append('\n');
            foreach (PointF pt in p.Points)
            {
                sb.Append("10\n").Append(F(pt.X)).Append("\n20\n").Append(F(pt.Y)).Append('\n');
            }
        }

        foreach (DimensionGeometry d in dto.Dimensions)
        {
            foreach ((PointF a, PointF b) in d.Lines)
            {
                AppendLineEntity(sb, a, b);
            }
            foreach (List<PointF> arc in d.Arcs)
            {
                AppendPolylineEntity(sb, arc);
            }
            foreach (List<PointF> poly in d.Arrows)
            {
                AppendSolidEntity(sb, poly);
            }
            foreach ((PointF pos, float rot, string text) in d.Texts)
            {
                AppendTextEntity(sb, pos, d.TextSize, text, rot * 180f / MathF.PI);
            }
        }

        foreach (TextItem t in dto.Texts)
        {
            AppendTextEntity(sb, t.Position, t.Size, t.Value, t.Rotation * 180f / MathF.PI);
        }

        foreach (LeaderItem l in dto.Leaders)
        {
            List<PointF> pts = l.EffectivePoints;
            AppendPolylineEntity(sb, pts);
            AppendSolidEntity(sb, DimensionGeometry.FilledArrow(pts[0], LeaderGeometry.ArrowDirection(l), LeaderGeometry.ArrowSize(l)));
            AppendTextEntity(sb, pts[^1], l.TextSize, l.Text, 0f);
        }

        foreach (HatchItem h in dto.Hatches)
        {
            foreach (HatchSegment s in h.Segments(1f))
            {
                AppendLineEntity(sb, s.A, s.B);
            }
        }

        foreach (FrameItem f in dto.Frames)
        {
            AppendRectEntity(sb, f.Bounds, 0.5f);
            var tb = FrameGeometry.TitleBlock(f.Bounds);
            AppendRectEntity(sb, tb, 0.3f);
            AppendTextEntity(sb,
                new PointF(tb.Left + tb.Width / 2f, tb.Top + tb.Height / 2f),
                FrameGeometry.TitleTextSize(tb), f.Title, 0f);
        }

        foreach (DetailViewItem dv in dto.DetailViews)
        {
            AppendPolylineEntity(sb, dv.DestinationCircle());
            foreach (RenderPolyline rp in dv.Content)
            {
                AppendPolylineEntity(sb, rp.Points);
            }
        }

        sb.Append("0\nENDSEC\n0\nEOF\n");
        return sb.ToString();
    }

    private static void AppendRectEntity(StringBuilder sb, RectangleF rect, float width)
    {
        sb.Append("0\nLWPOLYLINE\n8\n0\n90\n4\n70\n1\n43\n").Append(F(width)).Append('\n');
        sb.Append("10\n").Append(F(rect.Left)).Append("\n20\n").Append(F(rect.Top)).Append('\n');
        sb.Append("10\n").Append(F(rect.Right)).Append("\n20\n").Append(F(rect.Top)).Append('\n');
        sb.Append("10\n").Append(F(rect.Right)).Append("\n20\n").Append(F(rect.Bottom)).Append('\n');
        sb.Append("10\n").Append(F(rect.Left)).Append("\n20\n").Append(F(rect.Bottom)).Append('\n');
    }

    private static void AppendPolylineEntity(StringBuilder sb, IReadOnlyList<PointF> pts)
    {
        if (pts.Count < 2)
        {
            return;
        }
        sb.Append("0\nLWPOLYLINE\n8\n0\n90\n").Append(pts.Count).Append("\n70\n0\n");
        foreach (PointF p in pts)
        {
            sb.Append("10\n").Append(F(p.X)).Append("\n20\n").Append(F(p.Y)).Append('\n');
        }
    }

    private static void AppendLineEntity(StringBuilder sb, PointF a, PointF b)
    {
        sb.Append("0\nLINE\n8\n0\n");
        sb.Append("10\n").Append(F(a.X)).Append("\n20\n").Append(F(a.Y)).Append('\n');
        sb.Append("11\n").Append(F(b.X)).Append("\n21\n").Append(F(b.Y)).Append('\n');
    }

    private static void AppendSolidEntity(StringBuilder sb, IReadOnlyList<PointF> pts)
    {
        // DXF SOLID：三角形用 3 个顶点，第 4 个顶点重复第 3 个。
        var a = pts[0];
        var b = pts[1];
        var c = pts[2];
        sb.Append("0\nSOLID\n8\n0\n");
        sb.Append("10\n").Append(F(a.X)).Append("\n20\n").Append(F(a.Y)).Append('\n');
        sb.Append("11\n").Append(F(b.X)).Append("\n21\n").Append(F(b.Y)).Append('\n');
        sb.Append("12\n").Append(F(c.X)).Append("\n22\n").Append(F(c.Y)).Append('\n');
        sb.Append("13\n").Append(F(c.X)).Append("\n23\n").Append(F(c.Y)).Append('\n');
    }

    private static void AppendTextEntity(StringBuilder sb, PointF pos, float height, string text, float rotationDeg)
    {
        sb.Append("0\nTEXT\n8\n0\n");
        sb.Append("10\n").Append(F(pos.X)).Append("\n20\n").Append(F(pos.Y)).Append('\n');
        sb.Append("40\n").Append(F(height)).Append('\n');
        sb.Append("1\n").Append(text).Append('\n');
        sb.Append("50\n").Append(F(rotationDeg)).Append('\n');
        sb.Append("72\n1\n73\n2\n");   // 水平居中 + 垂直居中
        sb.Append("11\n").Append(F(pos.X)).Append("\n21\n").Append(F(pos.Y)).Append('\n');
    }
}
