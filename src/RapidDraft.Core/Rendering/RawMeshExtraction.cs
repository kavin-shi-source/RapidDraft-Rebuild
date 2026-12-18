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

    public static List<RawMeshObject> Read(string path, out string? activeView) =>
        Read(path, out activeView, retainNormals: true);

    public static List<RawMeshObject> Read(string path, out string? activeView, bool retainNormals)
    {
        activeView = null;
        using var reader = new StreamReader(path, System.Text.Encoding.UTF8);
        int line = 0, number = 0;
        string id = "";
        InvalidDataException Error(string message) =>
            new($"网格对象 {number} {id}，第 {line} 行：{message}");
        string Next()
        {
            line++;
            return reader.ReadLine() ?? throw Error("数据截断。");
        }
        string[] Fields(int count)
        {
            var fields = Next().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            return fields.Length == count ? fields : throw Error($"需要 {count} 个字段。");
        }
        int Count(string value) => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int n)
            ? n : throw Error("数量或索引无效。");
        float Coordinate(string value) =>
            float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) && float.IsFinite(f)
                ? f : throw Error("坐标或法线无效。");

        var result = new List<RawMeshObject>();
        int objectCount = Count(Fields(1)[0]);
        for (int index = 0; index < objectCount; index++)
        {
            number = index + 1;
            id = "";
            id = Next().Trim();
            if (id.Length == 0) throw Error("对象名为空。");
            var header = Fields(2);
            int vertices = Count(header[0]), faces = Count(header[1]);
            var obj = new RawMeshObject { Id = id };
            for (int i = 0; i < vertices; i++)
            {
                var v = Fields(3);
                obj.Vertices.Add(new[] { Coordinate(v[0]), Coordinate(v[1]), Coordinate(v[2]) });
            }
            for (int i = 0; i < faces; i++)
            {
                var f = Fields(3);
                int a = Count(f[0]), b = Count(f[1]), c = Count(f[2]);
                if (a < 1 || b < 1 || c < 1 || a > vertices || b > vertices || c > vertices)
                    throw Error("三角面顶点索引越界。");
                obj.Faces.Add(new[] { a - 1, b - 1, c - 1 });
            }
            for (int i = 0; i < faces; i++)
            {
                var n = Fields(3);
                float x = Coordinate(n[0]), y = Coordinate(n[1]), z = Coordinate(n[2]);
                if (retainNormals) obj.Normals.Add(new[] { x, y, z });
            }
            result.Add(obj);
        }
        bool hasView = false;
        while (reader.ReadLine() is string trailer)
        {
            line++;
            if (string.IsNullOrWhiteSpace(trailer)) continue;
            if (hasView || !trailer.StartsWith("RDVIEW ", StringComparison.Ordinal))
                throw Error("对象计数不匹配或尾部数据异常。");
            activeView = OrthographicViews.FromMaxViewport(trailer.Substring(7));
            hasView = true;
        }
        return result;
    }
}
