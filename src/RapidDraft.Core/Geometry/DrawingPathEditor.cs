using System.Drawing;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Rendering;

namespace RapidDraft.Core.Geometry;

/// <summary>Transactional operations on laid-out 2D geometry. Original Max contours remain unchanged.</summary>
public static class DrawingPathEditor
{
    public static RenderPolyline? Create(IEnumerable<PointF> points, bool closed, string view = "手工绘图")
    {
        var clean = new List<PointF>();
        foreach (var p in points)
        {
            if (!float.IsFinite(p.X) || !float.IsFinite(p.Y)) return null;
            if (clean.Count == 0 || clean[^1] != p) clean.Add(p);
        }
        if (closed && clean.Count > 1 && clean[0] == clean[^1]) clean.RemoveAt(clean.Count - 1);
        if (clean.Distinct().Count() < (closed ? 3 : 2)) return null;
        string id = "draw-" + Guid.NewGuid().ToString("N");
        return new RenderPolyline { PathId = id, ObjectId = id, View = view, Points = clean, Closed = closed };
    }

    public static RenderPolyline? Rectangle(PointF a, PointF b)
    {
        if (a.X == b.X || a.Y == b.Y) return null;
        return Create(new[] { a, new PointF(b.X, a.Y), b, new PointF(a.X, b.Y) }, true);
    }

    public static RenderPolyline? Ellipse(PointF center, float radiusX, float radiusY)
    {
        if (!float.IsFinite(radiusX) || !float.IsFinite(radiusY) || radiusX <= 0 || radiusY <= 0) return null;
        // Limit sagitta to 0.1 mm where the bounded sampling budget permits.
        double r = Math.Max(radiusX, radiusY);
        double step = 2 * Math.Acos(Math.Clamp(1 - 0.1 / r, -1, 1));
        int count = (int)Math.Clamp(Math.Ceiling(Math.Tau / step), 32, 4096);
        count = Math.Min(4096, (count + 3) / 4 * 4);
        return Create(Enumerable.Range(0, count).Select(i =>
        {
            double angle = Math.Tau * i / count;
            return new PointF(center.X + (float)(radiusX * Math.Cos(angle)), center.Y + (float)(radiusY * Math.Sin(angle)));
        }), true);
    }

    public static void Delete(CanvasScene scene, RenderPolyline path)
    {
        int index = scene.DrawnPaths.FindIndex(p => p.PathId == path.PathId);
        if (index >= 0) scene.DrawnPaths.RemoveAt(index);
        else scene.PathEdits[path.PathId] = null;
        scene.LayerAssignments.Remove(path.PathId);
    }

    public static RenderPolyline? Transform(RenderPolyline path, Func<PointF, PointF> transform)
    {
        var clone = path.Clone();
        clone.Points = clone.Points.Select(transform).ToList();
        return clone.Points.All(p => float.IsFinite(p.X) && float.IsFinite(p.Y)) ? clone : null;
    }

    public static RenderPolyline? Translated(RenderPolyline path, float dx, float dy) =>
        Transform(path, p => new PointF(p.X + dx, p.Y + dy));

    public static void Replace(CanvasScene scene, RenderPolyline path)
    {
        int index = scene.DrawnPaths.FindIndex(p => p.PathId == path.PathId);
        if (index >= 0) scene.DrawnPaths[index] = path;
        else scene.PathEdits[path.PathId] = path;
    }

    public static RenderPolyline Copy(CanvasScene scene, RenderPolyline path, string? layer)
    {
        var copy = path.Clone();
        copy.PathId = copy.ObjectId = "draw-" + Guid.NewGuid().ToString("N");
        scene.DrawnPaths.Add(copy);
        if (layer != null) scene.LayerAssignments[copy.PathId] = layer;
        return copy;
    }

    public static string? LayerOf(CanvasScene scene, RenderPolyline path) =>
        scene.LayerAssignments.TryGetValue(path.PathId, out var layer) ||
        scene.LayerAssignments.TryGetValue(path.ObjectId, out layer) ? layer : null;
}
