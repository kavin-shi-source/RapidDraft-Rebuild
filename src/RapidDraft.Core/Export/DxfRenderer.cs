using System.Globalization;
using System.Text;

namespace RapidDraft.Core.Export;

/// <summary>本地 DXF 渲染器（R2010 / AC1024）：LWPOLYLINE 实体，单图层 "0"，恒宽线宽，Y 轴向上（CAD 原生方向）。</summary>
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

        foreach (ExportPolylineDto p in dto.Polylines)
        {
            sb.Append("0\nLWPOLYLINE\n8\n0\n");
            sb.Append("90\n").Append(p.Points.Count).Append('\n');
            sb.Append("70\n").Append(p.Closed ? 1 : 0).Append('\n');
            sb.Append("43\n").Append(F(p.Width)).Append('\n');
            foreach (System.Drawing.PointF pt in p.Points)
            {
                sb.Append("10\n").Append(F(pt.X)).Append("\n20\n").Append(F(pt.Y)).Append('\n');
            }
        }

        sb.Append("0\nENDSEC\n0\nEOF\n");
        return sb.ToString();
    }
}
