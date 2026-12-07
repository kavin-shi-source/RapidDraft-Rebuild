using System.Globalization;
using System.Text;

namespace RapidDraft.Core.Export;

/// <summary>本地 SVG 渲染器：模型 Y 轴向上 → SVG Y 轴向下（翻转），仅直线段（弧已折线化）。</summary>
public static class SvgRenderer
{
    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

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
                float x = p.Points[i].X - minX;
                float y = maxY - p.Points[i].Y;
                d.Append(i == 0 ? "M " : "L ").Append(F(x)).Append(' ').Append(F(y)).Append(' ');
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

        sb.Append("  </g>\n</svg>\n");
        return sb.ToString();
    }
}
