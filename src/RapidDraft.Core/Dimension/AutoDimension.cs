using System.Drawing;

namespace RapidDraft.Core.Dimension;

/// <summary>
/// 自动标注链：给一组对象包围盒生成 顶部水平（每对象宽 + 整体）与 右侧垂直（每对象高 + 整体）的尺寸。
/// </summary>
public static class AutoDimension
{
    public static List<DimensionItem> Generate(IReadOnlyList<RectangleF> boxes, AutoDimensionOptions options)
    {
        var dims = new List<DimensionItem>();
        if (boxes.Count == 0)
        {
            return dims;
        }

        float minX = boxes.Min(b => b.Left);
        float maxX = boxes.Max(b => b.Right);
        float minY = boxes.Min(b => b.Top);
        float maxY = boxes.Max(b => b.Bottom);
        string prefix = "auto-" + Guid.NewGuid().ToString("N") + "-";
        int id = 0;

        if (options.Horizontal)
        {
            float y = maxY + options.Offset;
            foreach (RectangleF b in boxes)
            {
                if (b.Width > 0.001f) dims.Add(Horizontal(b.Left, b.Right, b.Bottom, y, options.TextSize, prefix + id++));
            }
            if (options.IncludeOverall)
            {
                if (maxX - minX > 0.001f) dims.Add(Horizontal(minX, maxX, maxY, y + options.RowSpacing, options.TextSize, prefix + id++));
            }
        }

        if (options.Vertical)
        {
            float x = maxX + options.Offset;
            foreach (RectangleF b in boxes)
            {
                if (b.Height > 0.001f) dims.Add(Vertical(b.Top, b.Bottom, b.Right, x, options.TextSize, prefix + id++));
            }
            if (options.IncludeOverall)
            {
                if (maxY - minY > 0.001f) dims.Add(Vertical(minY, maxY, maxX, x + options.RowSpacing, options.TextSize, prefix + id++));
            }
        }

        return dims;
    }

    private static DimensionItem Horizontal(float a, float b, float anchorY, float lineY, float textSize, string id) => new()
    {
        Id = id,
        First = new PointF(a, anchorY),
        Second = new PointF(b, anchorY),
        LinePosition = new PointF(0, lineY),
        TextSize = textSize
    };

    private static DimensionItem Vertical(float a, float b, float anchorX, float lineX, float textSize, string id) => new()
    {
        Id = id,
        First = new PointF(anchorX, a),
        Second = new PointF(anchorX, b),
        LinePosition = new PointF(lineX, 0),
        TextSize = textSize
    };
}
