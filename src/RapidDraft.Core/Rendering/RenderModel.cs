using System.Drawing;
using RapidDraft.Core.Document;
using RapidDraft.Core.Geometry;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Export;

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
        if (!string.Equals(document.Unit, "mm", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("仅支持毫米模型，请先将源数据转换为 mm。");
        var model = new RenderModel();

        // 1) 按视图分组
        var groups = new Dictionary<string, List<RenderPolyline>>(StringComparer.Ordinal);
        int sourceIndex = 0;
        foreach (ContourPolyline poly in document.Polylines)
        {
            if (poly?.ObjectId == null || poly.Points == null ||
                poly.Points.Any(p => p == null || p.Length < 2 || !float.IsFinite(p[0]) || !float.IsFinite(p[1])))
                throw new InvalidDataException($"轮廓 {sourceIndex + 1} 含无效坐标。");
            string pathId = "source-path-" + sourceIndex++;
            List<PointF> pts = Polyline.Normalize(poly.Points, poly.Closed);
            if (pts.Count < 2)
            {
                continue;
            }
            string view = string.IsNullOrWhiteSpace(poly.View) ? "顶视图" : poly.View;
            if (!groups.TryGetValue(view, out List<RenderPolyline>? list))
            {
                list = new List<RenderPolyline>();
                groups[view] = list;
            }
            list.Add(new RenderPolyline
            {
                ObjectId = poly.ObjectId,
                PathId = pathId,
                View = view,
                Closed = poly.Closed,
                HiddenLine = poly.HiddenLine,
                Points = pts
            });
        }

        // 2) 视图顺序：顶视图、前视图、左视图，其余按名称
        var order = new List<string>();
        foreach (string v in OrthographicViews.Standard)
        {
            if (groups.ContainsKey(v))
            {
                order.Add(v);
            }
        }
        foreach (string v in groups.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            if (!order.Contains(v))
            {
                order.Add(v);
            }
        }

        // 3) 计算各视图包围盒 + 最大高度（用于间距）
        var viewBounds = new Dictionary<string, RectangleF>(StringComparer.Ordinal);
        float maxHeight = 0f;
        foreach (string v in order)
        {
            RectangleF b = BoundsOf(groups[v]);
            viewBounds[v] = b;
            maxHeight = Math.Max(maxHeight, b.Height);
        }
        float gap = Math.Max(200f, maxHeight * 0.6f);

        // 4) 横向排版：每个视图左上角对齐到 (xOffset, 0)
        float xOffset = 0f;
        float topViewOffX = 0f;
        float topViewOffY = 0f;
        bool hasBounds = false;
        float minX = 0, minY = 0, maxX = 0, maxY = 0;

        void Include(float x, float y)
        {
            if (!hasBounds)
            {
                minX = maxX = x;
                minY = maxY = y;
                hasBounds = true;
            }
            else
            {
                minX = Math.Min(minX, x);
                minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x);
                maxY = Math.Max(maxY, y);
            }
        }

        foreach (string v in order)
        {
            RectangleF b = viewBounds[v];
            float offX = xOffset - b.Left;
            float offY = -b.Top;
            foreach (RenderPolyline rp in groups[v])
            {
                for (int i = 0; i < rp.Points.Count; i++)
                {
                    PointF p = rp.Points[i];
                    rp.Points[i] = new PointF(p.X + offX, p.Y + offY);
                    Include(rp.Points[i].X, rp.Points[i].Y);
                }
                model.Polylines.Add(rp);
            }
            if (v == "顶视图")
            {
                topViewOffX = offX;
                topViewOffY = offY;
            }
            xOffset += b.Width + gap;
        }

        // 5) 彩色平面随顶视图一起偏移
        foreach (ColorPlanAsset asset in document.ColorPlanAssets)
        {
            foreach (ColorPlanTriangle t in ColorPlan2D.Build(asset))
            {
                var shifted = new ColorPlanTriangle(
                    new PointF(t.P1.X + topViewOffX, t.P1.Y + topViewOffY),
                    new PointF(t.P2.X + topViewOffX, t.P2.Y + topViewOffY),
                    new PointF(t.P3.X + topViewOffX, t.P3.Y + topViewOffY),
                    t.R, t.G, t.B, t.A);
                model.ColorPlans.Add(shifted);
                Include(shifted.P1.X, shifted.P1.Y);
                Include(shifted.P2.X, shifted.P2.Y);
                Include(shifted.P3.X, shifted.P3.Y);
            }
        }

        if (hasBounds)
        {
            model.Bounds = RectangleF.FromLTRB(minX, minY, maxX, maxY);
        }
        return model;
    }

    /// <summary>Apply edits after view layout, without reflowing other views.</summary>
    public RenderModel WithEdits(CanvasScene? scene)
    {
        if (scene == null || !scene.HasGeometryEdits()) return this;
        var result = new RenderModel();
        foreach (var path in Polylines)
        {
            if (scene.PathEdits.TryGetValue(path.PathId, out var replacement))
            {
                if (replacement != null) result.Polylines.Add(replacement);
            }
            else result.Polylines.Add(path);
        }
        result.Polylines.AddRange(scene.DrawnPaths);
        result.ColorPlans.AddRange(ColorPlans);
        var points = result.Polylines.SelectMany(p => p.BoundsPoints())
            .Concat(result.ColorPlans.SelectMany(t => new[] { t.P1, t.P2, t.P3 }));
        bool any = false;
        float x0 = 0, y0 = 0, x1 = 0, y1 = 0;
        foreach (PointF p in points)
        {
            if (!any) { x0 = x1 = p.X; y0 = y1 = p.Y; any = true; }
            else { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
        }
        if (any) result.Bounds = RectangleF.FromLTRB(x0, y0, x1, y1);
        return result;
    }

    public RenderModel VisibleLayers(CanvasScene? scene,IReadOnlyList<ExportLayerInfo> layers)
    {
        if(scene==null||!layers.Any(l=>!l.Visible))return this;
        var result=new RenderModel();
        result.Polylines.AddRange(Polylines.Where(p=>LayerLibrary.Resolve(p,scene,layers)?.Visible!=false));
        result.ColorPlans.AddRange(ColorPlans);
        var points=result.Polylines.SelectMany(p=>p.BoundsPoints()).Concat(ColorPlans.SelectMany(t=>new[]{t.P1,t.P2,t.P3})).ToList();
        if(points.Count>0)result.Bounds=RectangleF.FromLTRB(points.Min(p=>p.X),points.Min(p=>p.Y),points.Max(p=>p.X),points.Max(p=>p.Y));
        return result;
    }

    private static RectangleF BoundsOf(List<RenderPolyline> polylines)
    {
        bool has = false;
        float minX = 0, minY = 0, maxX = 0, maxY = 0;
        foreach (RenderPolyline rp in polylines)
        {
            foreach (PointF p in rp.Points)
            {
                if (!has)
                {
                    minX = maxX = p.X;
                    minY = maxY = p.Y;
                    has = true;
                }
                else
                {
                    minX = Math.Min(minX, p.X);
                    minY = Math.Min(minY, p.Y);
                    maxX = Math.Max(maxX, p.X);
                    maxY = Math.Max(maxY, p.Y);
                }
            }
        }
        return has ? RectangleF.FromLTRB(minX, minY, maxX, maxY) : RectangleF.Empty;
    }
}
