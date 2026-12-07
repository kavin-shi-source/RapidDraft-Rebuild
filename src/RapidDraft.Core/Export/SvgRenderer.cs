using System.Globalization;
using System.Text;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Hatch;

namespace RapidDraft.Core.Export;

/// <summary>本地 SVG 渲染器：模型 Y 轴向上 → SVG Y 轴向下（翻转），仅直线段（弧已折线化）。</summary>
public static class SvgRenderer
{
    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private static float Sx(System.Drawing.PointF p, float minX) => p.X - minX;
    private static float Sy(System.Drawing.PointF p, float maxY) => maxY - p.Y;

    public static string Render(ExportSceneDto dto)
    {
        var b = dto.Bounds;
        float minX = b.Left;
        float maxY = b.Bottom;

        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" ")
          .Append($"width=\"{F(b.Width)}mm\" height=\"{F(b.Height)}mm\" ")
          .Append($"viewBox=\"0 0 {F(b.Width)} {F(b.Height)}\">\n");
        sb.Append("  <g fill=\"none\" stroke=\"#000000\">\n");

        foreach (ExportPolylineDto p in dto.Polylines)
        {
            var d = new StringBuilder();
            for (int i = 0; i < p.Points.Count; i++)
            {
                d.Append(i == 0 ? "M " : "L ")
                 .Append(F(Sx(p.Points[i], minX))).Append(' ')
                 .Append(F(Sy(p.Points[i], maxY))).Append(' ');
            }
            if (p.Closed && p.Points.Count > 2)
            {
                d.Append('Z');
            }
            sb.Append("    <path d=\"").Append(d).Append("\" stroke-width=\"").Append(F(p.Width)).Append('"');
            if (p.Dashed)
            {
                sb.Append(" stroke-dasharray=\"").Append(F(p.Width * 2f)).Append(',').Append(F(p.Width * 1.5f)).Append('"');
            }
            sb.Append("/>\n");
        }

        sb.Append("  </g>\n");

        // 标注：延伸线、尺寸线、箭头、文字
        foreach (DimensionGeometry d in dto.Dimensions)
        {
            sb.Append("  <g fill=\"#000000\" stroke=\"#000000\">\n");
            sb.Append(Line(d.Ext1Start, d.Ext1End, minX, maxY));
            sb.Append(Line(d.Ext2Start, d.Ext2End, minX, maxY));
            sb.Append(Line(d.Start, d.End, minX, maxY));
            sb.Append(Polygon(DimensionGeometry.FilledArrow(d.Start, d.Dir, d.ArrowSize), minX, maxY));
            sb.Append(Polygon(DimensionGeometry.FilledArrow(d.End, Neg(d.Dir), d.ArrowSize), minX, maxY));
            sb.Append(Text(d.TextPosition, d.TextRotation, d.Text, d.TextSize, minX, maxY));
            sb.Append("  </g>\n");
        }

        // 文本
        foreach (TextItem t in dto.Texts)
        {
            sb.Append(Text(t.Position, t.Rotation, t.Value, t.Size, minX, maxY));
        }

        // 引线：线 + 箭头 + 文字
        foreach (LeaderItem l in dto.Leaders)
        {
            sb.Append("  <g fill=\"#000000\" stroke=\"#000000\">\n");
            sb.Append(Line(l.Start, l.End, minX, maxY));
            sb.Append(Polygon(DimensionGeometry.FilledArrow(l.Start, LeaderGeometry.ArrowDirection(l), LeaderGeometry.ArrowSize(l)), minX, maxY));
            sb.Append("  </g>\n");
            sb.Append(Text(l.End, 0f, l.Text, l.TextSize, minX, maxY));
        }

        // 填充：线族图案 → 线段（Solid 图案本阶段跳过）
        sb.Append("  <g fill=\"none\" stroke=\"#808080\">\n");
        foreach (HatchItem h in dto.Hatches)
        {
            foreach (HatchSegment s in h.Segments(1f))
            {
                sb.Append(Line(s.A, s.B, minX, maxY));
            }
        }
        sb.Append("  </g>\n");

        // 图框：外框 + 标题栏 + 标题文字
        foreach (FrameItem f in dto.Frames)
        {
            sb.Append($"  <rect x=\"{F(f.Bounds.Left - minX)}\" y=\"{F(maxY - f.Bounds.Bottom)}\" ")
              .Append($"width=\"{F(f.Bounds.Width)}\" height=\"{F(f.Bounds.Height)}\" fill=\"none\" stroke=\"#000000\" stroke-width=\"0.5\"/>\n");
            var tb = FrameGeometry.TitleBlock(f.Bounds);
            sb.Append($"  <rect x=\"{F(tb.Left - minX)}\" y=\"{F(maxY - tb.Bottom)}\" ")
              .Append($"width=\"{F(tb.Width)}\" height=\"{F(tb.Height)}\" fill=\"none\" stroke=\"#000000\" stroke-width=\"0.3\"/>\n");
            var center = new System.Drawing.PointF(tb.Left + tb.Width / 2f, tb.Top + tb.Height / 2f);
            sb.Append(Text(center, 0f, f.Title, FrameGeometry.TitleTextSize(tb), minX, maxY));
        }

        sb.Append("</svg>\n");
        return sb.ToString();
    }

    private static System.Drawing.PointF Neg(System.Drawing.PointF p) => new(-p.X, -p.Y);

    private static string Line(System.Drawing.PointF a, System.Drawing.PointF b, float minX, float maxY)
        => $"    <line x1=\"{F(Sx(a, minX))}\" y1=\"{F(Sy(a, maxY))}\" x2=\"{F(Sx(b, minX))}\" y2=\"{F(Sy(b, maxY))}\" stroke-width=\"0.05\"/>\n";

    private static string Polygon(IReadOnlyList<System.Drawing.PointF> pts, float minX, float maxY)
    {
        var sb = new StringBuilder("    <polygon points=\"");
        for (int i = 0; i < pts.Count; i++)
        {
            if (i > 0) sb.Append(' ');
            sb.Append(F(Sx(pts[i], minX))).Append(',').Append(F(Sy(pts[i], maxY)));
        }
        sb.Append("\" fill=\"#000000\" stroke=\"none\"/>\n");
        return sb.ToString();
    }

    private static string Text(System.Drawing.PointF pos, float rotation, string value, float size, float minX, float maxY)
    {
        float x = Sx(pos, minX);
        float y = Sy(pos, maxY);
        float deg = -rotation * 180f / MathF.PI;
        return $"    <text x=\"{F(x)}\" y=\"{F(y)}\" font-size=\"{F(size)}\" " +
               $"text-anchor=\"middle\" dominant-baseline=\"central\" transform=\"rotate({F(deg)} {F(x)} {F(y)})\">{Escape(value)}</text>\n";
    }

    private static string Escape(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
