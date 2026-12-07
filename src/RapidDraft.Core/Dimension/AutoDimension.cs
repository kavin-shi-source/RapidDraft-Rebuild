using System.Drawing;

namespace RapidDraft.Core.Dimension;

/// <summary>Generate per-view horizontal and vertical bounding-box dimensions with optional filtering.</summary>
public static class AutoDimension
{
    public static List<DimensionItem> Generate(IReadOnlyList<RectangleF> boxes, AutoDimensionOptions options)
    {
        if (!float.IsFinite(options.MinimumSize) || options.MinimumSize < 0 ||
            (options.MaximumSize is float max && (!float.IsFinite(max) || max < options.MinimumSize)) ||
            !DimensionStyle.IsValidTextSize(options.TextSize))
            throw new ArgumentOutOfRangeException(nameof(options));

        var dims = new List<DimensionItem>();
        var valid = boxes.Where(b => float.IsFinite(b.Left) && float.IsFinite(b.Right) &&
            float.IsFinite(b.Top) && float.IsFinite(b.Bottom) && b.Width >= 0 && b.Height >= 0).ToList();
        if (valid.Count == 0) return dims;

        float minX = valid.Min(b => b.Left), maxX = valid.Max(b => b.Right);
        float minY = valid.Min(b => b.Top), maxY = valid.Max(b => b.Bottom);
        string prefix = "auto-" + Guid.NewGuid().ToString("N") + "-";
        int id = 0;

        if (options.Horizontal)
            GenerateAxis(valid.Select(b => (Start: b.Left, End: b.Right, Anchor: b.Bottom)), minX, maxX, maxY, true);
        if (options.Vertical)
            GenerateAxis(valid.Select(b => (Start: b.Top, End: b.Bottom, Anchor: b.Right)), minY, maxY, maxX, false);
        return dims;

        void GenerateAxis(IEnumerable<(float Start, float End, float Anchor)> intervals,
            float minimum, float maximum, float outer, bool horizontal)
        {
            float firstRow = outer + options.Offset;
            float rowSpacing = options.Compact ? Math.Max(options.RowSpacing, options.TextSize * 2.5f) : options.RowSpacing;
            var candidates = options.IncludeIndividual
                ? intervals.Where(p => InRange(p.End - p.Start)).ToList()
                : new List<(float Start, float End, float Anchor)>();

            if (options.Compact)
            {
                // Keep the actual outermost anchor when identical projected ranges repeat.
                candidates = candidates.GroupBy(p => (p.Start, p.End))
                    .Select(group => group.OrderByDescending(p => p.Anchor).First())
                    .Where(p => !options.IncludeOverall || p.Start != minimum || p.End != maximum)
                    .OrderBy(p => p.Start).ThenBy(p => p.End).ToList();
            }

            var lanes = new List<float>();
            foreach (var p in candidates)
            {
                int lane = 0;
                if (options.Compact)
                {
                    // Conservative text-width estimate; no truncation of measured values.
                    int characters = (p.End - p.Start).ToString("0", System.Globalization.CultureInfo.InvariantCulture).Length + 3;
                    float half = Math.Max((p.End - p.Start) / 2f, characters * options.TextSize / 2f) + options.TextSize;
                    float center = p.Start + (p.End - p.Start) / 2f;
                    float left = center - half, right = center + half;
                    while (lane < lanes.Count && lanes[lane] > left) lane++;
                    if (lane == lanes.Count) lanes.Add(right);
                    else lanes[lane] = right;
                }
                Add(p.Start, p.End, p.Anchor, firstRow + lane * rowSpacing, horizontal);
            }

            if (options.IncludeOverall && maximum - minimum > 0.001f)
            {
                int row = options.Compact ? lanes.Count : 1;
                Add(minimum, maximum, outer, firstRow + row * rowSpacing, horizontal);
            }
        }

        bool InRange(float size) => size > 0.001f && size >= options.MinimumSize &&
            (!options.MaximumSize.HasValue || size <= options.MaximumSize.Value);

        void Add(float a, float b, float anchor, float row, bool horizontal)
        {
            dims.Add(new DimensionItem
            {
                Id = prefix + id++,
                Kind = horizontal ? "Horizontal" : "Vertical",
                First = horizontal ? new PointF(a, anchor) : new PointF(anchor, a),
                Second = horizontal ? new PointF(b, anchor) : new PointF(anchor, b),
                LinePosition = horizontal ? new PointF(0, row) : new PointF(row, 0),
                TextSize = options.TextSize
            });
        }
    }
}
