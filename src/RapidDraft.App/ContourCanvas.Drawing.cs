using System.Windows.Input;
using RapidDraft.Core.Geometry;
using RapidDraft.Core.Rendering;
using SkiaSharp;
using DrawingPoint = System.Drawing.PointF;
using DrawingRect = System.Drawing.RectangleF;

namespace RapidDraft.App;

public partial class ContourCanvas
{
    private readonly List<DrawingPoint> _drawingPoints = new();
    private readonly List<(RenderPolyline Path, string? Layer)> _clipboardPaths = new();
    private DrawingPoint _clipboardOrigin;
    private bool _orthoEnabled;
    public event Action<string>? DrawingStatus;
    public bool OrthoEnabled => _orthoEnabled;

    public void SetOrtho(bool value) => _orthoEnabled = value;

    public bool TryDirectionalInput(string text, out DrawingPoint point)
    {
        point = default;
        if (_tool is not (CanvasTool.DrawLine or CanvasTool.DrawPolyline or CanvasTool.MovePaths or CanvasTool.CopyPaths)) return false;
        if (CommandOrigin is not DrawingPoint origin) return false;
        var direction = _orthoEnabled ? Orthogonal(origin, _dimCursor) : _dimCursor;
        return NumericInput.TryParseDistance(text, origin, direction, out point);
    }

    public RenderModel EffectiveModel => _model ?? new RenderModel();

    private SnapIndex _snapIndex = new(Array.Empty<RenderPolyline>());

    private void RefreshGeometry()
    {
        RefreshLayerIndex();
        _model = (_sourceModel ?? new RenderModel()).WithEdits(_scene).VisibleLayers(_scene,ActiveLayers);
        _snapIndex = new SnapIndex(_model.Polylines);
        var allowed=_model.Polylines.Where(p=>!IsLocked(p)).Select(p=>p.PathId).ToHashSet();
        _selection.RemoveWhere(id=>!allowed.Contains(id));
        DrawingLayersChanged?.Invoke();
        _bounds = _model.Bounds;
        RebuildPaths();
        _sk.InvalidateVisual();
    }

    private List<RenderPolyline> SelectedPaths() =>
        _model?.Polylines.Where(path => _selection.Contains(path.PathId) && !IsLocked(path)).ToList() ?? new();

    private bool IsDrawingTool() => _tool is CanvasTool.DrawLine or CanvasTool.DrawPolyline or
        CanvasTool.DrawRectangle or CanvasTool.DrawCircle or CanvasTool.DrawEllipse or CanvasTool.DrawArc or
        CanvasTool.RotatePaths or CanvasTool.MirrorPaths or CanvasTool.OffsetPath or CanvasTool.TrimPath or CanvasTool.ExtendPath or CanvasTool.StretchPath or
        CanvasTool.MovePaths or CanvasTool.CopyPaths or CanvasTool.PastePaths;

    public bool CanStartDrawingTool(CanvasTool tool) => tool switch
    {
        CanvasTool.MovePaths or CanvasTool.CopyPaths or CanvasTool.RotatePaths or CanvasTool.MirrorPaths => SelectedPaths().Count > 0,
        CanvasTool.OffsetPath or CanvasTool.TrimPath or CanvasTool.ExtendPath or CanvasTool.StretchPath => SelectedPaths().Count == 1 && PathEditingOperations.IsLine(SelectedPaths()[0]),
        CanvasTool.PastePaths => _clipboardPaths.Count > 0,
        _ => true
    };

    public int AppendProjection(RenderModel model)
    {
        if(model.Polylines.Count==0)return 0;
        var allLayers = ActiveLayers.Select(layer => layer.Clone()).ToList();
        foreach (var layer in allLayers) layer.Visible = true;
        var snapshot = _scene.Clone();
        snapshot.LayerDefinitions = allLayers;
        var occupied = RapidDraft.Core.Export.ExportSceneDto.From(_sourceModel ?? new RenderModel(), snapshot, _dimensionStyle, allLayers);
        var full = occupied.BoundsIncludingDimensions();
        bool hasContent = occupied.Polylines.Count + occupied.ColorPlans.Count + occupied.Frames.Count +
            occupied.DetailViews.Count + occupied.Dimensions.Count + occupied.Texts.Count +
            occupied.Hatches.Count + occupied.Leaders.Count > 0;
        float gap = Math.Max(500f, Math.Max(full.Width, model.Bounds.Width) * 0.05f);
        float dx = hasContent ? full.Right + gap - model.Bounds.Left : 0;
        float dy = hasContent ? full.Top - model.Bounds.Top : 0;
        string batch="追加-"+Guid.NewGuid().ToString("N")[..8];
        var paths=model.Polylines.Select(p=>DrawingPathEditor.Translated(p,dx,dy)).ToList();
        if(paths.Any(p=>p==null))return 0;
        PushUndo();
        foreach(var candidate in paths)
        {
            var p=candidate!;
            string objectId=batch+":"+p.ObjectId;
            var copy=DrawingPathEditor.Copy(_scene,p,null);
            copy.ObjectId=objectId;copy.View=batch+" · "+p.View;
        }
        RefreshGeometry();return paths.Count;
    }

