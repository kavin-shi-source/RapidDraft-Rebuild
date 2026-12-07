using System.Drawing;

namespace RapidDraft.Core.Geometry;

public static class AngleMath
{
    /// <summary>两向量（vertex→p1 与 vertex→p2）的夹角（0..π 弧度）。</summary>
    public static float Between(PointF vertex, PointF p1, PointF p2)
    {
        float dx1 = p1.X - vertex.X;
        float dy1 = p1.Y - vertex.Y;
        float dx2 = p2.X - vertex.X;
        float dy2 = p2.Y - vertex.Y;
        float a1 = MathF.Atan2(dy1, dx1);
        float a2 = MathF.Atan2(dy2, dx2);
        float diff = Math.Abs(a2 - a1);
        return diff > MathF.PI ? MathF.Tau - diff : diff;
    }

    public static float ToDegrees(float radians) => radians * 180f / MathF.PI;
}
