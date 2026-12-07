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

/// <summary>从原始网格提取某视图的剪影折线（对标原版 .dlu，但用 C# 实现，快）。</summary>
public static class SilhouetteExtractor
{
    public static List<RenderPolyline> Extract(RawMeshObject obj, string view)
    {
        var result = new List<RenderPolyline>();
        if (obj.Faces.Count == 0)
        {
            return result;
        }

        // 焊接：按坐标（0.001mm 精度）合并重复顶点，重索引面；否则非焊接网格会把每条面边界边都当独立边
        var map = new Dictionary<string, int>();
        var weldedVerts = new List<float[]>();
        var weldedFaces = new List<int[]>();
        var weldedNormals = new List<float[]>();
        for (int fi = 0; fi < obj.Faces.Count; fi++)
        {
            int[] face = obj.Faces[fi];
            if (face.Length < 3)
            {
                continue;
            }
            var newFace = new int[3];
            bool ok = true;
            for (int i = 0; i < 3; i++)
            {
                if (face[i] < 0 || face[i] >= obj.Vertices.Count)
                {
                    ok = false;
                    break;
                }
                float[] v = obj.Vertices[face[i]];
                int ix = (int)MathF.Round(v[0] * 1000f);
                int iy = (int)MathF.Round(v[1] * 1000f);
                int iz = (int)MathF.Round(v[2] * 1000f);
                string key = ix.ToString(CultureInfo.InvariantCulture) + "," + iy + "," + iz;
                if (!map.TryGetValue(key, out int idx))
                {
                    idx = weldedVerts.Count;
                    map[key] = idx;
                    weldedVerts.Add(v);
                }
                newFace[i] = idx;
            }
            if (!ok)
            {
                continue;
            }
            weldedFaces.Add(newFace);
            weldedNormals.Add(fi < obj.Normals.Count ? obj.Normals[fi] : new float[] { 0f, 0f, 1f });
        }

        Func<float[], bool> isFront = view switch
        {
            "前视图" => n => n[1] > 0,
            "左视图" => n => n[0] < 0,
            _ => n => n[2] > 0
        };
        Func<float[], PointF> project = view switch
        {
            "前视图" => v => new PointF(v[0], v[2]),
            "左视图" => v => new PointF(v[1], v[2]),
            _ => v => new PointF(v[0], v[1])
        };

        var total = new Dictionary<string, int>();
        var front = new Dictionary<string, int>();

        for (int fi = 0; fi < weldedFaces.Count; fi++)
        {
            int[] face = weldedFaces[fi];
            bool isF = isFront(weldedNormals[fi]);

            AddEdge(total, front, face[0], face[1], isF);
            AddEdge(total, front, face[1], face[2], isF);
            AddEdge(total, front, face[2], face[0], isF);
        }

        foreach (KeyValuePair<string, int> kv in total)
        {
            int t = kv.Value;
            int fc = front.TryGetValue(kv.Key, out int f) ? f : 0;
            // 只取「前/后面分界边」（真正的剪影轮廓）；t==1 的开放边界边多为非流形内部接缝，剔除
            if (t == 2 && fc == 1)
            {
                int sep = kv.Key.IndexOf('_');
                int vi1 = int.Parse(kv.Key.AsSpan(0, sep), CultureInfo.InvariantCulture);
                int vi2 = int.Parse(kv.Key.AsSpan(sep + 1), CultureInfo.InvariantCulture);
                if (vi1 < 0 || vi2 < 0 || vi1 >= weldedVerts.Count || vi2 >= weldedVerts.Count)
                {
                    continue;
                }
                PointF a = project(weldedVerts[vi1]);
                PointF b = project(weldedVerts[vi2]);
                result.Add(new RenderPolyline
                {
                    ObjectId = obj.Id,
                    View = view,
                    Closed = false,
                    HiddenLine = false,
                    Points = new List<PointF> { a, b }
                });
            }
        }
        return ChainAndSimplify(result);
    }