    public bool CopyGeometryToClipboard()
    {
        var paths = SelectedPaths();
        if (paths.Count == 0) return false;
        _clipboardPaths.Clear();
        _clipboardPaths.AddRange(paths.Select(p => (p.Clone(), DrawingPathEditor.LayerOf(_scene, p))));
        var box = PolyBounds(paths.SelectMany(p => p.Points).ToList());
        _clipboardOrigin = new DrawingPoint(box.Left, box.Top);
        return true;
    }

    public bool FinishDrawingPolyline(bool closed)
    {
        if (_tool != CanvasTool.DrawPolyline) return false;
        var path = DrawingPathEditor.Create(_drawingPoints, closed);
        if (path == null)
        {
            DrawingStatus?.Invoke("折线点数不足，未提交。");
            return false;
        }
        CommitDrawnPath(path);
        return true;
    }

    private void CommitDrawnPath(RenderPolyline path)
    {
        PushUndo();
        _scene.DrawnPaths.Add(path);
        _drawingPoints.Clear();
        _snap = null;
        RefreshGeometry();
        DrawingStatus?.Invoke("已绘制图元。可继续绘图，Esc 退出。");
    }

    private void HandleDrawingPoint(DrawingPoint point)
    {
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y)) return;
        _dimCursor = point;
        if (IsLineEditTool()) { HandleLineEdit(point); return; }
        if (_tool == CanvasTool.PastePaths)
        {
            CommitTransform(_clipboardPaths, _clipboardOrigin, point, true);
            return;
        }
        if (_drawingPoints.Count > 0 && _drawingPoints[^1] == point) return;
        if (_tool == CanvasTool.DrawPolyline)
        {
            _drawingPoints.Add(point);
            _sk.InvalidateVisual();
            return;
        }
        if (_drawingPoints.Count == 0)
        {
            _drawingPoints.Add(point);
            _sk.InvalidateVisual();
            return;
        }
        var first = _drawingPoints[0];
        if (_tool == CanvasTool.DrawArc)
        {
            if (_drawingPoints.Count == 1) { _drawingPoints.Add(point); _sk.InvalidateVisual(); return; }
            var arc = DrawingPathEditor.Arc(first, _drawingPoints[1], point);
            if (arc != null) CommitDrawnPath(arc);
            else DrawingStatus?.Invoke("三点共线或圆弧无效，请重新选择终点。");
            return;
        }
        if (_tool is CanvasTool.RotatePaths or CanvasTool.MirrorPaths)
        {
            var targets = SelectedPaths();
            var transformed = targets.Select(p => TransformForTool(p, first, point)).ToList();
            if (transformed.Count == 0 || transformed.Any(p => p == null)) return;
            PushUndo();
            foreach (var transformedPath in transformed) DrawingPathEditor.Replace(_scene, transformedPath!);
            _drawingPoints.Clear(); _snap = null; RefreshGeometry();
            DrawingStatus?.Invoke("已变换选中轮廓，请复核关联标注。");
            return;
        }
        if (_tool is CanvasTool.MovePaths or CanvasTool.CopyPaths)
        {
            var targets = SelectedPaths().Select(p => (p, DrawingPathEditor.LayerOf(_scene, p))).ToList();
            CommitTransform(targets, first, point, _tool == CanvasTool.CopyPaths);
            return;
        }
        var path = BuildDrawingPath(first, point);
        if (path != null) CommitDrawnPath(path);
    }

    private RenderPolyline? TransformForTool(RenderPolyline path, DrawingPoint a, DrawingPoint b) => _tool switch
    {
        CanvasTool.RotatePaths => DrawingPathEditor.Rotated(path,a,Math.Atan2((double)b.Y-a.Y,(double)b.X-a.X)),
        CanvasTool.MirrorPaths => DrawingPathEditor.Mirrored(path,a,b),
        _ => DrawingPathEditor.Translated(path,b.X-a.X,b.Y-a.Y)
    };

    private RenderPolyline? BuildDrawingPath(DrawingPoint a, DrawingPoint b) => _tool switch
    {
        CanvasTool.DrawLine => DrawingPathEditor.Create(new[] { a, b }, false),
        CanvasTool.DrawRectangle => DrawingPathEditor.Rectangle(a, b),
        CanvasTool.DrawCircle => DrawingPathEditor.Ellipse(a, Distance(a,b), Distance(a,b)),
        CanvasTool.DrawEllipse => DrawingPathEditor.Ellipse(a, Math.Abs(b.X-a.X), Math.Abs(b.Y-a.Y)),
        _ => null
    };

    private void CommitTransform(IEnumerable<(RenderPolyline Path, string? Layer)> paths,
        DrawingPoint origin, DrawingPoint destination, bool copy)
    {
        float dx = destination.X - origin.X, dy = destination.Y - origin.Y;
        var candidates = paths.Select(p => (Path: DrawingPathEditor.Translated(p.Path, dx, dy), p.Layer)).ToList();
        if (candidates.Count == 0 || candidates.Any(p => p.Path == null)) return;
        PushUndo();
        var selection = new List<string>();
        var objectIds = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var candidate in candidates)
        {
            var path = candidate.Path!;
            if (copy) path = DrawingPathEditor.Copy(_scene, path, candidate.Layer, objectIds);
            else DrawingPathEditor.Replace(_scene, path);
            selection.Add(path.PathId);
        }
        _selection.Clear();
        foreach (string id in selection) _selection.Add(id);
        _drawingPoints.Clear();
        _snap = null;
        RefreshGeometry();
        DrawingStatus?.Invoke(copy ? "已复制图元。" : "已移动图元。已有标注和填充不会自动关联更新，请复核。");
    }

    private void DrawDrawingPreview(SKCanvas canvas)
    {
        if (!IsDrawingTool()) return;
        using var paint = new SKPaint { Color = new SKColor(93, 215, 177), Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.2f / _zoom, IsAntialias = true };
        if (IsLineEditTool())
        {
            DrawPath(PreviewLineEdit(_dimCursor));
            return;
        }
        if (_tool == CanvasTool.PastePaths)
        {
            foreach (var entry in _clipboardPaths)
                DrawPath(DrawingPathEditor.Translated(entry.Path, _dimCursor.X - _clipboardOrigin.X, _dimCursor.Y - _clipboardOrigin.Y));
            return;
        }
        if (_drawingPoints.Count == 0) return;
        var first = _drawingPoints[0];
        if (_tool is CanvasTool.MovePaths or CanvasTool.CopyPaths or CanvasTool.RotatePaths or CanvasTool.MirrorPaths)
        {
            foreach (var path in SelectedPaths()) DrawPath(TransformForTool(path,first,_dimCursor));
        }
        else if (_tool == CanvasTool.DrawArc)
        {
            if (_drawingPoints.Count == 2) DrawPath(DrawingPathEditor.Arc(first,_drawingPoints[1],_dimCursor));
            else DrawPolyline(canvas,new[] {first,_dimCursor},paint);
        }
        else if (_tool == CanvasTool.DrawPolyline)
            DrawPolyline(canvas, _drawingPoints.Append(_dimCursor).ToList(), paint);
        else DrawPath(BuildDrawingPath(first, _dimCursor));

        void DrawPath(RenderPolyline? path)
        {
            if (path == null || path.Points.Count < 2) return;
            using var sk = new SKPath();
            sk.MoveTo(path.Points[0].X, path.Points[0].Y);
            foreach (var p in path.Points.Skip(1)) sk.LineTo(p.X, p.Y);
            if (path.Closed) sk.Close();
            canvas.DrawPath(sk, paint);
        }
    }

    private static DrawingPoint Orthogonal(DrawingPoint origin, DrawingPoint point) =>
        Math.Abs(point.X - origin.X) >= Math.Abs(point.Y - origin.Y)
            ? new DrawingPoint(point.X, origin.Y) : new DrawingPoint(origin.X, point.Y);

    private static bool PathIntersects(RenderPolyline path, DrawingRect window)
    {
        bool Contains(DrawingPoint p) => p.X >= window.Left && p.X <= window.Right && p.Y >= window.Top && p.Y <= window.Bottom;
        if (path.Points.Any(Contains)) return true;
        int count = path.Closed ? path.Points.Count : path.Points.Count - 1;
        for (int i=0;i<count;i++)
        {
            var a=path.Points[i]; var b=path.Points[(i+1)%path.Points.Count];
            double lo=0,hi=1,dx=(double)b.X-a.X,dy=(double)b.Y-a.Y;
            if (Clip(-dx,a.X-window.Left) && Clip(dx,window.Right-a.X) &&
                Clip(-dy,a.Y-window.Top) && Clip(dy,window.Bottom-a.Y)) return true;
            bool Clip(double p,double q)
            {
                if (p==0) return q>=0;
                double t=q/p;
                if (p<0) lo=Math.Max(lo,t); else hi=Math.Min(hi,t);
                return lo<=hi;
            }
        }
        return false;
    }
}
