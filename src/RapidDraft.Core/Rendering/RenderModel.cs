using System.Drawing;
using RapidDraft.Core.Document;
using RapidDraft.Core.Geometry;

namespace RapidDraft.Core.Rendering;

/// <summary>文档模型 → 可渲染模型的组装结果。无任何 SkiaSharp/WPF 依赖。</summary>
public sealed class RenderModel
{
    public List<RenderPolyline> Polylines { get; } = new List<RenderPolyline>();

    /// <summary>彩色平面三角形（顶视图投影）。</summary>
    public List<ColorPlanTriangle> ColorPlans { get; } = new List<ColorPlanTriangle>();

    /// <summary>全部轮廓的总包围盒；空文档为 <see cref="RectangleF.Empty"/>。</summary>
    public RectangleF Bounds { get; private set; } = RectangleF.Empty;

    public static RenderModel From(ContourDocument document)
    {
        var model = new RenderModel();
        bool hasBounds = false;
        float minX = 0, minY = 0, maxX = 0, maxY = 0;

        void Include(PointF p)
        {
            if (!hasBounds)
            {
                minX = maxX = p.X;
                minY = maxY = p.Y;
                hasBounds = true;
            }
            else
            {
                minX = Math.Min(minX, p.X);
                minY = Math.Min(minY, p.Y);
                maxX = Math.Max(maxX, p.X);
                maxY = Math.Max(maxY, p.Y);
            }
        }

        foreach (ContourPolyline poly in document.Polylines)
        {
            List<PointF> pts = Polyline.Normalize(poly.Points, poly.Closed);
            if (pts.Count < 2)
            {
                continue;
            }
            model.Polylines.Add(new RenderPolyline
            {
                ObjectId = poly.ObjectId,
                View = poly.View,
                Closed = poly.Closed,
                HiddenLine = poly.HiddenLine,
                Points = pts
            });
            foreach (PointF p in pts)
            {
                Include(p);
            }
        }

        foreach (ColorPlanAsset asset in document.ColorPlanAssets)
        {
            foreach (ColorPlanTriangle t in ColorPlan2D.Build(asset))
            {
                model.ColorPlans.Add(t);
                Include(t.P1);
                Include(t.P2);
                Include(t.P3);
            }
        }

        if (hasBounds)
        {
            model.Bounds = RectangleF.FromLTRB(minX, minY, maxX, maxY);
        }
        return model;
    }
}
