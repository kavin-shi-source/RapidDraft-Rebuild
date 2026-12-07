using System.Drawing;

namespace RapidDraft.Core.Hatch;

/// <summary>一条已裁剪到填充区域的线段。</summary>
public readonly struct HatchSegment
{
    public PointF A { get; }

    public PointF B { get; }

    public HatchSegment(PointF a, PointF b)
    {
        A = a;
        B = b;
    }
}
