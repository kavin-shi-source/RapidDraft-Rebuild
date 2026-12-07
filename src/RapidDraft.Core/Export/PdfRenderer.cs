using SkiaSharp;

namespace RapidDraft.Core.Export;

/// <summary>本地 PDF 渲染器：SkiaSharp SKDocument.CreatePdf，毫米 → 磅（72/25.4），模型 Y 轴向上翻转。</summary>
public static class PdfRenderer
{
    private const float PointsPerMm = 72f / 25.4f;

    public static void Render(ExportSceneDto dto, Stream output)
    {
        var b = dto.Bounds;
        float pageW = b.Width * PointsPerMm;
        float pageH = b.Height * PointsPerMm;

        var document = SKDocument.CreatePdf(output);
        SKCanvas canvas = document.BeginPage(pageW, pageH);
        try
        {
            canvas.Clear(SKColors.White);

            float minX = b.Left;
            float maxY = b.Bottom;
            canvas.Translate(-minX * PointsPerMm, maxY * PointsPerMm);
            canvas.Scale(PointsPerMm, -PointsPerMm);

            foreach (ExportPolylineDto p in dto.Polylines)
            {
                DrawPolyline(canvas, p);
            }
        }
        finally
        {
            document.EndPage();
        }
        document.Close();
    }

    private static void DrawPolyline(SKCanvas canvas, ExportPolylineDto p)
    {
        using var path = new SKPath();
        for (int i = 0; i < p.Points.Count; i++)
        {
            var pt = p.Points[i];
            if (i == 0)
            {
                path.MoveTo(pt.X, pt.Y);
            }
            else
            {
                path.LineTo(pt.X, pt.Y);
            }
        }
        if (p.Closed && p.Points.Count > 2)
        {
            path.Close();
        }

        using var paint = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            Color = SKColors.Black,
            StrokeWidth = p.Width,
            IsAntialias = true,
            StrokeJoin = SKStrokeJoin.Round
        };

        if (p.Dashed)
        {
            using var dash = SKPathEffect.CreateDash(new float[] { p.Width * 2f, p.Width * 1.5f }, 0f);
            paint.PathEffect = dash;
            canvas.DrawPath(path, paint);
        }
        else
        {
            canvas.DrawPath(path, paint);
        }
    }
}
