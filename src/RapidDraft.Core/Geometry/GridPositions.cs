namespace RapidDraft.Core.Geometry;

public static class GridPositions
{
    public static IEnumerable<float> Visible(double min, double max, double spacing)
    {
        if (!(spacing > 0) || !double.IsFinite(spacing) || min > max) yield break;
        double first = Math.Ceiling(min / spacing), last = Math.Floor(max / spacing);
        if (!double.IsFinite(first) || !double.IsFinite(last) || Math.Abs(first) > 9e15 || last - first >= 2048)
            yield break;
        float previous = float.NegativeInfinity;
        for (long i = (long)first; i <= last; i++)
        {
            float position = (float)(i * spacing);
            if (position <= previous || !float.IsFinite(position)) continue;
            yield return position;
            previous = position;
        }
    }
}
