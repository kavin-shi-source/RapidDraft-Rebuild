using System.Drawing;
using RapidDraft.Core.Document;

namespace RapidDraft.Core.Rendering;

/// <summary>一个 2D 彩色平面三角形（投影后 + RGBA 颜色）。</summary>
public readonly record struct ColorPlanTriangle(PointF P1, PointF P2, PointF P3, byte R, byte G, byte B, byte A);

/// <summary>把 ColorPlanAsset 的 3D 三角形按视图投影为 2D 填充三角形。</summary>
public static class ColorPlan2D
{
    public static List<ColorPlanTriangle> Build(ColorPlanAsset asset, string view = "顶视图")
    {
        var result = new List<ColorPlanTriangle>();
        if (asset.Vertices.Count == 0 || asset.Triangles.Count == 0)
        {
            return result;
        }

        var projected = new List<PointF>(asset.Vertices.Count);
        foreach (float[] v in asset.Vertices)
        {
            if (v.Length < 3)
            {
                projected.Add(default);
                continue;
            }
            projected.Add(view switch
            {
                "前视图" => new PointF(v[0], v[2]),
                "左视图" => new PointF(v[1], v[2]),
                _ => new PointF(v[0], v[1])
            });
        }

        byte r = asset.Color.Length >= 4 ? ToByte(asset.Color[0]) : (byte)180;
        byte g = asset.Color.Length >= 4 ? ToByte(asset.Color[1]) : (byte)180;
        byte b = asset.Color.Length >= 4 ? ToByte(asset.Color[2]) : (byte)180;
        byte a = asset.Color.Length >= 4 ? ToByte(asset.Color[3]) : (byte)255;

        foreach (float[] tri in asset.Triangles)
        {
            if (tri.Length < 3)
            {
                continue;
            }
            int i = (int)tri[0];
            int j = (int)tri[1];
            int k = (int)tri[2];
            if (i < 0 || j < 0 || k < 0 || i >= projected.Count || j >= projected.Count || k >= projected.Count)
            {
                continue;
            }
            result.Add(new ColorPlanTriangle(projected[i], projected[j], projected[k], r, g, b, a));
        }
        return result;
    }

    private static byte ToByte(float v) => (byte)Math.Clamp((int)MathF.Round(v), 0, 255);
}
