using System.Drawing;
using NetTopologySuite.Geometries;
using NetTopologySuite.Index.Strtree;

namespace RapidDraft.Core.Dimension;

/// <summary>
/// Deterministic, model-space label layout. Only displacement changes; all measurement
/// anchors and baseline positions stay intact. Bounds are conservative estimates, not
/// font-specific glyph outlines. Failed placements remain visible and are reported.
/// </summary>
public static class DimensionCollisionLayout
{
    public sealed record Result(Dictionary<DimensionItem, PointF?> Changes, int Unresolved);

    public static RectangleF LabelBounds(PointF position, float rotation, string text, float size, float gap = 0.1f)
    {
        // Full-em width per Unicode scalar is intentionally conservative for Latin/CJK.
        int count = Math.Max(1, text.Length);
        float halfWidth = (count * 0.5f + gap) * size;
        float halfHeight = (0.65f + gap) * size;
        float c = Math.Abs(MathF.Cos(rotation)), s = Math.Abs(MathF.Sin(rotation));
        float x = c * halfWidth + s * halfHeight, y = s * halfWidth + c * halfHeight;
        return RectangleF.FromLTRB(position.X - x, position.Y - y, position.X + x, position.Y + y);
    }

    public static RectangleF LabelBounds(DimensionGeometry geometry, float gap = 0.1f) =>
        LabelBounds(geometry.TextPosition, geometry.TextRotation, geometry.Text, geometry.TextSize, gap);

    public static bool HitText(DimensionGeometry geometry, PointF point, float tolerance)
    {
        if (geometry.Texts.Count == 0) return false;
        RectangleF box = LabelBounds(geometry, 0f);
        box.Inflate(tolerance, tolerance);
        return box.Contains(point);
    }

    public static PointF DisplacementTo(DimensionItem item, DimensionStyle style, PointF position)
    {
        var copy = item.Clone();
        copy.TextDisplacement = null;
        var original = DimensionGeometry.Compute(copy, style).TextPosition;
        return new PointF(position.X - original.X, position.Y - original.Y);
    }

    public static Result Plan(IReadOnlyList<DimensionItem> all, IEnumerable<DimensionItem> targets, DimensionStyle style)
    {
        var targetSet = targets.ToHashSet();
        var bases = new Dictionary<DimensionItem, DimensionGeometry>();
        var changes = new Dictionary<DimensionItem, PointF?>();
        var labels = new List<RectangleF>();
        var lines = new List<(PointF A, PointF B)>();
        foreach (var item in all)
        {
            // Include all dimension lines and extension lines as immutable obstacles.
            var copy = item.Clone();
            copy.TextDisplacement = null;
            var baseGeometry = DimensionGeometry.Compute(copy, style);
            bases[item] = baseGeometry;
            lines.AddRange(baseGeometry.Lines);
            foreach (var arc in baseGeometry.Arcs)
                for (int i = 1; i < arc.Count; i++) lines.Add((arc[i - 1], arc[i]));
            foreach (var arrow in baseGeometry.Arrows)
                for (int i = 0; i < arrow.Count; i++) lines.Add((arrow[i], arrow[(i + 1) % arrow.Count]));

            if (!targetSet.Contains(item))
            {
                var fixedGeometry = baseGeometry.Candidate(item.Kind, item.TextDisplacement);
                if (fixedGeometry.Texts.Count > 0) labels.Add(LabelBounds(fixedGeometry));
                lines.AddRange(fixedGeometry.Lines.Skip(baseGeometry.Lines.Count));
            }
        }

        var obstacles = new STRtree<int>();
        for (int i = 0; i < lines.Count; i++)
        {
            var (a, b) = lines[i];
            obstacles.Insert(new Envelope(a.X, b.X, a.Y, b.Y), i);
        }
        obstacles.Build();
        var connectors = new List<(PointF A, PointF B)>();
        int unresolved = 0;
        // Stable drawing order: existing clear labels are preferred, later ones move.
        foreach (var item in all.Where(targetSet.Contains))
        {
            var original = bases[item];
            if (original.Texts.Count == 0 || !DimensionStyle.IsValidTextSize(original.TextSize)) continue;
            var current = original.Candidate(item.Kind, item.TextDisplacement);
            PointF? chosen = item.TextDisplacement;
            DimensionGeometry placed = current;
            bool found = Fits(current, original);
            if (!found)
            {
                foreach (PointF offset in Candidates(original, item.Kind))
                {
                    PointF? displacement = offset == PointF.Empty ? null : offset;
                    var candidate = original.Candidate(item.Kind, displacement);
                    if (!Fits(candidate, original)) continue;
                    chosen = displacement;
                    placed = candidate;
                    found = true;
                    break;
                }
            }
            if (!found) unresolved++;
            else if (chosen != item.TextDisplacement) changes[item] = chosen;
            labels.Add(LabelBounds(placed));
            connectors.AddRange(placed.Lines.Skip(original.Lines.Count));
        }
        return new Result(changes, unresolved);

        bool Fits(DimensionGeometry candidate, DimensionGeometry original)
        {
            RectangleF box = LabelBounds(candidate);
            if (labels.Any(box.IntersectsWith)) return false;
            foreach (int index in obstacles.Query(new Envelope(box.Left, box.Right, box.Top, box.Bottom)))
                if (Intersects(box, lines[index].A, lines[index].B)) return false;
            if (connectors.Any(line => Intersects(box, line.A, line.B))) return false;
            // The new connector must not run through previously allocated label boxes.
            foreach (var line in candidate.Lines.Skip(original.Lines.Count))
                if (labels.Any(label => Intersects(label, line.A, line.B))) return false;
            return true;
        }
    }

