using SkiaSharp;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Hatch;
using RapidDraft.Core.Rendering;

namespace RapidDraft.Core.Export;

/// <summary>Vector PDF on a bounded paper page, with paper-space stroke widths.</summary>
public static class PdfRenderer
{
    private const float PointsPerMm = 72f / 25.4f;

    public static void Render(ExportSceneDto dto, Stream output, PdfExportOptions? options=null)
    {
        options??=new PdfExportOptions();
        var pages=options.OnePagePerFrame && dto.Frames.Count>0
            ? dto.Frames.Select(frame=>PdfPageLayout.Fit(dto,options,frame.Bounds)).ToList()
            : new List<PdfPageLayout>{PdfPageLayout.Fit(dto,options)};
        using var document=SKDocument.CreatePdf(output);
        foreach(var page in pages)RenderPage(dto,document,page,options.OnePagePerFrame&&dto.Frames.Count>0,options.MonochromeLines);
        document.Close();
    }

    private static void RenderPage(ExportSceneDto dto,SKDocument document,PdfPageLayout layout,bool clipToFrame, bool monochromeLines)
    {
        var b=layout.Bounds;
        float modelToPaper=layout.Scale;
        SKCanvas canvas=document.BeginPage(layout.WidthMm*PointsPerMm,layout.HeightMm*PointsPerMm);
        try
        {
            canvas.Clear(SKColors.White);

            canvas.Translate(layout.OffsetX * PointsPerMm, layout.OffsetY * PointsPerMm);
            canvas.Scale(PointsPerMm * modelToPaper, -PointsPerMm * modelToPaper);
            canvas.Translate(-b.Left, -b.Bottom);
            if(clipToFrame){float pad=0.5f/modelToPaper;canvas.ClipRect(new SKRect(b.Left-pad,b.Top-pad,b.Right+pad,b.Bottom+pad));}

            foreach (ColorPlanTriangle t in dto.ColorPlans)
            {
                using var path = new SKPath();
                path.MoveTo(t.P1.X, t.P1.Y);
                path.LineTo(t.P2.X, t.P2.Y);
                path.LineTo(t.P3.X, t.P3.Y);
                path.Close();
                using var paint = new SKPaint
                {
                    Style = SKPaintStyle.Fill,
                    Color = new SKColor(t.R, t.G, t.B, t.A),
                    IsAntialias = true
                };
                canvas.DrawPath(path, paint);
            }

            foreach (ExportPolylineDto p in dto.Polylines)
            {
                DrawPolyline(canvas, p, modelToPaper, monochromeLines);
            }

            foreach (DimensionGeometry d in dto.Dimensions)
            {
                DrawDimension(canvas, d, modelToPaper);
            }

            foreach (TextItem t in dto.Texts)
            {
                DrawText(canvas, t.Position.X, t.Position.Y, t.Size, t.Value, t.Rotation);
            }

            using var thin = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                Color = SKColors.Black,
                StrokeWidth = Math.Max(0.05f, 0.13f) / modelToPaper,
                IsAntialias = true
            };
            using var fill = new SKPaint { Style = SKPaintStyle.Fill, Color = SKColors.Black, IsAntialias = true };
            foreach (LeaderItem l in dto.Leaders)
            {
                List<System.Drawing.PointF> pts = l.EffectivePoints;
                if (pts.Count < 2) continue;
                DrawPolyline(canvas, pts, thin);
                using var arrow = ArrowPath(pts[0], LeaderGeometry.ArrowDirection(l), LeaderGeometry.ArrowSize(l));
                canvas.DrawPath(arrow, fill);
                DrawText(canvas, pts[^1].X, pts[^1].Y, l.TextSize, l.Text, 0f);
            }

            using var hatchLine = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                Color = new SKColor(128, 128, 128),
                StrokeWidth = Math.Max(0.05f, 0.13f) / modelToPaper,
                IsAntialias = true
            };
            foreach (HatchItem h in dto.Hatches)
            {
                if(h.IsSolid)
                {
                    using var solid=new SKPaint{Color=new SKColor(128,128,128),Style=SKPaintStyle.Fill,IsAntialias=true};
                    foreach(var triangle in HatchRegionFinder.Triangles(h)){using var path=PolyPath(triangle);canvas.DrawPath(path,solid);}
                    continue;
                }
                foreach (HatchSegment s in h.Segments(1f))
                {
                    canvas.DrawLine(s.A.X, s.A.Y, s.B.X, s.B.Y, hatchLine);
                }
            }