    /// <summary>把 2 点线段按端点接成折线，并合并共线的中间点（简化轮廓）。</summary>
    private static List<RenderPolyline> ChainAndSimplify(List<RenderPolyline> edges)
    {
        if (edges.Count <= 1)
        {
            return edges;
        }

        var ptToEdges = new Dictionary<string, List<int>>();
        for (int i = 0; i < edges.Count; i++)
        {
            AddPoint(ptToEdges, edges[i].Points[0], i);
            AddPoint(ptToEdges, edges[i].Points[^1], i);
        }

        var used = new bool[edges.Count];
        var result = new List<RenderPolyline>();

        for (int i = 0; i < edges.Count; i++)
        {
            if (used[i])
            {
                continue;
            }
            used[i] = true;
            var pts = new List<PointF> { edges[i].Points[0], edges[i].Points[1] };

            // 向后扩展
            while (true)
            {
                string key = KeyOf(pts[^1]);
                if (!ptToEdges.TryGetValue(key, out List<int>? list))
                {
                    break;
                }
                int next = -1;
                foreach (int e in list)
                {
                    if (!used[e])
                    {
                        next = e;
                        break;
                    }
                }
                if (next < 0)
                {
                    break;
                }
                used[next] = true;
                PointF other = KeyOf(edges[next].Points[0]) == key ? edges[next].Points[^1] : edges[next].Points[0];
                pts.Add(other);
            }

            // 向前扩展
            while (true)
            {
                string key = KeyOf(pts[0]);
                if (!ptToEdges.TryGetValue(key, out List<int>? list))
                {
                    break;
                }
                int next = -1;
                foreach (int e in list)
                {
                    if (!used[e])
                    {
                        next = e;
                        break;
                    }
                }
                if (next < 0)
                {
                    break;
                }
                used[next] = true;
                PointF other = KeyOf(edges[next].Points[0]) == key ? edges[next].Points[^1] : edges[next].Points[0];
                pts.Insert(0, other);
            }

            List<PointF> merged = MergeCollinear(pts);
            if (merged.Count >= 2)
            {
                result.Add(new RenderPolyline
                {
                    ObjectId = edges[i].ObjectId,
                    View = edges[i].View,
                    Closed = false,
                    HiddenLine = false,
                    Points = merged
                });
            }
        }
        return result;
    }

    private static void AddPoint(Dictionary<string, List<int>> map, PointF p, int edgeIdx)
    {
        string key = KeyOf(p);
        if (!map.TryGetValue(key, out List<int>? list))
        {
            list = new List<int>();
            map[key] = list;
        }
        list.Add(edgeIdx);
    }

    private static string KeyOf(PointF p)
    {
        int x = (int)MathF.Round(p.X * 1000f);
        int y = (int)MathF.Round(p.Y * 1000f);
        return x.ToString(CultureInfo.InvariantCulture) + "," + y.ToString(CultureInfo.InvariantCulture);
    }

    private static List<PointF> MergeCollinear(List<PointF> pts)
    {
        if (pts.Count <= 2)
        {
            return pts;
        }
        var result = new List<PointF> { pts[0] };
        for (int i = 1; i < pts.Count - 1; i++)
        {
            PointF a = pts[i - 1];
            PointF b = pts[i];
            PointF c = pts[i + 1];
            float cross = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            float acLen = MathF.Sqrt((c.X - a.X) * (c.X - a.X) + (c.Y - a.Y) * (c.Y - a.Y));
            float dist = acLen > 1e-6f ? MathF.Abs(cross) / acLen : 0f;
            // 中间点到前后两点连线的垂直距离 > 0.01mm 才保留（否则视为共线合并掉）
            if (dist > 0.01f)
            {
                result.Add(b);
            }
        }
        result.Add(pts[^1]);
        return result;
    }

    private static void AddEdge(Dictionary<string, int> total, Dictionary<string, int> front, int a, int b, bool isFront)
    {
        int lo = Math.Min(a, b);
        int hi = Math.Max(a, b);
        string key = lo.ToString(CultureInfo.InvariantCulture) + "_" + hi.ToString(CultureInfo.InvariantCulture);
        total[key] = total.TryGetValue(key, out int t) ? t + 1 : 1;
        if (isFront)
        {
            front[key] = front.TryGetValue(key, out int f) ? f + 1 : 1;
        }
    }

    /// <summary>把原始网格提取成 ContourDocument（三视图剪影），再交给 RenderModel.From 排版。</summary>
    public static ContourDocument BuildDocument(IReadOnlyList<RawMeshObject> objects)
    {
        var doc = new ContourDocument { Source = "3ds Max", Unit = "mm" };
        string[] views = { "顶视图", "前视图", "左视图" };
        foreach (RawMeshObject obj in objects)
        {
            foreach (string view in views)
            {
                foreach (RenderPolyline rp in Extract(obj, view))
                {
                    doc.Polylines.Add(new ContourPolyline
                    {
                        ObjectId = rp.ObjectId,
                        View = view,
                        Closed = false,
                        HiddenLine = false,
                        Points = rp.Points.Select(p => new float[] { p.X, p.Y }).ToList()
                    });
                }
            }
        }
        return doc;
    }
}

/// <summary>解析 Max 侧 dump 的原始网格文本（行式格式）。</summary>
public static class RawMeshReader
{
    public static List<RawMeshObject> Read(string path)
    {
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