    private static IEnumerable<PointF> Candidates(DimensionGeometry geometry, string kind)
    {
        yield return PointF.Empty;
        float step = geometry.TextSize * 1.8f;
        PointF normal, tangent;
        if (kind is "Horizontal" or "Vertical" or "Aligned")
        {
            tangent = geometry.Dir;
            normal = geometry.Normal;
            float sign = (geometry.TextPosition.X - geometry.Start.X) * normal.X +
                (geometry.TextPosition.Y - geometry.Start.Y) * normal.Y;
            if (sign < 0) normal = new PointF(-normal.X, -normal.Y);
        }
        else
        {
            normal = new PointF(0, 1);
            tangent = new PointF(1, 0);
        }
        // First try staggered rows. Then try diagonal/side positions with a leader.
        // The search is bounded so dense drawings cannot cause unbounded reflow.
        for (int row = 1; row <= 12; row++)
        {
            yield return new PointF(normal.X * step * row, normal.Y * step * row);
            for (int side = 1; side <= 6; side++)
            {
                float along = side * Math.Max(step, geometry.TextSize * Math.Max(1, geometry.Text.Length) / 2f);
                yield return new PointF(normal.X * step * row + tangent.X * along, normal.Y * step * row + tangent.Y * along);
                yield return new PointF(normal.X * step * row - tangent.X * along, normal.Y * step * row - tangent.Y * along);
            }
        }
    }

    // Segment / axis-aligned label rectangle clipping; not a mere segment bounding-box check.
    private static bool Intersects(RectangleF box, PointF a, PointF b)
    {
        float lo = 0f, hi = 1f;
        float dx = b.X - a.X, dy = b.Y - a.Y;
        return Clip(-dx, a.X - box.Left) && Clip(dx, box.Right - a.X) &&
               Clip(-dy, a.Y - box.Top) && Clip(dy, box.Bottom - a.Y);

        bool Clip(float p, float q)
        {
            if (Math.Abs(p) < 1e-8f) return q >= 0f;
            float t = q / p;
            if (p < 0) lo = Math.Max(lo, t);
            else hi = Math.Min(hi, t);
            return lo <= hi;
        }
    }
}
