using System.Drawing;

namespace RapidDraft.Core.Geometry;

/// <summary>Analytic model-space circle, ellipse, or circular arc. Angles are radians.</summary>
public sealed record DrawingCurve(PointF Center, double RadiusX, double RadiusY, double Rotation, double Start, double Sweep)
{
    public bool IsCircle => Math.Abs(RadiusX - RadiusY) <= 1e-9 * Math.Max(RadiusX, RadiusY);
    public bool IsFull => Math.Abs(Sweep) >= Math.Tau - 1e-6;
    public bool IsValid => float.IsFinite(Center.X) && float.IsFinite(Center.Y) &&
        double.IsFinite(RadiusX) && double.IsFinite(RadiusY) && RadiusX > 0 && RadiusY > 0 &&
        double.IsFinite(Rotation) && double.IsFinite(Start) && double.IsFinite(Sweep) &&
        Math.Abs(Sweep) > 1e-9 && Math.Abs(Sweep) <= Math.Tau + 1e-6 && (IsFull || IsCircle);

    public PointF At(double t)
    {
        double x = RadiusX * Math.Cos(t), y = RadiusY * Math.Sin(t);
        return new PointF((float)(Center.X + x * Math.Cos(Rotation) - y * Math.Sin(Rotation)),
            (float)(Center.Y + x * Math.Sin(Rotation) + y * Math.Cos(Rotation)));
    }

    public bool Contains(double parameter)
    {
        if (IsFull) return true;
        double offset = (Math.Sign(Sweep) * (parameter - Start)) % Math.Tau;
        if (offset < 0) offset += Math.Tau;
        return offset <= Math.Abs(Sweep) + 1e-7 || Math.Tau - offset <= 1e-7;
    }

    /// <summary>Endpoints and in-sweep stationary points of each world coordinate.</summary>
    public IEnumerable<PointF> Extrema()
    {
        yield return At(Start);
        yield return At(Start + Sweep);
        double cos = Math.Cos(Rotation), sin = Math.Sin(Rotation);
        double x = Math.Atan2(-RadiusY * sin, RadiusX * cos);
        double y = Math.Atan2(RadiusY * cos, RadiusX * sin);
        foreach (double parameter in new[] { x, x + Math.PI, y, y + Math.PI })
            if (Contains(parameter)) yield return At(parameter);
    }

    public List<PointF> Sample()
    {
        double step = 2 * Math.Acos(Math.Clamp(1 - 0.1 / Math.Max(RadiusX, RadiusY), -1, 1));
        int count = (int)Math.Clamp(Math.Ceiling(Math.Abs(Sweep) / step), 16, 4096);
        if (IsFull) count = Math.Min(4096, (count + 3) / 4 * 4);
        return Enumerable.Range(0, IsFull ? count : count + 1)
            .Select(i => At(Start + Sweep * i / count)).ToList();
    }
}
