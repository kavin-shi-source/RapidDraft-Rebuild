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
        int id = 0;

        if (options.Horizontal)
        {
            float y = maxY + options.Offset;
            foreach (RectangleF b in boxes)
            {
                dims.Add(Horizontal(b.Left, b.Right, y, options.TextSize, "auto-" + id++));
            }
            if (options.IncludeOverall)
            {
                dims.Add(Horizontal(minX, maxX, y + options.RowSpacing, options.TextSize, "auto-" + id++));
            }
        }

        if (options.Vertical)
        {
            float x = maxX + options.Offset;
            foreach (RectangleF b in boxes)
            {
                dims.Add(Vertical(b.Top, b.Bottom, x, options.TextSize, "auto-" + id++));
            }
            if (options.IncludeOverall)
            {
                dims.Add(Vertical(minY, maxY, x + options.RowSpacing, options.TextSize, "auto-" + id++));
            }
        }

        return dims;
    }

    private static DimensionItem Horizontal(float a, float b, float lineY, float textSize, string id) => new()
    {
        Id = id,
        First = new PointF(a, 0),
        Second = new PointF(b, 0),
        LinePosition = new PointF(0, lineY),
        TextSize = textSize
    };

    private static DimensionItem Vertical(float a, float b, float lineX, float textSize, string id) => new()
    {
        Id = id,
        First = new PointF(0, a),
        Second = new PointF(0, b),
        LinePosition = new PointF(lineX, 0),
        TextSize = textSize
    };
}
