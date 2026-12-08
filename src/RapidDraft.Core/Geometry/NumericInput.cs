using System.Drawing;
using System.Globalization;

namespace RapidDraft.Core.Geometry;

/// <summary>
/// 数值输入解析（对齐原版 DrawingNumericInput.TryPoint）：
/// 支持 `x,y`（相对 origin，无 origin 则绝对）、`@x,y`（显式相对）、`len&lt;angle`（极坐标，角度制）。
/// 全角逗号「，」与全角小于号「＜」归一化。
/// </summary>
public static class NumericInput
{
    public static bool TryParsePoint(string? text, PointF? origin, out PointF result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }
        string s = text.Trim().Replace('，', ',').Replace('＜', '<');

        int lt = s.IndexOf('<');
        if (lt > 0)
        {
            // 极坐标 len<angle：需有 origin（上次点），长度 > 0
            if (!origin.HasValue)
            {
                return false;
            }
            if (TryParseFloat(s.Substring(0, lt), out float len)
                && TryParseFloat(s.Substring(lt + 1), out float deg)
                && len > 0f)
            {
                double rad = deg * Math.PI / 180.0;
                result = new PointF(origin.Value.X + len * (float)Math.Cos(rad), origin.Value.Y + len * (float)Math.Sin(rad));
                return float.IsFinite(result.X) && float.IsFinite(result.Y);
            }
            return false;
        }

        bool relative = s.StartsWith('@');
        if (relative)
        {
            if (!origin.HasValue) return false;
            s = s.Substring(1);
        }

        int comma = s.IndexOf(',');
        if (comma < 0)
        {
            return false;
        }
        if (!TryParseFloat(s.Substring(0, comma), out float x))
        {
            return false;
        }
        if (!TryParseFloat(s.Substring(comma + 1), out float y))
        {
            return false;
        }

        // 原版语义：x,y 与 @x,y 都相对 origin（origin 为空则绝对坐标）
        PointF basePt = origin ?? PointF.Empty;
        result = new PointF(basePt.X + x, basePt.Y + y);
        return float.IsFinite(result.X) && float.IsFinite(result.Y);
    }

    /// <summary>Positive distance along an already established pointer direction.</summary>
    public static bool TryParseDistance(string? text, PointF? origin, PointF pointer, out PointF result)
    {
        result = default;
        if (origin is not PointF a || text == null || !TryParseFloat(text, out float length) || length <= 0) return false;
        double dx = (double)pointer.X - a.X, dy = (double)pointer.Y - a.Y;
        double norm = Math.Sqrt(dx * dx + dy * dy);
        if (!double.IsFinite(norm) || norm <= 1e-6) return false;
        result = new PointF((float)(a.X + length * dx / norm), (float)(a.Y + length * dy / norm));
        return float.IsFinite(result.X) && float.IsFinite(result.Y) && result != a;
    }

    private static bool TryParseFloat(string s, out float v)
        => float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && float.IsFinite(v);
}
