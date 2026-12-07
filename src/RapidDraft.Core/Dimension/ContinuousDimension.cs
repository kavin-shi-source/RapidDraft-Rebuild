using System.Drawing;

namespace RapidDraft.Core.Dimension;

/// <summary>连续标注：给定连续点序列，生成相邻点之间的线性尺寸（共享同一条尺寸线偏移）。</summary>
public static class ContinuousDimension
{
    public static List<DimensionItem> Generate(IReadOnlyList<PointF> points, PointF linePosition, float textSize = 140f)
    {
        var dims = new List<DimensionItem>();
        for (int i = 0; i + 1 < points.Count; i++)
        {
            dims.Add(new DimensionItem
            {
                Kind = "Aligned",
                First = points[i],
                Second = points[i + 1],
                LinePosition = linePosition,
                TextSize = textSize
            });
        }
        return dims;
    }
}
