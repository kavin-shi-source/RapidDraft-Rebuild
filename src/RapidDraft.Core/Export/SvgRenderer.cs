using System.Globalization;
using System.Text;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Hatch;
using RapidDraft.Core.Rendering;

namespace RapidDraft.Core.Export;

/// <summary>本地 SVG 渲染器：模型 Y 轴向上 → SVG Y 轴向下（翻转），仅直线段（弧已折线化）。</summary>
public static class SvgRenderer
{
    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private static float Sx(System.Drawing.PointF p, float minX) => p.X - minX;
    private static float Sy(System.Drawing.PointF p, float maxY) => maxY - p.Y;

    public static string Render(ExportSceneDto dto)
    {
        var b = dto.BoundsIncludingDimensions();
        float minX = b.Left;
        float maxY = b.Bottom;

        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" ")
          .Append($"width=\"{F(b.Width)}mm\" height=\"{F(b.Height)}mm\" ")
          .Append($"viewBox=\"0 0 {F(b.Width)} {F(b.Height)}\">\n");
        sb.Append("  <g fill=\"none\" stroke=\"#000000\">\n");

        // 彩色平面（背景填充）
        foreach (ColorPlanTriangle t in dto.ColorPlans)
        {
            string fill = "#" + t.R.ToString("X2") + t.G.ToString("X2") + t.B.ToString("X2");
            sb.Append($"  <polygon points=\"{F(Sx(t.P1, minX))},{F(Sy(t.P1, maxY))} {F(Sx(t.P2, minX))},{F(Sy(t.P2, maxY))} {F(Sx(t.P3, minX))},{F(Sy(t.P3, maxY))}\" ")
              .Append($"fill=\"{fill}\" fill-opacity=\"{F(t.A / 255f)}\" stroke=\"none\"/>\n");
        }

