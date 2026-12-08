using System.Drawing;

namespace RapidDraft.Core.Annotation;

public sealed record FrameTitleLayout(RectangleF Bounds, List<(PointF A, PointF B)> Lines,
    List<(PointF Position, float Size, string Text)> Labels);

public static class FrameGeometry
{
    /// <summary>Shared title-block geometry in Y-up model coordinates.</summary>
    public static FrameTitleLayout Layout(FrameItem frame)
    {
        if (!frame.Structured)
        {
            var legacy = TitleBlock(frame.Bounds);
            return new(legacy, new(), new() { (new PointF(legacy.Left + legacy.Width / 2, legacy.Top + legacy.Height / 2),
                TitleTextSize(legacy), frame.Title) });
        }
        var b = frame.Bounds;
        float width = b.Width * 0.46f, height = b.Height * 0.18f;
        var block = RectangleF.FromLTRB(b.Right - width, b.Top, b.Right, b.Top + height);
        float row = height / 4, middle = block.Left + width / 2;
        var lines = new List<(PointF A, PointF B)>();
        var labels = new List<(PointF Position, float Size, string Text)>();
        for (int i = 1; i <= 3; i++)
        {
            float y = block.Top + row * i;
            lines.Add((new PointF(block.Left,y),new PointF(block.Right,y)));
        }
        lines.Add((new PointF(middle,block.Top),new PointF(middle,block.Top+2*row)));
        Label(frame.Title, block.Left, block.Right, 3);
        Label(frame.DrawingName, block.Left, block.Right, 2);
        Label("图号 " + frame.SheetNumber, block.Left, middle, 1);
        Label("比例 " + frame.ScaleNote, middle, block.Right, 1);
        Label("设计 " + frame.Designer, block.Left, middle, 0);
        Label("日期 " + frame.Date, middle, block.Right, 0);
        return new(block,lines,labels);

        void Label(string value,float left,float right,int index)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            float size = Math.Min(row * 0.53f, (right - left) * 0.9f / Math.Max(1,value.Length));
            if (size > 0) labels.Add((new PointF((left+right)/2,block.Top+(index+0.5f)*row),size,value));
        }
    }

    /// <summary>Reserve a bottom strip so a new structured title block does not cover its content.</summary>
    public static RectangleF Around(RectangleF content, float margin)
    {
        float bodyHeight = content.Height + 2*margin;
        float titleHeight = bodyHeight * 0.18f / 0.82f;
        return RectangleF.FromLTRB(content.Left-margin,content.Top-margin-titleHeight,
            content.Right+margin,content.Bottom+margin);
    }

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