            using var frameLine = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                Color = SKColors.Black,
                StrokeWidth = Math.Max(0.5f, 0.13f) / modelToPaper,
                IsAntialias = true
            };
            using var frameThin = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                Color = SKColors.Black,
                StrokeWidth = Math.Max(0.3f, 0.13f) / modelToPaper,
                IsAntialias = true
            };
            foreach (FrameItem f in dto.Frames)
            {
                canvas.DrawRect(f.Bounds.Left, f.Bounds.Top, f.Bounds.Width, f.Bounds.Height, frameLine);
                var title = FrameGeometry.Layout(f);
                var tb = title.Bounds;
                canvas.DrawRect(tb.Left,tb.Top,tb.Width,tb.Height,frameThin);
                foreach (var line in title.Lines) canvas.DrawLine(line.A.X,line.A.Y,line.B.X,line.B.Y,frameThin);
                foreach (var label in title.Labels) DrawText(canvas,label.Position.X,label.Position.Y,label.Size,label.Text,0f);
            }

            using var detailCircle = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                Color = SKColors.Black,
                StrokeWidth = Math.Max(0.15f, 0.13f) / modelToPaper,
                IsAntialias = true
            };
            using var detailContent = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                Color = SKColors.Black,
                StrokeWidth = Math.Max(0.2f, 0.13f) / modelToPaper,
                IsAntialias = true
            };
            foreach (DetailViewItem dv in dto.DetailViews)
            {
                DrawPolyline(canvas, dv.DestinationCircle(), detailCircle, true);
                if (dv.Caption.Length>0) DrawText(canvas,dv.CaptionPosition.X,dv.CaptionPosition.Y,dv.CaptionSize,dv.Caption,0f);
                foreach (RenderPolyline rp in dv.Content)
                {
                    DrawPolyline(canvas, rp.Points, detailContent, rp.Closed);
                }
            }
        }
        finally
        {
            document.EndPage();
        }
    }

    private static void DrawDimension(SKCanvas canvas, DimensionGeometry d, float modelToPaper)
    {
        using var thin = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            Color = SKColors.Black,
            StrokeWidth = Math.Max(0.05f, 0.13f) / modelToPaper,
            IsAntialias = true
        };
        foreach ((System.Drawing.PointF p1, System.Drawing.PointF p2) in d.Lines)
        {
            canvas.DrawLine(p1.X, p1.Y, p2.X, p2.Y, thin);
        }
        foreach (List<System.Drawing.PointF> arc in d.Arcs)
        {
            DrawPolyline(canvas, arc, thin);
        }

        using var fill = new SKPaint { Style = SKPaintStyle.Fill, Color = SKColors.Black, IsAntialias = true };
        foreach (List<System.Drawing.PointF> poly in d.Arrows)
        {
            using var arrow = PolyPath(poly);
            canvas.DrawPath(arrow, fill);
        }
        foreach ((System.Drawing.PointF pos, float rot, string text) in d.Texts)
        {
            DrawText(canvas, pos.X, pos.Y, d.TextSize, text, rot);
        }
    }

    private static void DrawPolyline(SKCanvas canvas, IReadOnlyList<System.Drawing.PointF> pts, SKPaint paint, bool closed = false)
    {
        if (pts.Count < 2)
        {
            return;
        }
        using var path = new SKPath();
        for (int i = 0; i < pts.Count; i++)
        {
            if (i == 0)
            {
                path.MoveTo(pts[i].X, pts[i].Y);
            }
            else
            {
                path.LineTo(pts[i].X, pts[i].Y);
            }
        }
        if (closed && pts.Count > 2) path.Close();
        canvas.DrawPath(path, paint);
    }

    private static SKPath PolyPath(IReadOnlyList<System.Drawing.PointF> poly)
    {
        var path = new SKPath();
        for (int i = 0; i < poly.Count; i++)
        {
            if (i == 0)
            {
                path.MoveTo(poly[i].X, poly[i].Y);
            }
            else
            {
                path.LineTo(poly[i].X, poly[i].Y);
            }
        }
        path.Close();
        return path;
    }

    private static void DrawText(SKCanvas canvas, float x, float y, float size, string value, float rotationRad)
    {
        using var font = DrawingTypography.CreateFont(size);
        using var text = new SKPaint { Color = SKColors.Black, IsAntialias = true };
        float deg = rotationRad * 180f / MathF.PI;
        canvas.Save();
        canvas.Translate(x, y);
        canvas.RotateDegrees(deg);
        canvas.Scale(1f, -1f);
        var metrics = font.Metrics;
        canvas.DrawText(value, 0f, -(metrics.Ascent + metrics.Descent) / 2f, SKTextAlign.Center, font, text);
        canvas.Restore();
    }

    private static SKPath ArrowPath(System.Drawing.PointF tip, System.Drawing.PointF dir, float size)
    {
        var poly = DimensionGeometry.FilledArrow(tip, dir, size);
        var path = new SKPath();
        for (int i = 0; i < poly.Count; i++)
        {
            var p = poly[i];
            if (i == 0)
            {
                path.MoveTo(p.X, p.Y);
            }
            else
            {
                path.LineTo(p.X, p.Y);
            }
        }
        path.Close();
        return path;
    }

    private static SKColor PaperColor(ExportPolylineDto p, bool monochrome)
    {
        ExportLayerInfo.TryRgb(p.ColorHex, out byte r, out byte g, out byte b);
        // Paper and dark canvas have different backgrounds. Default to black linework;
        // keep explicit fade and colour-plan fills unchanged.
        if (monochrome) r = g = b = 0;
        return new SKColor(r, g, b, (byte)Math.Clamp(Math.Round(p.Fade * 2.55), 0, 255));
    }

    private static void DrawPolyline(SKCanvas canvas, ExportPolylineDto p, float modelToPaper, bool monochromeLines)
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
            Color = PaperColor(p, monochromeLines),
            StrokeWidth = Math.Max(p.Width, 0.18f) / modelToPaper,
            IsAntialias = true,
            StrokeJoin = SKStrokeJoin.Round
        };

        if (p.Dashed)
        {
            using var dash = SKPathEffect.CreateDash(new float[] { 2f / modelToPaper, 1f / modelToPaper }, 0f);
            paint.PathEffect = dash;
            canvas.DrawPath(path, paint);
        }
        else
        {
            canvas.DrawPath(path, paint);
        }
    }
}
