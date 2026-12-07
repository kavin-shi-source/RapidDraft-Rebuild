using System.Drawing;

namespace RapidDraft.Core.Geometry;

public enum AlignCommand
{
    Left,
    CenterX,
    Right,
    Top,
    CenterY,
    Bottom,
    DistributeX,
    DistributeY
}

/// <summary>对齐布局：给定若干对象包围盒与对齐命令，返回每个对象应平移的增量（Y 轴向上）。</summary>
public static class AlignLayout
{
    public static List<PointF> Compute(IReadOnlyList<RectangleF> boxes, AlignCommand command)
    {
        if (boxes.Count == 0)
        {
            return new List<PointF>();
        }

        float minX = boxes.Min(b => b.Left);
        float maxX = boxes.Max(b => b.Right);
        float minY = boxes.Min(b => b.Top);
        float maxY = boxes.Max(b => b.Bottom);
        float centerX = (minX + maxX) / 2f;
        float centerY = (minY + maxY) / 2f;

        switch (command)
        {
            case AlignCommand.Left:
                return boxes.Select(b => new PointF(minX - b.Left, 0f)).ToList();
            case AlignCommand.Right:
                return boxes.Select(b => new PointF(maxX - b.Right, 0f)).ToList();
            case AlignCommand.CenterX:
                return boxes.Select(b => new PointF(centerX - (b.Left + b.Right) / 2f, 0f)).ToList();
            case AlignCommand.Top:
                return boxes.Select(b => new PointF(0f, maxY - b.Bottom)).ToList();
            case AlignCommand.Bottom:
                return boxes.Select(b => new PointF(0f, minY - b.Top)).ToList();
            case AlignCommand.CenterY:
                return boxes.Select(b => new PointF(0f, centerY - (b.Top + b.Bottom) / 2f)).ToList();
            case AlignCommand.DistributeX:
                return Distribute(boxes, axis: 'x', minX, maxX);
            case AlignCommand.DistributeY:
                return Distribute(boxes, axis: 'y', minY, maxY);
            default:
                return boxes.Select(_ => PointF.Empty).ToList();
        }
    }

    private static List<PointF> Distribute(IReadOnlyList<RectangleF> boxes, char axis, float min, float max)
    {
        var ordered = boxes.Select((box, index) => (box, index)).ToList();
        if (axis == 'x')
        {
            ordered.Sort((a, b) => a.box.Left.CompareTo(b.box.Left));
        }
        else
        {
            ordered.Sort((a, b) => a.box.Top.CompareTo(b.box.Top));
        }

        float totalSize = axis == 'x' ? boxes.Sum(b => b.Width) : boxes.Sum(b => b.Height);
        float gap = boxes.Count > 1 ? (max - min - totalSize) / (boxes.Count - 1) : 0f;

        var deltas = new PointF[boxes.Count];
        float cursor = min;
        foreach ((RectangleF box, int index) in ordered)
        {
            float size = axis == 'x' ? box.Width : box.Height;
            float start = axis == 'x' ? box.Left : box.Top;
            deltas[index] = axis == 'x'
                ? new PointF(cursor - start, 0f)
                : new PointF(0f, cursor - start);
            cursor += size + gap;
        }
        return deltas.ToList();
    }
}