        // 填充：线族图案 → 线段，实心区域使用奇偶规则保留孔洞
        sb.Append("  <g fill=\"none\" stroke=\"#808080\">\n");
        foreach (HatchItem h in dto.Hatches)
        {
            if(h.IsSolid)
            {
                var d=new StringBuilder();
                foreach(var ring in new[]{h.Region}.Concat(h.Holes))
                {
                    for(int i=0;i<ring.Count;i++)d.Append(i==0?"M ":"L ").Append(F(Sx(ring[i],minX))).Append(' ').Append(F(Sy(ring[i],maxY))).Append(' ');
                    d.Append("Z ");
                }
                sb.Append("    <path d=\"").Append(d).Append("\" fill=\"#808080\" fill-rule=\"evenodd\" stroke=\"none\"/>\n");
                continue;
            }
            foreach (HatchSegment s in h.Segments(1f))
            {
                sb.Append(Line(s.A, s.B, minX, maxY));
            }
        }
        sb.Append("  </g>\n");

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
            if(ExportLayerInfo.TryRgb(p.ColorHex,out _,out _,out _))sb.Append(" stroke=\"").Append(p.ColorHex).Append('"');
            if(p.Fade<100)sb.Append(" stroke-opacity=\"").Append(F(Math.Clamp(p.Fade/100f,0,1))).Append('"');
            sb.Append("/>\n");
        }

        sb.Append("  </g>\n");

        // 标注：线/箭头/弧/文字（通用原语）
        foreach (DimensionGeometry d in dto.Dimensions)
        {
            sb.Append("  <g fill=\"#000000\" stroke=\"#000000\">\n");
            foreach ((System.Drawing.PointF p1, System.Drawing.PointF p2) in d.Lines)
            {
                sb.Append(Line(p1, p2, minX, maxY));
            }
            foreach (List<System.Drawing.PointF> arc in d.Arcs)
            {
                sb.Append(Polyline(arc, minX, maxY));
            }
            foreach (List<System.Drawing.PointF> poly in d.Arrows)
            {
                sb.Append(Polygon(poly, minX, maxY));
            }
            sb.Append("  </g>\n");
            foreach ((System.Drawing.PointF pos, float rot, string text) in d.Texts)
            {
                sb.Append(Text(pos, rot, text, d.TextSize, minX, maxY));
            }
        }

        // 文本
        foreach (TextItem t in dto.Texts)
        {
            sb.Append(Text(t.Position, t.Rotation, t.Value, t.Size, minX, maxY));
        }

        // 引线：多段折线 + 箭头 + 文字
        foreach (LeaderItem l in dto.Leaders)
        {
            List<System.Drawing.PointF> pts = l.EffectivePoints;
            sb.Append("  <g fill=\"#000000\" stroke=\"#000000\">\n");
            sb.Append(Polyline(pts, minX, maxY));
            sb.Append(Polygon(LeaderGeometry.Arrow(l), minX, maxY));
            sb.Append("  </g>\n");
            sb.Append(Text(pts[^1], 0f, l.Text, l.TextSize, minX, maxY));
        }

        // 图框：外框 + 标题栏 + 标题文字
        foreach (FrameItem f in dto.Frames)
        {
            sb.Append($"  <rect x=\"{F(f.Bounds.Left - minX)}\" y=\"{F(maxY - f.Bounds.Bottom)}\" ")
              .Append($"width=\"{F(f.Bounds.Width)}\" height=\"{F(f.Bounds.Height)}\" fill=\"none\" stroke=\"#000000\" stroke-width=\"0.5\"/>\n");
            var title = FrameGeometry.Layout(f);
            var tb = title.Bounds;
            sb.Append($"  <rect x=\"{F(tb.Left - minX)}\" y=\"{F(maxY - tb.Bottom)}\" ")
              .Append($"width=\"{F(tb.Width)}\" height=\"{F(tb.Height)}\" fill=\"none\" stroke=\"#000000\" stroke-width=\"0.3\"/>\n");
            sb.Append("  <g stroke=\"#000000\" fill=\"none\">\n");
            foreach (var line in title.Lines) sb.Append(Line(line.A,line.B,minX,maxY));
            sb.Append("  </g>\n");
            foreach (var label in title.Labels) sb.Append(Text(label.Position,0f,label.Text,label.Size,minX,maxY));
        }

        // 局部详图：圆 + 放大内容
        foreach (DetailViewItem dv in dto.DetailViews)
        {
            sb.Append(Polyline(dv.DestinationCircle(), minX, maxY));
            if(dv.Caption.Length>0) sb.Append(Text(dv.CaptionPosition,0f,dv.Caption,dv.CaptionSize,minX,maxY));
            foreach (RenderPolyline rp in dv.Content)
            {
                var d = new StringBuilder();
                for (int i = 0; i < rp.Points.Count; i++)
                {
                    d.Append(i == 0 ? "M " : "L ")
                     .Append(F(Sx(rp.Points[i], minX))).Append(' ')
                     .Append(F(Sy(rp.Points[i], maxY))).Append(' ');
                }
                if (rp.Closed && rp.Points.Count > 2)
                {
                    d.Append('Z');
                }
                float w = rp.HiddenLine ? 0.15f : 0.2f;
                sb.Append("    <path d=\"").Append(d).Append("\" stroke=\"#000000\" fill=\"none\" stroke-width=\"").Append(F(w)).Append('"');
                if (rp.HiddenLine)
                {
                    sb.Append(" stroke-dasharray=\"0.4,0.3\"");
                }
                sb.Append("/>\n");
            }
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

    private static string Polyline(IReadOnlyList<System.Drawing.PointF> pts, float minX, float maxY)
    {
        var sb = new StringBuilder("    <polyline points=\"");
        for (int i = 0; i < pts.Count; i++)
        {
            if (i > 0) sb.Append(' ');
            sb.Append(F(Sx(pts[i], minX))).Append(',').Append(F(Sy(pts[i], maxY)));
        }
        sb.Append("\" fill=\"none\" stroke=\"#000000\" stroke-width=\"0.05\"/>\n");
        return sb.ToString();
    }

    private static string Text(System.Drawing.PointF pos, float rotation, string value, float size, float minX, float maxY)
    {
        float x = Sx(pos, minX);
        float y = Sy(pos, maxY);
        float deg = -rotation * 180f / MathF.PI;
        return $"    <text x=\"{F(x)}\" y=\"{F(y)}\" font-size=\"{F(size)}\" font-family=\"{DrawingTypography.SvgFontFamilies}\" " +
               $"text-anchor=\"middle\" dominant-baseline=\"central\" transform=\"rotate({F(deg)} {F(x)} {F(y)})\">{Escape(value)}</text>\n";
    }

    private static string Escape(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
