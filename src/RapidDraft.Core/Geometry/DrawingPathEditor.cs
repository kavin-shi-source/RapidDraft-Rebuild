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

    public static RenderPolyline? Ellipse(PointF center, float radiusX, float radiusY) =>
        FromCurve(new DrawingCurve(center, radiusX, radiusY, 0, 0, Math.Tau));

    public static RenderPolyline? Arc(PointF start, PointF middle, PointF end)
    {
        if (!Circle3.TryFit(start, middle, end, out var center, out float radius)) return null;
        float a = MathF.Atan2(start.Y - center.Y, start.X - center.X);
        float m = MathF.Atan2(middle.Y - center.Y, middle.X - center.X);
        float e = MathF.Atan2(end.Y - center.Y, end.X - center.X);
        return FromCurve(new DrawingCurve(center, radius, radius, 0, a, Circle3.SweepThrough(a,e,m)));
    }

    private static RenderPolyline? FromCurve(DrawingCurve curve)
    {
        if (!curve.IsValid) return null;
        var path = Create(curve.Sample(), curve.IsFull);
        if (path != null) path.Curve = curve;
        return path;
    }

    public static void Delete(CanvasScene scene, RenderPolyline path)
    {
        scene.MarkGeometryChanged();
        int index = scene.DrawnPaths.FindIndex(p => p.PathId == path.PathId);
        if (index >= 0) scene.DrawnPaths.RemoveAt(index);
        else scene.PathEdits[path.PathId] = null;
        scene.LayerAssignments.Remove(path.PathId);
        scene.Groups.Remove(path.PathId);
    }

    public static RenderPolyline? Transform(RenderPolyline path, Func<PointF, PointF> transform)
    {
        var clone = path.Clone();
        clone.Points = clone.Points.Select(transform).ToList();
        // Unknown arbitrary transforms cannot safely preserve analytic metadata.
        clone.Curve = null;
        return clone.Points.All(p => float.IsFinite(p.X) && float.IsFinite(p.Y)) ? clone : null;
    }

    public static RenderPolyline? Translated(RenderPolyline path, float dx, float dy)
    {
        var result = Transform(path, p => new PointF(p.X + dx, p.Y + dy));
        if (result != null && path.Curve is DrawingCurve c)
            result.Curve = c with { Center = new PointF(c.Center.X + dx, c.Center.Y + dy) };
        return result;
    }

    public static RenderPolyline? Rotated(RenderPolyline path, PointF origin, double angle)
    {
        PointF Rotate(PointF p)
        {
            double x = (double)p.X - origin.X, y = (double)p.Y - origin.Y;
            return new((float)(origin.X + x*Math.Cos(angle)-y*Math.Sin(angle)),
                (float)(origin.Y+x*Math.Sin(angle)+y*Math.Cos(angle)));
        }
        var result = Transform(path, Rotate);
        if (result != null && path.Curve is DrawingCurve c)
            result.Curve = c with { Center = Rotate(c.Center), Rotation = c.Rotation + angle };
        return result;
    }

    public static RenderPolyline? Mirrored(RenderPolyline path, PointF a, PointF b)
    {
        double dx=(double)b.X-a.X,dy=(double)b.Y-a.Y, len=dx*dx+dy*dy;
        if (len<=1e-12 || !double.IsFinite(len)) return null;
        PointF Reflect(PointF p)
        {
            double x=(double)p.X-a.X,y=(double)p.Y-a.Y,t=(x*dx+y*dy)/len;
            return new((float)(a.X+2*t*dx-x),(float)(a.Y+2*t*dy-y));
        }
        var result=Transform(path,Reflect);
        if (result != null && path.Curve is DrawingCurve c)
            result.Curve=c with { Center=Reflect(c.Center), Rotation=2*Math.Atan2(dy,dx)-c.Rotation, Start=-c.Start, Sweep=-c.Sweep };
        return result;
    }

    public static void Replace(CanvasScene scene, RenderPolyline path)
    {
        scene.MarkGeometryChanged();
        int index = scene.DrawnPaths.FindIndex(p => p.PathId == path.PathId);
        if (index >= 0) scene.DrawnPaths[index] = path;
        else scene.PathEdits[path.PathId] = path;
    }

    public static RenderPolyline Copy(CanvasScene scene, RenderPolyline path, string? layer) =>
        Copy(scene, path, layer, null);

    public static RenderPolyline Copy(CanvasScene scene, RenderPolyline path, string? layer,
        IDictionary<string, string>? objectIds)
    {
        var copy = path.Clone();
        copy.PathId = copy.ObjectId = "draw-" + Guid.NewGuid().ToString("N");
        if (objectIds != null && !string.IsNullOrWhiteSpace(path.ObjectId))
        {
            if (!objectIds.TryGetValue(path.ObjectId, out string? id))
                objectIds[path.ObjectId] = id = "object-" + Guid.NewGuid().ToString("N");
            copy.ObjectId = id;
        }
        scene.DrawnPaths.Add(copy);
        if (layer != null) scene.LayerAssignments[copy.PathId] = layer;
        return copy;
    }

    public static string? LayerOf(CanvasScene scene, RenderPolyline path) =>
        scene.LayerAssignments.TryGetValue(path.PathId, out var layer) ||
        scene.LayerAssignments.TryGetValue(path.ObjectId, out layer) ? layer : null;
}
