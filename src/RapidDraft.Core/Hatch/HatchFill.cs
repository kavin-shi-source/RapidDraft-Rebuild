using System.Drawing;

namespace RapidDraft.Core.Hatch;

/// <summary>
/// 生成填充线段：对图案的每条线族，沿法向步进做扫描线，与区域多边形求交得区间，
/// 再按虚线周期拆分为线段。区域须为简单闭合多边形（不含自交）。
/// </summary>
public static class HatchFill
{
    public static List<HatchSegment> Generate(
        PatPattern pattern,
        IReadOnlyList<PointF> polygon,
        float scale,
        float rotationDeg = 0f,
        PointF origin = default,
        IReadOnlyList<List<PointF>>? holes = null)
    {
        var result = new List<HatchSegment>();
        if (polygon.Count < 3 || scale <= 0f)
        {
            return result;
        }

        int totalScanLines=0;
        foreach (PatLineFamily family in pattern.Lines)
        {
            float angle = (family.Angle + rotationDeg) * MathF.PI / 180f;
            var dir = new PointF(MathF.Cos(angle), MathF.Sin(angle));
            var normal = new PointF(-dir.Y, dir.X);

            float spacing = Math.Abs(family.DeltaY) * scale;
            if (spacing <= 1e-6f)
            {
                spacing = 1f;
            }

            float minC = float.MaxValue;
            float maxC = float.MinValue;
            foreach (PointF p in polygon)
            {
                float c = Dot(p, normal);
                minC = Math.Min(minC, c);
                maxC = Math.Max(maxC, c);
            }
            float rotation=rotationDeg*MathF.PI/180f;
            var familyOrigin=new PointF(origin.X+scale*(family.X*MathF.Cos(rotation)-family.Y*MathF.Sin(rotation)),
                origin.Y+scale*(family.X*MathF.Sin(rotation)+family.Y*MathF.Cos(rotation)));
            float originC = Dot(familyOrigin, normal);
            double start=Math.Floor(((double)minC-originC)/spacing),end=Math.Ceiling(((double)maxC-originC)/spacing);
            if(!double.IsFinite(start)||!double.IsFinite(end)||start<int.MinValue||end>=int.MaxValue||end-start>100000||totalScanLines+end-start>100000)
                throw new InvalidDataException("填充密度过高，请增大比例或间距。");
            int k0=(int)start,k1=(int)end;totalScanLines+=k1-k0+1;
            for (int k = k0; k <= k1; k++)
            {
                float c = originC + k * spacing;
                var intervals = Clip(c, dir, normal, polygon,holes);
                if (intervals.Count == 0)
                {
                    continue;
                }
                var o = new PointF(normal.X * c, normal.Y * c); // 线上一点：normal * c
                foreach ((float t0, float t1) in intervals)
                {
                    if (family.Dashes.Count == 0)
                    {
                        result.Add(new HatchSegment(At(o, dir, t0), At(o, dir, t1)));
                    }
                    else
                    {
                        DashWalk(result, o, dir, t0, t1, family.Dashes, scale, Dot(familyOrigin,dir)+k*family.DeltaX*scale*Math.Sign(family.DeltaY));
                    }
                    if(result.Count>500000)throw new InvalidDataException("填充线段过多，请增大间距。");
                }
            }
        }

        return result;
    }

    /// <summary>扫描线（dot(p,normal)=c）与多边形的交区间，按 dir 参数化。半开规则避免顶点重复计数。</summary>
    private static List<(float t0, float t1)> Clip(float c, PointF dir, PointF normal, IReadOnlyList<PointF> poly,IReadOnlyList<List<PointF>>? holes)
    {
        var ts = new List<float>();
        AddRing(poly);
        if(holes!=null)foreach(var hole in holes)AddRing(hole);
        void AddRing(IReadOnlyList<PointF> ring)
        {
        int n = ring.Count;
        for (int i = 0; i < n; i++)
        {
            PointF a = ring[i];
            PointF b = ring[(i + 1) % n];
            float d0 = Dot(a, normal) - c;
            float d1 = Dot(b, normal) - c;
            if ((d0 > 0) == (d1 > 0))
            {
                continue;
            }
            // 边与线相交（含端点），插值求交点
            float t = d0 / (d0 - d1);
            var ip = new PointF(a.X + t * (b.X - a.X), a.Y + t * (b.Y - a.Y));
            ts.Add(Dot(ip, dir));
        }
        }
        ts.Sort();

        var intervals = new List<(float, float)>();
        for (int i = 0; i + 1 < ts.Count; i += 2)
        {
            intervals.Add((ts[i], ts[i + 1]));
        }
        return intervals;
    }

    private static void DashWalk(
        List<HatchSegment> result,
        PointF o,
        PointF dir,
        float t0,
        float t1,
        IReadOnlyList<float> dashes,
        float scale,
        float phase)
    {
        int n = dashes.Count;
        float total = 0f;
        foreach (float d in dashes)
        {
            total += Math.Abs(d);
        }
        if (n == 0 || total <= 1e-9f)
        {
            result.Add(new HatchSegment(At(o, dir, t0), At(o, dir, t1)));
            return;
        }

        float period = total * scale;
        float cur = t0;
        int guard = 0;
        while (cur < t1 && guard++ < 1_000_000)
        {
            float rel = ((cur - phase) % period + period) % period;

            // 找到 rel 落在哪个 dash
            float acc = 0f;
            int idx = 0;
            for (int i = 0; i < n; i++)
            {
                float len = Math.Abs(dashes[i]) * scale;
                if (rel < acc + len)
                {
                    idx = i;
                    break;
                }
                acc += len;
                idx = i;
            }

            bool drawing = dashes[idx] >= 0f;
            float dashLen = Math.Abs(dashes[idx]) * scale;
            if (dashLen <= 1e-9f)
            {
                // 0 长度虚线（点）：画成极短线段保留点，前进一小步避免死循环
                if (drawing)
                {
                    float dotEnd = Math.Min(cur + 0.02f * scale, t1);
                    result.Add(new HatchSegment(At(o, dir, cur), At(o, dir, dotEnd)));
                }
                cur += 1e-4f;
                continue;
            }

            float remain = dashLen - (rel - acc);
            float segEnd = Math.Min(cur + remain, t1);
            if (drawing && segEnd > cur)
            {
                result.Add(new HatchSegment(At(o, dir, cur), At(o, dir, segEnd)));
            }
            float next=cur+remain;
            if(next<=cur)throw new InvalidDataException("填充虚线间距低于可用精度。");
            cur=next;
            if(result.Count>500000)throw new InvalidDataException("填充线段过多，请增大间距。");
        }
        if(cur<t1)throw new InvalidDataException("填充虚线过于密集。");
    }

    private static float Dot(PointF a, PointF b) => a.X * b.X + a.Y * b.Y;

    private static PointF At(PointF o, PointF dir, float t) => new PointF(o.X + dir.X * t, o.Y + dir.Y * t);
}
