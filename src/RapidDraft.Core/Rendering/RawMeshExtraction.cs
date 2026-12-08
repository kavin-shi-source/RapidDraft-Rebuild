using System.Drawing;
using System.Globalization;
using RapidDraft.Core.Document;
using RapidDraft.Core.Geometry;

namespace RapidDraft.Core.Rendering;

/// <summary>Max 侧 dump 的单个对象的原始网格（顶点/面/面法线）。</summary>
public sealed class RawMeshObject
{
    public string Id { get; set; } = "";
    public List<float[]> Vertices { get; } = new List<float[]>();
    public List<int[]> Faces { get; } = new List<int[]>();      // 每个面 3 个顶点索引（0-based）
    public List<float[]> Normals { get; } = new List<float[]>(); // 每个面的法线
}

/// <summary>Compatibility entry point for orthographic mesh projection.</summary>
public static class SilhouetteExtractor
{
    public static List<RenderPolyline> Extract(RawMeshObject obj, string view) =>
        HiddenLineProjection.Project(new[] { obj }, view);

    public static ContourDocument BuildDocument(IReadOnlyList<RawMeshObject> objects, bool includeHidden = false) =>
        BuildDocument(objects, OrthographicViews.Default, includeHidden);

    public static ContourDocument BuildDocument(IReadOnlyList<RawMeshObject> objects, IReadOnlyList<string> views, bool includeHidden = false,double creaseAngleDegrees=30,CancellationToken cancellationToken=default)
    {
        if (views.Count == 0 || views.Any(v => !OrthographicViews.Standard.Contains(v)))
            throw new ArgumentException("请选择至少一个有效的标准正交视图。", nameof(views));
        var doc = new ContourDocument { Source = "3ds Max", Unit = "mm" };
        foreach (string view in OrthographicViews.Standard.Where(views.Contains))
        {
            foreach (RenderPolyline polyline in HiddenLineProjection.Project(objects, view, includeHidden,creaseAngleDegrees,cancellationToken))
            {
                doc.Polylines.Add(new ContourPolyline
                {
                    ObjectId = polyline.ObjectId,
                    View = view,
                    Closed = polyline.Closed,
                    HiddenLine = polyline.HiddenLine,
                    Points = polyline.Points.Select(p => new float[] { p.X, p.Y }).ToList()
                });
            }
        }
        return doc;
    }
}

/// <summary>解析 Max 侧 dump 的原始网格文本（行式格式）。</summary>
public static class RawMeshReader
{
    public static List<RawMeshObject> Read(string path) => Read(path, out _);

    public static List<RawMeshObject> Read(string path, out string? activeView)
    {
        activeView = null;
        var result = new List<RawMeshObject>();
        using var reader = new StreamReader(path, System.Text.Encoding.UTF8);
        string? line = reader.ReadLine();
        if (line == null || !int.TryParse(line, NumberStyles.Integer, CultureInfo.InvariantCulture, out int objCount))
        {
            return result;
        }

        for (int o = 0; o < objCount; o++)
        {
            string? id = reader.ReadLine();
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }
            string? header = reader.ReadLine();
            if (header == null)
            {
                continue;
            }
            string[] hv = header.Split(' ');
            if (hv.Length < 2 || !int.TryParse(hv[0], out int nv) || !int.TryParse(hv[1], out int nf))
            {
                continue;
            }

            var obj = new RawMeshObject { Id = id.Trim() };
            for (int i = 0; i < nv; i++)
            {
                float[] v = ReadFloats(reader.ReadLine(), 3);
                if (v.Length >= 3)
                {
                    obj.Vertices.Add(v);
                }
            }
            for (int i = 0; i < nf; i++)
            {
                int[] f = ReadInts(reader.ReadLine(), 3);
                if (f.Length >= 3)
                {
                    obj.Faces.Add(new[] { f[0] - 1, f[1] - 1, f[2] - 1 }); // 1-based → 0-based
                }
            }
            for (int i = 0; i < nf; i++)
            {
                float[] n = ReadFloats(reader.ReadLine(), 3);
                if (n.Length >= 3)
                {
                    obj.Normals.Add(n);
                }
            }
            result.Add(obj);
        }

        // Optional trailer keeps existing mesh files and older readers compatible.
        // It belongs to this exact mesh snapshot, not the first app invocation.
        string? trailer = reader.ReadLine();
        if (trailer != null && trailer.StartsWith("RDVIEW ", StringComparison.Ordinal))
            activeView = OrthographicViews.FromMaxViewport(trailer.Substring(7));
        return result;
    }

    private static float[] ReadFloats(string? line, int count)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return Array.Empty<float>();
        }
        string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var vals = new float[Math.Min(count, parts.Length)];
        for (int i = 0; i < vals.Length; i++)
        {
            float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out vals[i]);
        }
        return vals;
    }

    private static int[] ReadInts(string? line, int count)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return Array.Empty<int>();
        }
        string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var vals = new int[Math.Min(count, parts.Length)];
        for (int i = 0; i < vals.Length; i++)
        {
            int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out vals[i]);
        }
        return vals;
    }
}
