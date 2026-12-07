using System.Drawing;
using System.Globalization;

namespace RapidDraft.Core.Geometry;

/// <summary>
/// 数值输入解析（对齐原版 DrawingNumericInput.TryPoint）：
/// 支持 `x,y`（绝对）、`@x,y`（相对 origin）、`len&lt;angle`（极坐标，角度制）。
/// 全角逗号「，」与全角小于号「＜」归一化。
/// </summary>
public static class NumericInput
{
    public static bool TryParsePoint(string? text, PointF origin, out PointF result)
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
            if (TryParseFloat(s.Substring(0, lt), out float len)
                && TryParseFloat(s.Substring(lt + 1), out float deg)
                && len >= 0f)
            {
                double rad = deg * Math.PI / 180.0;
                result = new PointF(origin.X + len * (float)Math.Cos(rad), origin.Y + len * (float)Math.Sin(rad));
                return true;
            }
            return false;
        }

        bool relative = s.StartsWith('@');
        if (relative)
        {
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
        result = relative ? new PointF(origin.X + x, origin.Y + y) : new PointF(x, y);
        return true;
    }

    private static bool TryParseFloat(string s, out float v)
        => float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
}
