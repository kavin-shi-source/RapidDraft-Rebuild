using System.Drawing;

namespace RapidDraft.Core.Annotation;

public static class FrameGeometry
{
    /// <summary>标题栏：图框右下角的一个矩形。</summary>
    public static RectangleF TitleBlock(RectangleF frame)
    {
        float w = Math.Min(400f, frame.Width * 0.4f);
        float h = Math.Min(120f, frame.Height * 0.15f);
        return RectangleF.FromLTRB(frame.Right - w, frame.Bottom - h, frame.Right, frame.Bottom);
    }

    /// <summary>标题文字字号（随标题栏高度）。</summary>
    public static float TitleTextSize(RectangleF titleBlock)
    {
        return Math.Min(60f, titleBlock.Height * 0.4f);
    }
}
