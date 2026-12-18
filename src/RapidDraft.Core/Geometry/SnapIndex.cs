using System.Drawing;
using NetTopologySuite.Geometries;
using NetTopologySuite.Index.Strtree;
using RapidDraft.Core.Rendering;

namespace RapidDraft.Core.Geometry;

/// <summary>One immutable spatial index per visible model. Preserve drawing order for snap ties.</summary>
public sealed class SnapIndex
{
    private readonly STRtree<int> _tree = new();
    private readonly IReadOnlyList<RenderPolyline> _paths;

    public SnapIndex(IReadOnlyList<RenderPolyline> paths)
    {
        _paths = paths;
        for (int i = 0; i < paths.Count; i++)
        {
            var path = paths[i];
            if (path.HiddenLine) continue;
            var box = new Envelope();
            foreach (var p in path.BoundsPoints()) box.ExpandToInclude(p.X, p.Y);
            if (path.Curve is { IsValid: true } curve)
                box.ExpandToInclude(curve.Center.X, curve.Center.Y);
            if (!box.IsNull) _tree.Insert(box, i);
        }
        _tree.Build();
    }

    public IReadOnlyList<RenderPolyline> Query(PointF point, float tolerance)
    {
        if (!float.IsFinite(tolerance) || tolerance <= 0) return Array.Empty<RenderPolyline>();
        var window = new Envelope(point.X, point.X, point.Y, point.Y);
        window.ExpandBy(tolerance);
        return _tree.Query(window).OrderBy(i => i).Select(i => _paths[i]).ToList();
    }
}
