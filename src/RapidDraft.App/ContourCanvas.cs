using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Document;
using RapidDraft.Core.Geometry;
using RapidDraft.Core.Export;
using RapidDraft.Core.Hatch;
using RapidDraft.Core.Rendering;
using RapidDraft.Core.Settings;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using SkiaSharp.Views.WPF;
using DrawingPoint = System.Drawing.PointF;
using DrawingRect = System.Drawing.RectangleF;

namespace RapidDraft.App;

public enum CanvasTool
{
    Select,
    DrawLine,
    DrawPolyline,
    DrawRectangle,
    DrawCircle,
    DrawEllipse,
    DrawArc,
    RotatePaths,
    MirrorPaths,
    OffsetPath,
    TrimPath,
    ExtendPath,
    StretchPath,
    MovePaths,
    CopyPaths,
    PastePaths,
    Dimension,
    HorizontalDimension,
    VerticalDimension,
    ContinuousDimension,
    Radius,
    Diameter,
    Angle,
    ArcLength,
    Text,
    Leader,
    Hatch,
    DetailView
}

/// <summary>
/// 核心画布：一个可命中测试的 Grid 内嵌 SKElement（SkiaSharp GL 表面）。
/// 渲染导入轮廓 + 用户标注（尺寸），支持选择/标注两种工具、缩放/平移/适配视图、点选/框选、网格。
/// 坐标系：模型 Y 轴向上（CAD 约定），屏幕 Y 向下，视口矩阵做 Y 翻转。
/// </summary>
public partial class ContourCanvas : Grid
{
    private const float DefaultTextSize = 140f;

    private static readonly SKColor BackgroundColor = new SKColor(27, 27, 30);
    private static readonly SKColor SelectionColor = new SKColor(98, 149, 255);
    private static readonly SKColor SelectionFill = new SKColor(98, 149, 255, 40);

    private readonly SKElement _sk;
    private RenderModel? _model;
    private RenderModel? _sourceModel;
    private readonly List<SKPath> _paths = new();
    private readonly List<bool> _hidden = new();
    private readonly List<bool> _closed = new();
    private readonly List<string> _ids = new();
    private DrawingRect _bounds = DrawingRect.Empty;

    private CanvasScene _scene = new();
    private readonly LinkedList<(CanvasScene Scene, long Cost, long Revision)> _undo = new();
    private long _nextRevision;
    internal long Revision { get; private set; }
    internal event Action? RevisionChanged;

    private void SetRevision(long revision)
    {
        _pickCandidates.Clear();
        Revision = revision;
        RevisionChanged?.Invoke();
    }
    private long _historyBytes;
    private const long UndoBudget = 128L * 1024 * 1024;

    // The source model is replaced wholesale. Only scene edits are mutable.
    internal Task<ExportSceneDto> CaptureExportAsync()
    {
        var source = _sourceModel ?? new RenderModel();
        var scene = _scene.Clone();
        var style = _dimensionStyle.Copy();
        var defaults = _defaultLayers.Select(layer => layer.Clone()).ToList();
        return Task.Run(() => ExportSceneDto.From(source, scene, style, defaults));
    }

    private void Remember(CanvasScene scene)
    {
        long cost = scene.EstimateHistoryBytes();
        _undo.AddLast((scene, cost, Revision));
        _historyBytes += cost;
        // Always retain the newest undo, even for a single oversized scene.
        while (_undo.Count > 1 && (_historyBytes > UndoBudget || _undo.Count > 200))
        {
            _historyBytes -= _undo.First!.Value.Cost;
            _undo.RemoveFirst();
        }
    }
    private readonly Stack<(CanvasScene Scene, long Revision)> _redo = new();
    private DimensionStyle _dimensionStyle = new();

    private float _zoom = 1f;
    private float _panX;
    private float _panY;
    private bool _gridVisible;
    private AppearanceSettings _appearance = new();
    private readonly HashSet<string> _selection = new();
    private readonly HashSet<string> _selectedItems = new();
    private readonly SKPathEffect _dashEffect;

    private CanvasTool _tool = CanvasTool.Select;

    // 标注交互状态
    private readonly List<DrawingPoint> _dimPoints = new();
    private string _dimKind = "Aligned";
    private DrawingPoint _dimCursor;
    private readonly List<DrawingPoint> _leaderPoints = new();
    private DrawingPoint? _contLast;
    private DrawingPoint? _contSecond;
    private DrawingPoint? _contBaseline;
    private string _contKind = "Horizontal";
    private DrawingPoint? _detailCenter;
    private float _detailRadius;
    private float _detailFactor = 2f;
    private string _detailLabel = "局部详图";

    public void SetDetailOptions(float factor, string label)
    {
        if (!float.IsFinite(factor) || factor < 0.1f || factor > 100f) throw new ArgumentOutOfRangeException(nameof(factor));
        _detailFactor = factor;
        _detailLabel = label;
    }
    private bool _alignFeetMode;
    private DimensionItem? _moveDimensionText;
    private bool _snapEnabled = true;
    private SnapResult? _snap;

    private bool _panning;
    private System.Windows.Point _lastMouse;
    private bool _boxSelecting;
    private System.Windows.Point _boxStart;

    public CanvasScene Scene => _scene;

    public IReadOnlyCollection<string> SelectedIds => _selection;

    /// <summary>把当前选中轮廓分配到指定导出图层。</summary>
    public void AssignLayerToSelection(string layerId)
    {
        if (_selection.Count == 0)
        {
            return;
        }
        PushUndo();
        if (_layersById.TryGetValue(layerId, out var layer) && !layer.Visible) _scene.MarkGeometryChanged();
        foreach (string id in _selection)
        {
            _scene.LayerAssignments[id] = layerId;
        }
        RefreshGeometry();
    }

    // ---------- 撤销 / 重做 ----------

    private void PushUndo()
    {
        Remember(_scene.Clone());
        SetRevision(++_nextRevision);
        _redo.Clear();
    }

    public void Undo()
    {
        if (_undo.Count == 0)
        {
            return;
        }
        foreach (var hatch in _scene.Hatches) hatch.ReleaseRenderCache();
        _redo.Push((_scene, Revision));
        _scene = _undo.Last!.Value.Scene;
        SetRevision(_undo.Last.Value.Revision);
        _historyBytes -= _undo.Last.Value.Cost;
        _undo.RemoveLast();
        _selection.Clear(); _selectedItems.Clear();
        RefreshGeometry();
        SetTool(CanvasTool.Select);
        _sk.InvalidateVisual();
    }

    public void Redo()
    {
        if (_redo.Count == 0)
        {
            return;
        }
        foreach (var hatch in _scene.Hatches) hatch.ReleaseRenderCache();
        Remember(_scene);
        var restored = _redo.Pop();
        _scene = restored.Scene;
        SetRevision(restored.Revision);
        _selection.Clear(); _selectedItems.Clear();
        RefreshGeometry();
        SetTool(CanvasTool.Select);
        _sk.InvalidateVisual();
    }

    public ContourCanvas()
    {
        Background = new SolidColorBrush(Color.FromRgb(27, 27, 30));
        Focusable = true;
        _dashEffect = SKPathEffect.CreateDash(new float[] { 4f, 3f }, 0f);

        _sk = new SKElement
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        _sk.PaintSurface += OnPaintSurface;
        Children.Add(_sk);

        // 布局完成后（ActualWidth/Height 可用）再适配视图；否则首次加载时尺寸为 0 导致内容跑到屏幕外
        Loaded += (s, e) => FitToView();
    }

    public void SetAppearance(AppearanceSettings appearance)
    {
        _appearance = appearance;
        _sk.InvalidateVisual();
    }

    public void SetDimensionStyle(DimensionStyle style)
    {
        _dimensionStyle = style;
        _sk.InvalidateVisual();
    }

    public int ResizeDimensions(float size, bool selectedOnly)
    {
        LastUnresolvedDimensions = 0;
        if (!DimensionStyle.IsValidTextSize(size)) throw new ArgumentOutOfRangeException(nameof(size));
        var targets = _scene.Dimensions.Where(d => (!selectedOnly || _selectedItems.Contains(d.Id)) && d.TextSize != size).ToList();
        if (targets.Count == 0) return 0;
        PushUndo();
        foreach (var dimension in targets) dimension.TextSize = size;
        if (_dimensionStyle.AvoidTextOverlap) ApplyCollisionPlan(targets);
        _sk.InvalidateVisual();
        return targets.Count;
    }

    public DimensionItem? GetSelectedDimension()
    {
        var selected = _scene.Dimensions.Where(d => _selectedItems.Contains(d.Id)).Take(2).ToList();
        return selected.Count == 1 ? selected[0] : null;
    }

    public bool SetDimensionText(DimensionItem dimension, string? text)
    {
        LastUnresolvedDimensions = 0;
        if (!_scene.Dimensions.Contains(dimension)) return false;
        string? normalized = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        if (dimension.UserText == normalized) return false;
        PushUndo();
        dimension.UserText = normalized;
        if (_dimensionStyle.AvoidTextOverlap) ApplyCollisionPlan(new[] { dimension });
        _sk.InvalidateVisual();
        return true;
    }

    public string GetMeasuredDimensionText(DimensionItem dimension)
    {
        var copy = dimension.Clone();
        copy.UserText = null;
        return DimensionGeometry.Compute(copy, _dimensionStyle).Text;
    }

    public event Action<DimensionItem>? DimensionTextEditRequested;
    public event Action<string>? DimensionLayoutStatus;
    public int LastUnresolvedDimensions { get; private set; }

    private void ApplyCollisionPlan(IEnumerable<DimensionItem> targets)
    {
        var plan = DimensionCollisionLayout.Plan(_scene.Dimensions, targets, _dimensionStyle);
        LastUnresolvedDimensions = plan.Unresolved;
        foreach (var change in plan.Changes) change.Key.TextDisplacement = change.Value;
        if (plan.Unresolved > 0) DimensionLayoutStatus?.Invoke($"仍有 {plan.Unresolved} 条标注未能自动避让，可手动移动文字。");
    }

    public (int Moved, int Unresolved) ArrangeDimensionText()
    {
        var targets = _scene.Dimensions.Where(d => _selectedItems.Contains(d.Id)).ToList();
        if (targets.Count == 0) targets = _scene.Dimensions.ToList();
        var plan = DimensionCollisionLayout.Plan(_scene.Dimensions, targets, _dimensionStyle);
        if (plan.Changes.Count > 0)
        {
            PushUndo();
            foreach (var change in plan.Changes) change.Key.TextDisplacement = change.Value;
            _sk.InvalidateVisual();
        }
        return (plan.Changes.Count, plan.Unresolved);
    }

    public bool BeginMoveDimensionText()
    {
        var item = GetSelectedDimension();
        if (item == null) return false;
        SetTool(CanvasTool.Select);
        _moveDimensionText = item;
        _dimCursor = DimensionGeometry.Compute(item, _dimensionStyle).TextPosition;
        _sk.InvalidateVisual();
        return true;
    }

    public bool ResetSelectedDimensionTextPosition()
    {
        var item = GetSelectedDimension();
        if (item?.TextDisplacement == null) return false;
        PushUndo();
        item.TextDisplacement = null;
        _sk.InvalidateVisual();
        return true;
    }

    private void CommitTextMove(DrawingPoint position)
    {
        var item = _moveDimensionText;
        _moveDimensionText = null;
        if (item == null || !_scene.Dimensions.Contains(item)) return;
        var offset = DimensionCollisionLayout.DisplacementTo(item, _dimensionStyle, position);
        PushUndo();
        item.TextDisplacement = offset == DrawingPoint.Empty ? null : offset;
        _sk.InvalidateVisual();
        DimensionLayoutStatus?.Invoke("已移动标注文字，测量点和尺寸线保持不变。");
    }

    public void SetSnapEnabled(bool enabled)
    {
        _snapEnabled = enabled;
        _snap = null;
        _sk.InvalidateVisual();
    }

    public void CancelCommand()
    {
        SetTool(CanvasTool.Select);
        _panning = false;
        _boxSelecting = false;
        if (IsMouseCaptured) ReleaseMouseCapture();
    }

    public void SetTool(CanvasTool tool)
    {
        _pickCandidates.Clear();
        _tool = tool;
        _dimKind = tool switch
        {
            CanvasTool.HorizontalDimension => "Horizontal",
            CanvasTool.VerticalDimension => "Vertical",
            CanvasTool.Radius => "Radius",
            CanvasTool.Diameter => "Diameter",
            CanvasTool.Angle => "Angle",
            CanvasTool.ArcLength => "ArcLength",
            _ => "Aligned"
        };
        _dimPoints.Clear();
        _drawingPoints.Clear();
        _leaderPoints.Clear();
        _contLast = null;
        _contSecond = null;
        _contBaseline = null;
        _detailCenter = null;
        _detailRadius = 0f;
        _alignFeetMode = false;
        _moveDimensionText = null;
        _snap = null;
        _sk.InvalidateVisual();
    }

    private bool IsDimensionTool()
        => _tool is CanvasTool.Dimension or CanvasTool.HorizontalDimension or CanvasTool.VerticalDimension or CanvasTool.Radius or CanvasTool.Diameter
            or CanvasTool.Angle or CanvasTool.ArcLength;

    private bool IsLinearDimension() => _dimKind is "Aligned" or "Horizontal" or "Vertical";

    private bool IsPlacementStage() => (IsDimensionTool() && ((IsLinearDimension() && _dimPoints.Count == 2) || (_dimKind == "Angle" && _dimPoints.Count == 3))) ||
        (_tool == CanvasTool.ContinuousDimension && _contSecond.HasValue && !_contBaseline.HasValue);

    public DrawingPoint? CommandOrigin => _tool switch
    {
        CanvasTool.ContinuousDimension => _contSecond ?? _contLast,
        CanvasTool.Leader => _leaderPoints.Count > 0 ? _leaderPoints[^1] : null,
        CanvasTool.DetailView => _detailCenter,
        _ when IsDrawingTool() => _drawingPoints.Count > 0 ? _drawingPoints[^1] : null,
        _ => IsDimensionTool() && _dimPoints.Count > 0 ? _dimPoints[^1] : null
    };

    /// <summary>注入一个模型坐标点（用于数值输入命令栏，绕过屏幕↔模型转换）。</summary>
    public void SubmitModelPoint(DrawingPoint model)
    {
        if (IsDrawingTool())
        {
            HandleDrawingPoint(model);
        }
        else if (IsDimensionTool())
        {
            HandleDimensionClick(model);
        }
        else if (_tool == CanvasTool.ContinuousDimension)
        {
            HandleContinuousClick(model);
        }
        else if (_tool == CanvasTool.Text)
        {
            HandleTextClick(model);
        }
        else if (_tool == CanvasTool.Leader)
        {
            HandleLeaderClick(model);
        }
        else if (_tool == CanvasTool.Hatch)
        {
            HandleHatchClick(model);
        }
        else if (_tool == CanvasTool.DetailView)
        {
            HandleDetailViewClick(model);
        }
    }

    /// <summary>开始排齐脚点（需选中线性尺寸），返回是否进入模式。</summary>
    public bool BeginDimensionFeetAlignment()
    {
        bool any = _scene.Dimensions.Any(d => _selectedItems.Contains(d.Id) && DimensionFeetAlignment.CanAlign(d));
        if (!any)
        {
            return false;
        }
        _alignFeetMode = true;
        _sk.InvalidateVisual();
        return true;
    }

    private void CommitDimensionFeet(DrawingPoint baseline)
    {
        PushUndo();
        for (int i = 0; i < _scene.Dimensions.Count; i++)
        {
            DimensionItem d = _scene.Dimensions[i];
            if (_selectedItems.Contains(d.Id) && DimensionFeetAlignment.CanAlign(d))
            {
                _scene.Dimensions[i] = DimensionFeetAlignment.Align(d, baseline);
            }
        }
        _alignFeetMode = false;
        _sk.InvalidateVisual();
    }

    public void SetModel(RenderModel model)
    {
        _sourceModel = model;
        _selection.Clear();
        RefreshGeometry();
    }

    /// <summary>替换整个用户标注场景（用于打开工程），并清空撤销历史。</summary>
    public void SetScene(CanvasScene scene)
    {
        _scene = scene;
        SetRevision(++_nextRevision);
        RefreshLayerIndex();
        DrawingLayersChanged?.Invoke();
        _undo.Clear();
        _historyBytes = 0;
        _redo.Clear();
        _selection.Clear();
        _selectedItems.Clear();
        SetTool(_tool);
    }

    /// <summary>把文档里的投影标注加入画布（Max 侧提供时）。</summary>
    public void AddProjectionDimensions(ContourDocument document)
    {
        var dims = ProjectionDimensions.ToDimensions(document, _dimensionStyle.DefaultTextSize);
        if (dims.Count == 0)
        {
            return;
        }
        PushUndo();
        _scene.Dimensions.AddRange(dims);
        _sk.InvalidateVisual();
    }

    public void SetGridVisible(bool visible)
    {
        _gridVisible = visible;
        _sk.InvalidateVisual();
    }

    public void FitToView() => FitToView(null);

    internal void FitToView(DrawingRect? preparedExtent)
    {
        if ((_model == null || (_model.Polylines.Count == 0 && _model.ColorPlans.Count == 0)) &&
            _scene.Frames.Count == 0 && _scene.Dimensions.Count == 0 && _scene.Texts.Count == 0 && _scene.Leaders.Count == 0 && _scene.Hatches.Count == 0 && _scene.DetailViews.Count == 0)
        {
            _zoom = 0.1f;
            _panX = (float)ActualWidth / 2f;
            _panY = (float)ActualHeight / 2f;
            _sk.InvalidateVisual();
            return;
        }
        float viewW = (float)ActualWidth;
        float viewH = (float)ActualHeight;
        if (viewW <= 0 || viewH <= 0)
        {
            return;
        }
        var extent = preparedExtent ?? ExportSceneDto.From(_sourceModel ?? new RenderModel(),_scene,_dimensionStyle,ActiveLayers).BoundsIncludingDimensions();
        float zx = viewW / Math.Max(1f, extent.Width);
        float zy = viewH / Math.Max(1f, extent.Height);
        _zoom = Math.Min(zx, zy) * 0.9f;
        float cx = extent.Left + extent.Width / 2f;
        float cy = extent.Top + extent.Height / 2f;
        _panX = viewW / 2f - cx * _zoom;
        _panY = viewH / 2f + cy * _zoom;
        _sk.InvalidateVisual();
    }

    // ---------- 坐标变换 ----------

    private SKPoint ModelToScreen(DrawingPoint p) => new SKPoint(_panX + p.X * _zoom, _panY - p.Y * _zoom);

    private DrawingPoint ScreenToModel(System.Windows.Point s) => new DrawingPoint(
        ((float)s.X - _panX) / _zoom,
        (_panY - (float)s.Y) / _zoom);

    private SKMatrix ViewMatrix(float scaleX, float scaleY) =>
        SKMatrix.CreateScaleTranslation(_zoom * scaleX, -_zoom * scaleY, _panX * scaleX, _panY * scaleY);

    // ---------- 渲染 ----------

    private void OnPaintSurface(object? sender, SKPaintSurfaceEventArgs e)
    {
        SKCanvas canvas = e.Surface.Canvas;
        canvas.Clear(BackgroundColor);

        // WPF pointer coordinates are DIPs; the Skia surface may be physical pixels.
        float scaleX = _sk.ActualWidth > 0 ? e.Info.Width / (float)_sk.ActualWidth : 1f;
        float scaleY = _sk.ActualHeight > 0 ? e.Info.Height / (float)_sk.ActualHeight : 1f;
        canvas.Save();
        canvas.SetMatrix(ViewMatrix(scaleX, scaleY));
        DrawGrid(canvas);
        DrawColorPlans(canvas);
        DrawHatches(canvas);
        DrawPaths(canvas);
        DrawDrawingPreview(canvas);
        DrawDimensions(canvas);
        DrawDimensionPreview(canvas);
        DrawTexts(canvas);
        DrawLeaders(canvas);
        DrawLeaderPreview(canvas);
        DrawFrames(canvas);
        DrawDetailViews(canvas);
        canvas.Restore();

        canvas.Save();
        canvas.Scale(scaleX, scaleY);
        if (_boxSelecting && _tool == CanvasTool.Select)
        {
            DrawRubberBand(canvas);
        }
        if (_snap is SnapResult snap)
        {
            SKPoint p = ModelToScreen(snap.Point);
            using var marker = new SKPaint { Color = new SKColor(90, 230, 130), Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f, IsAntialias = true };
            canvas.DrawRect(p.X - 5f, p.Y - 5f, 10f, 10f, marker);
            using var font = DrawingTypography.CreateFont(12f);
            using var label = new SKPaint { Color = marker.Color, IsAntialias = true };
            canvas.DrawText(SnapEngine.DisplayName(snap.Kind), p.X + 8f, p.Y - 8f, SKTextAlign.Left, font, label);
        }
        canvas.Restore();
    }

    private void RebuildPaths()
    {
        foreach (SKPath p in _paths)
        {
            p.Dispose();
        }
        _paths.Clear();
        _hidden.Clear();
        _closed.Clear();
        _ids.Clear();

        if (_model == null)
        {
            return;
        }

        foreach (RenderPolyline rp in _model.Polylines)
        {
            var path = new SKPath();
            for (int i = 0; i < rp.Points.Count; i++)
            {
                DrawingPoint p = rp.Points[i];
                if (i == 0)
                {
                    path.MoveTo(p.X, p.Y);
                }
                else
                {
                    path.LineTo(p.X, p.Y);
                }
            }
            if (rp.Closed && rp.Points.Count > 2)
            {
                path.Close();
            }
            _paths.Add(path);
            _hidden.Add(rp.HiddenLine);
            _closed.Add(rp.Closed);
            _ids.Add(rp.PathId);
        }
    }

    private void DrawGrid(SKCanvas canvas)
    {
        if (!_gridVisible || _bounds.IsEmpty || !float.IsFinite(_zoom) || _zoom <= 0)
        {
            return;
        }
        float spacing = NiceSpacing(50f / _zoom);
        using var paint = new SKPaint
        {
            Color = ParseColor(_appearance.Grid, new SKColor(42, 42, 42)),
            StrokeWidth = 1f / _zoom,
            IsAntialias = false
        };
        double left = Math.Max(_bounds.Left, -(double)_panX / _zoom);
        double right = Math.Min(_bounds.Right, (ActualWidth - _panX) / _zoom);
        double top = Math.Max(_bounds.Top, (_panY - ActualHeight) / _zoom);
        double bottom = Math.Min(_bounds.Bottom, (double)_panY / _zoom);
        if (left > right || top > bottom) return;
        foreach (float x in GridPositions.Visible(left, right, spacing))
            canvas.DrawLine(x, (float)top, x, (float)bottom, paint);
        foreach (float y in GridPositions.Visible(top, bottom, spacing))
            canvas.DrawLine((float)left, y, (float)right, y, paint);
    }

    private void DrawColorPlans(SKCanvas canvas)
    {
        if (_model == null || _model.ColorPlans.Count == 0)
        {
            return;
        }
        foreach (ColorPlanTriangle t in _model.ColorPlans)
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
    }

    private void DrawPaths(SKCanvas canvas)
    {
        if (_model == null)
        {
            return;
        }

        using var solid = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            Color = ParseColor(_appearance.Outline, SKColors.White),
            StrokeWidth = 1f / _zoom,
            IsAntialias = true,
            StrokeJoin = SKStrokeJoin.Round
        };
        using var hidden = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            Color = ParseColor(_appearance.HiddenLine, new SKColor(138, 138, 138)),
            StrokeWidth = 1f / _zoom,
            IsAntialias = true,
            StrokeJoin = SKStrokeJoin.Round,
            PathEffect = _dashEffect
        };
        using var selStroke = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            Color = SelectionColor,
            StrokeWidth = 2.5f / _zoom,
            IsAntialias = true,
            StrokeJoin = SKStrokeJoin.Round
        };
        using var selFill = new SKPaint
        {
            Style = SKPaintStyle.Fill,
            Color = SelectionFill
        };

        for (int i = 0; i < _paths.Count; i++)
        {
            bool selected = _selection.Contains(_ids[i]);
            var layer=ResolveLayer(_model.Polylines[i]);
            SKPaint stroke = _hidden[i] ? hidden : solid;
            var color=_hidden[i]?ParseColor(_appearance.HiddenLine,new SKColor(138,138,138)):ParseColor(_appearance.Outline,SKColors.White);
            if(layer!=null&&ExportLayerInfo.TryRgb(layer.ColorHex,out byte r,out byte g,out byte b))color=new SKColor(r,g,b);
            stroke.Color=color.WithAlpha((byte)Math.Clamp(Math.Round((layer?.Fade??100f)*2.55),0,255));
            stroke.StrokeWidth=(layer!=null?Math.Clamp(layer.WidthScale/0.2f,0.75f,5f):1f)/_zoom;
            stroke.PathEffect=(layer?.Dashed??_hidden[i])?_dashEffect:null;
            canvas.DrawPath(_paths[i], stroke);
            if (selected)
            {
                if (_closed[i] && !_hidden[i])
                {
                    canvas.DrawPath(_paths[i], selFill);
                }
                canvas.DrawPath(_paths[i], selStroke);
            }
        }
    }

    private void DrawDimensions(SKCanvas canvas)
    {
        SKColor dimColor = ParseColor(_appearance.Dimension, new SKColor(61, 139, 255));
        foreach (DimensionItem item in _scene.Dimensions)
        {
            if (ReferenceEquals(item, _moveDimensionText)) continue;
            DimensionGeometry g = DimensionGeometry.Compute(item, _dimensionStyle);
            DrawDimensionGeometry(canvas, g, _selectedItems.Contains(item.Id) ? SelectionColor : dimColor);
        }
    }

    private void DrawDimensionPreview(SKCanvas canvas)
    {
        SKColor color = ParseColor(_appearance.Dimension, new SKColor(61, 139, 255));
        if (_moveDimensionText != null)
        {
            var copy = _moveDimensionText.Clone();
            copy.TextDisplacement = DimensionCollisionLayout.DisplacementTo(copy, _dimensionStyle, _dimCursor);
            DrawDimensionGeometry(canvas, DimensionGeometry.Compute(copy, _dimensionStyle), color);
            return;
        }
        if (_tool == CanvasTool.ContinuousDimension && _contLast is DrawingPoint first)
        {
            DrawingPoint second = _contSecond ?? _dimCursor;
            if (_contSecond.HasValue || _contBaseline.HasValue)
            {
                var preview = NewLinear(first, second, _contBaseline ?? _dimCursor, _contKind);
                if (DimensionGeometry.Compute(preview, _dimensionStyle).Value > 0.001f)
                    DrawDimensionGeometry(canvas, DimensionGeometry.Compute(preview, _dimensionStyle), color);
            }
            else DrawGuide(first, second);
            return;
        }
        if (!IsDimensionTool() || _dimPoints.Count == 0) return;
        var points = new List<DrawingPoint>(_dimPoints) { _dimCursor };
        DimensionItem? item = BuildDimension(points);
        if (item != null) DrawDimensionGeometry(canvas, DimensionGeometry.Compute(item, _dimensionStyle), color);
        else DrawGuide(_dimPoints[^1], _dimCursor);

        void DrawGuide(DrawingPoint a, DrawingPoint b)
        {
            using var line = new SKPaint { Style = SKPaintStyle.Stroke, Color = color,
                StrokeWidth = 1.5f / _zoom, PathEffect = _dashEffect, IsAntialias = true };
            canvas.DrawLine(a.X, a.Y, b.X, b.Y, line);
        }
    }

    private void DrawDimensionGeometry(SKCanvas canvas, DimensionGeometry g, SKColor color)
    {
        using var line = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            Color = color,
            StrokeWidth = 1.5f / _zoom,
            IsAntialias = true
        };
        foreach ((DrawingPoint a, DrawingPoint b) in g.Lines)
        {
            canvas.DrawLine(a.X, a.Y, b.X, b.Y, line);
        }
        foreach (List<DrawingPoint> arc in g.Arcs)
        {
            DrawPolyline(canvas, arc, line);
        }
        using var fill = new SKPaint { Style = SKPaintStyle.Fill, Color = color, IsAntialias = true };
        foreach (List<DrawingPoint> poly in g.Arrows)
        {
            using var arrow = PolyPath(poly);
            canvas.DrawPath(arrow, fill);
        }
        foreach ((DrawingPoint pos, float rot, string text) in g.Texts)
        {
            DrawText(canvas, pos.X, pos.Y, g.TextSize, text, rot, color);
        }
    }

    private static void DrawPolyline(SKCanvas canvas, IReadOnlyList<DrawingPoint> pts, SKPaint paint, bool closed = false)
    {
        if (pts.Count < 2)
        {
            return;
        }
        var path = new SKPath();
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
        path.Dispose();
    }

    private static SKPath PolyPath(IReadOnlyList<DrawingPoint> poly)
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

    private void DrawTexts(SKCanvas canvas)
    {
        SKColor color = ParseColor(_appearance.Dimension, new SKColor(61, 139, 255));
        foreach (TextItem t in _scene.Texts)
        {
            DrawText(canvas, t.Position.X, t.Position.Y, t.Size, t.Value, t.Rotation,
                _selectedItems.Contains(t.Id) ? SelectionColor : color);
        }
    }

    private void DrawLeaders(SKCanvas canvas)
    {
        SKColor baseColor = ParseColor(_appearance.Dimension, new SKColor(61, 139, 255));
        foreach (LeaderItem l in _scene.Leaders)
        {
            SKColor color = _selectedItems.Contains(l.Id) ? SelectionColor : baseColor;
            List<DrawingPoint> pts = l.EffectivePoints;
            using var line = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                Color = color,
                StrokeWidth = 1.5f / _zoom,
                IsAntialias = true
            };
            using var fill = new SKPaint { Style = SKPaintStyle.Fill, Color = color, IsAntialias = true };
            DrawPolyline(canvas, pts, line);
            using var arrow = PolyPath(LeaderGeometry.Arrow(l));
            canvas.DrawPath(arrow, fill);
            DrawText(canvas, pts[^1].X, pts[^1].Y, l.TextSize, l.Text, 0f, color);
        }
    }

    private PatPattern _hatchPattern=PatHatchPatterns.Cross(100);
    private float _hatchScale=1,_hatchRotation;
    public void SetHatchOptions(PatPattern pattern,float scale,float rotation)
    { _hatchPattern=pattern.Clone();_hatchScale=scale;_hatchRotation=rotation; }

    private void HandleHatchClick(DrawingPoint model)
    {
        if(_model==null)return;
        try
        {
            var region=HatchRegionFinder.Find(_model.Polylines,model);
            if(region==null){DrawingStatus?.Invoke("未找到闭合区域，请检查或修复边界。");return;}
            var hatch=new HatchItem{Id="hatch-"+Guid.NewGuid().ToString("N"),Region=region.Outer,Holes=region.Holes,
                Pattern=_hatchPattern.Clone(),Scale=_hatchScale,Rotation=_hatchRotation,Origin=model};
            if(!hatch.IsSolid&&hatch.RenderSegments().Count==0){DrawingStatus?.Invoke("没有生成填充线，请调整间距。");return;}
            PushUndo();_scene.Hatches.Add(hatch);_sk.InvalidateVisual();
        }
        catch(Exception ex){DrawingStatus?.Invoke("填充失败："+ex.Message);}
    }

    private void DrawHatches(SKCanvas canvas)
    {
        SKColor baseColor=new SKColor(150,150,150);
        foreach(var h in _scene.Hatches)
        {
            SKColor color=_selectedItems.Contains(h.Id)?SelectionColor:baseColor;
            using var paint=new SKPaint{Style=h.IsSolid?SKPaintStyle.Fill:SKPaintStyle.Stroke,
                Color=h.IsSolid?color.WithAlpha(90):color,StrokeWidth=1f/_zoom,IsAntialias=true};
            if(h.IsSolid)
            {
                using var path=new SKPath{FillType=SKPathFillType.EvenOdd};
                AddRing(h.Region);foreach(var hole in h.Holes)AddRing(hole);
                canvas.DrawPath(path,paint);
                void AddRing(IReadOnlyList<DrawingPoint> pts)
                {if(pts.Count<3)return;path.MoveTo(pts[0].X,pts[0].Y);foreach(var p in pts.Skip(1))path.LineTo(p.X,p.Y);path.Close();}
            }
            else
            {
                try{foreach(var seg in h.RenderSegments())canvas.DrawLine(seg.A.X,seg.A.Y,seg.B.X,seg.B.Y,paint);}
                catch(InvalidDataException){/* Invalid legacy hatch: export will report it; do not crash rendering. */}
            }
        }
    }

    private void DrawFrames(SKCanvas canvas)
    {
        SKColor baseColor = ParseColor(_appearance.Frame, new SKColor(143, 164, 188));
        foreach (FrameItem f in _scene.Frames)
        {
            SKColor color = _selectedItems.Contains(f.Id) ? SelectionColor : baseColor;
            using var border = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                Color = color,
                StrokeWidth = 3f / _zoom,
                IsAntialias = true
            };
            using var thin = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                Color = color,
                StrokeWidth = 1.5f / _zoom,
                IsAntialias = true
            };
            canvas.DrawRect(f.Bounds.Left, f.Bounds.Top, f.Bounds.Width, f.Bounds.Height, border);
            var title = FrameGeometry.Layout(f);
            var tb = title.Bounds;
            canvas.DrawRect(tb.Left, tb.Top, tb.Width, tb.Height, thin);
            foreach (var line in title.Lines) canvas.DrawLine(line.A.X,line.A.Y,line.B.X,line.B.Y,thin);
            foreach (var label in title.Labels) DrawText(canvas,label.Position.X,label.Position.Y,label.Size,label.Text,0f,color);
        }
    }

    /// <summary>对当前内容所有轮廓生成自动标注链（顶部水平 + 右侧垂直）。</summary>
    public int AutoDimensionContent(AutoDimensionOptions options, bool selectedOnly)
    {
        LastUnresolvedDimensions = 0;
        if (_model == null || _model.Polylines.Count == 0) return 0;
        if (selectedOnly && _selection.Count == 0) return 0;
        var dims = _model.Polylines.Where(p => !p.HiddenLine && p.Points.Count >= 2 && (!selectedOnly || _selection.Contains(p.PathId)))
            .GroupBy(p => p.View)
            .SelectMany(view => AutoDimension.Generate(view.GroupBy(p => p.ObjectId)
                .Select(obj => PolyBounds(obj.SelectMany(p => p.BoundsPoints()).ToList())).ToList(), options))
            .ToList();
        if (dims.Count == 0) return 0;
        PushUndo();
        _scene.Dimensions.RemoveAll(d => d.Id.StartsWith("auto-", StringComparison.Ordinal));
        foreach (DimensionItem d in dims)
        {
            _scene.Dimensions.Add(d);
        }
        if (_dimensionStyle.AvoidTextOverlap) ApplyCollisionPlan(dims);
        _sk.InvalidateVisual();
        return dims.Count;
    }

    /// <summary>在内容包围盒外加边距添加一个图框。</summary>
    public void AddFrameAroundContent(string title, float margin = 500f)
    {
        DrawingRect b = _bounds;
        if (b.IsEmpty || b.Width <= 0 || b.Height <= 0)
        {
            b = DrawingRect.FromLTRB(0, 0, 4000, 3000);
        }
        PushUndo();
        _scene.Frames.Add(new FrameItem
        {
            Id = "frame-" + Guid.NewGuid().ToString("N"),
            Bounds = DrawingRect.FromLTRB(b.Left - margin, b.Top - margin, b.Right + margin, b.Bottom + margin),
            Title = title
        });
        _sk.InvalidateVisual();
    }

    public bool AddStructuredFrame(FrameItem frame, bool selectedOnly, float margin)
    {
        if (!float.IsFinite(margin) || margin <= 0) return false;
        DrawingRect bounds;
        if (selectedOnly)
        {
            var paths = SelectedPaths();
            if (paths.Count == 0) return false;
            bounds = PolyBounds(paths.SelectMany(p => p.BoundsPoints()).ToList());
        }
        else
        {
            // Exclude previous frames from the extent of a new sheet.
            var scene = _scene.Clone();
            scene.Frames.Clear();
            bounds = ExportSceneDto.From(_sourceModel ?? new RenderModel(),scene,_dimensionStyle,ActiveLayers).BoundsIncludingDimensions();
            if (_model == null || (_model.Polylines.Count == 0 && _model.ColorPlans.Count == 0 && scene.Dimensions.Count == 0 && scene.Texts.Count == 0 && scene.Leaders.Count == 0 && scene.Hatches.Count == 0 && scene.DetailViews.Count == 0))
                bounds = new DrawingRect(0,0,4000,3000);
        }
        frame = frame.Clone();
        frame.Id = "frame-" + Guid.NewGuid().ToString("N");
        frame.Structured = true;
        frame.Bounds = FrameGeometry.Around(bounds,margin);
        PushUndo();
        _scene.Frames.Add(frame);
        FitToView();
        _sk.InvalidateVisual();
        return true;
    }

    private void DrawDetailViews(SKCanvas canvas)
    {
        SKColor circleColor = ParseColor(_appearance.Frame, new SKColor(143, 164, 188));
        SKColor contentColor = ParseColor(_appearance.Outline, SKColors.White);
        foreach (DetailViewItem dv in _scene.DetailViews)
        {
            using var circlePaint = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                Color = _selectedItems.Contains(dv.Id) ? SelectionColor : circleColor,
                StrokeWidth = 1.5f / _zoom,
                IsAntialias = true
            };
            DrawPolyline(canvas, dv.DestinationCircle(), circlePaint, true);
            if (dv.Caption.Length > 0) DrawText(canvas,dv.CaptionPosition.X,dv.CaptionPosition.Y,dv.CaptionSize,dv.Caption,0f,circlePaint.Color);

            using var contentPaint = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                Color = contentColor,
                StrokeWidth = 1f / _zoom,
                IsAntialias = true
            };
            foreach (RenderPolyline rp in dv.Content)
            {
                contentPaint.PathEffect = rp.HiddenLine ? _dashEffect : null;
                DrawPolyline(canvas, rp.Points, contentPaint, rp.Closed);
            }
        }
    }

    private void DrawLeaderPreview(SKCanvas canvas)
    {
        if (_tool != CanvasTool.Leader || _leaderPoints.Count == 0)
        {
            return;
        }
        using var line = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            Color = ParseColor(_appearance.Dimension, new SKColor(61, 139, 255)),
            StrokeWidth = 1.5f / _zoom,
            PathEffect = _dashEffect,
            IsAntialias = true
        };
        if (_leaderPoints.Count >= 2)
        {
            DrawPolyline(canvas, _leaderPoints, line);
        }
        canvas.DrawLine(_leaderPoints[^1].X, _leaderPoints[^1].Y, _dimCursor.X, _dimCursor.Y, line);
    }

    private void DrawText(SKCanvas canvas, float x, float y, float size, string value, float rotationRad, SKColor color)
    {
        using var font = DrawingTypography.CreateFont(size);
        using var paint = new SKPaint { Color = color, IsAntialias = true };
        float deg = rotationRad * 180f / MathF.PI;
        canvas.Save();
        canvas.Translate(x, y);
        canvas.RotateDegrees(deg);
        canvas.Scale(1f, -1f);
        var metrics = font.Metrics;
        canvas.DrawText(value, 0f, -(metrics.Ascent + metrics.Descent) / 2f, SKTextAlign.Center, font, paint);
        canvas.Restore();
    }

    private void DrawRubberBand(SKCanvas canvas)
    {
        float left = (float)Math.Min(_boxStart.X, _lastMouse.X);
        float top = (float)Math.Min(_boxStart.Y, _lastMouse.Y);
        float right = (float)Math.Max(_boxStart.X, _lastMouse.X);
        float bottom = (float)Math.Max(_boxStart.Y, _lastMouse.Y);
        using var paint = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            Color = SelectionColor,
            StrokeWidth = 1f,
            IsAntialias = true
        };
        canvas.DrawRect(left, top, right - left, bottom - top, paint);
    }

    // ---------- 交互 ----------

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        System.Windows.Point pos = e.GetPosition(this);
        DrawingPoint before = ScreenToModel(pos);
        float factor = e.Delta > 0 ? 1.15f : 1f / 1.15f;
        _zoom = Math.Clamp(_zoom * factor, 1e-6f, 1e6f);
        _panX = (float)pos.X - before.X * _zoom;
        _panY = (float)pos.Y + before.Y * _zoom;
        _sk.InvalidateVisual();
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();

        if (_moveDimensionText != null && e.ChangedButton == MouseButton.Left)
        {
            CommitTextMove(ScreenToModel(e.GetPosition(this)));
            e.Handled = true;
            return;
        }

        if (_tool == CanvasTool.Select && e.ChangedButton == MouseButton.Left && e.ClickCount == 2)
        {
            string? id = HitTestUserItem(ScreenToModel(e.GetPosition(this)), 6f / _zoom);
            var candidates = _scene.Dimensions.Where(d => id != null && d.Id == id).Take(2).ToList();
            if (candidates.Count == 1)
            {
                _selection.Clear();
                _selectedItems.Clear();
                _selectedItems.Add(candidates[0].Id);
                _sk.InvalidateVisual();
                DimensionTextEditRequested?.Invoke(candidates[0]);
                e.Handled = true;
                return;
            }
        }

        if (e.ChangedButton == MouseButton.Right && _tool == CanvasTool.DrawPolyline)
        {
            FinishDrawingPolyline(false);
            return;
        }
        if (e.ChangedButton == MouseButton.Right && _tool == CanvasTool.Leader && _leaderPoints.Count >= 2)
        {
            FinishLeader();
            return;
        }
        if (e.ChangedButton == MouseButton.Right || e.ChangedButton == MouseButton.Middle)
        {
            _panning = true;
            _lastMouse = e.GetPosition(this);
            CaptureMouse();
            return;
        }

        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        if (_alignFeetMode)
        {
            CommitDimensionFeet(ScreenToModel(e.GetPosition(this)));
            return;
        }

        if (IsDrawingTool())
        {
            HandleDrawingPoint(ResolvePointer(e.GetPosition(this)));
            return;
        }
        if (IsDimensionTool())
        {
            HandleDimensionClick(ResolvePointer(e.GetPosition(this)));
            return;
        }
        if (_tool == CanvasTool.ContinuousDimension)
        {
            HandleContinuousClick(ResolvePointer(e.GetPosition(this)));
            return;
        }
        if (_tool == CanvasTool.Text)
        {
            HandleTextClick(ResolvePointer(e.GetPosition(this)));
            return;
        }
        if (_tool == CanvasTool.Leader)
        {
            HandleLeaderClick(ResolvePointer(e.GetPosition(this)));
            return;
        }
        if (_tool == CanvasTool.Hatch)
        {
            HandleHatchClick(ScreenToModel(e.GetPosition(this)));
            return;
        }
        if (_tool == CanvasTool.DetailView)
        {
            HandleDetailViewClick(ScreenToModel(e.GetPosition(this)));
            return;
        }

        _boxSelecting = true;
        _boxStart = e.GetPosition(this);
        _lastMouse = _boxStart;
        CaptureMouse();
    }

    private DimensionItem NewLinear(DrawingPoint a, DrawingPoint b, DrawingPoint placement, string kind) =>
        new DimensionItem { First = a, Second = b, LinePosition = placement, Kind = kind, TextSize = _dimensionStyle.DefaultTextSize };

    private DimensionItem? BuildDimension(IReadOnlyList<DrawingPoint> points)
    {
        int required = _dimKind switch { "Radius" or "Diameter" => 2, "Angle" => 4, _ => 3 };
        if (points.Count != required) return null;
        var item = new DimensionItem { Kind = _dimKind, First = points[0], Second = points[1], TextSize = _dimensionStyle.DefaultTextSize };
        if (IsLinearDimension()) item.LinePosition = points[2];
        else if (_dimKind is "Angle" or "ArcLength")
        {
            item.Third = points[2];
            if (_dimKind == "Angle") item.AngularPlacement = points[3];
            if (_dimKind == "ArcLength" && !Circle3.TryFit(item.First, item.Second, item.Third, out _, out _)) return null;
        }
        float value = DimensionGeometry.Compute(item, _dimensionStyle).Value;
        return float.IsFinite(value) && value > 0.001f ? item : null;
    }

    private void HandleDimensionClick(DrawingPoint model)
    {
        if (!float.IsFinite(model.X) || !float.IsFinite(model.Y)) return;
        if (!IsPlacementStage() && _dimPoints.Any(p => Distance(p, model) < 0.001f)) return;
        if (IsLinearDimension() && _dimPoints.Count == 1 &&
            ((_dimKind == "Horizontal" && Math.Abs(model.X - _dimPoints[0].X) < 0.001f) ||
             (_dimKind == "Vertical" && Math.Abs(model.Y - _dimPoints[0].Y) < 0.001f))) return;
        _dimCursor = model;
        var points = new List<DrawingPoint>(_dimPoints) { model };
        int required = _dimKind switch { "Radius" or "Diameter" => 2, "Angle" => 4, _ => 3 };
        if (points.Count == required)
        {
            var item = BuildDimension(points);
            if (item == null) return;
            CommitDimension(item);
            _dimPoints.Clear();
        }
        else _dimPoints.Add(model);
        _snap = null;
        _sk.InvalidateVisual();
    }

    private void CommitDimension(DimensionItem item)
    {
        item.Id = "dim-" + Guid.NewGuid().ToString("N");
        PushUndo();
        _scene.Dimensions.Add(item);
        if (_dimensionStyle.AvoidTextOverlap) ApplyCollisionPlan(new[] { item });
    }

    private void HandleContinuousClick(DrawingPoint model)
    {
        if (!float.IsFinite(model.X) || !float.IsFinite(model.Y)) return;
        _dimCursor = model;
        if (_contLast == null) _contLast = model;
        else if (_contBaseline == null && _contSecond == null)
        {
            if (Distance(_contLast.Value, model) < 0.001f) return;
            _contSecond = model;
            _contKind = Math.Abs(model.X - _contLast.Value.X) >= Math.Abs(model.Y - _contLast.Value.Y)
                ? "Horizontal" : "Vertical";
        }
        else
        {
            DrawingPoint second = _contSecond ?? model;
            DrawingPoint baseline = _contBaseline ?? model;
            var item = NewLinear(_contLast.Value, second, baseline, _contKind);
            if (DimensionGeometry.Compute(item, _dimensionStyle).Value <= 0.001f) return;
            CommitDimension(item);
            _contBaseline = baseline;
            _contLast = second;
            _contSecond = null;
        }
        _snap = null;
        _sk.InvalidateVisual();
    }

    private void HandleDetailViewClick(DrawingPoint model)
    {
        if (_detailCenter == null)
        {
            _detailCenter = model;
            _dimCursor = model;
        }
        else if (_detailRadius <= 0f)
        {
            _detailRadius = Distance(_detailCenter.Value, model);
            _dimCursor = model;
        }
        else
        {
            var content = DetailView.Generate(_model?.Polylines ?? new List<RenderPolyline>(), _detailCenter.Value, _detailRadius, _detailFactor, model, path => ResolveLayer(path)?.Dashed ?? path.HiddenLine);
            if (content.Count == 0) { DrawingStatus?.Invoke("详图区域没有可见轮廓，请重新选择。"); _detailCenter = null; _detailRadius = 0; return; }
            PushUndo();
            _scene.DetailViews.Add(new DetailViewItem
            {
                Id = "detail-" + Guid.NewGuid().ToString("N"),
                Center = _detailCenter.Value,
                Radius = _detailRadius,
                Factor = _detailFactor,
                Label = _detailLabel,
                Destination = model,
                Content = content
            });
            _detailCenter = null;
            _detailRadius = 0f;
        }
        _sk.InvalidateVisual();
    }

    private void HandleTextClick(DrawingPoint model)
    {
        var dialog = new TextInputDialog("输入文字") { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.Value))
        {
            PushUndo();
            _scene.Texts.Add(new TextItem
            {
                Id = "text-" + Guid.NewGuid().ToString("N"),
                Position = model,
                Value = dialog.Value,
                Size = DefaultTextSize
            });
            _sk.InvalidateVisual();
        }
    }

    private void HandleLeaderClick(DrawingPoint model)
    {
        _leaderPoints.Add(model);
        _dimCursor = model;
        _sk.InvalidateVisual();
    }

    /// <summary>结束引线（≥2 点时提交，弹文字输入框）。</summary>
    public void FinishLeader()
    {
        if (_leaderPoints.Count < 2)
        {
            _leaderPoints.Clear();
            _sk.InvalidateVisual();
            return;
        }
        var dialog = new TextInputDialog("输入引线文字") { Owner = Window.GetWindow(this) };
        bool ok = dialog.ShowDialog() == true;
        if (ok && !string.IsNullOrWhiteSpace(dialog.Value))
        {
            PushUndo();
            var leader = new LeaderItem
            {
                Id = "leader-" + Guid.NewGuid().ToString("N"),
                Start = _leaderPoints[0],
                End = _leaderPoints[^1],
                Text = dialog.Value,
                TextSize = DefaultTextSize
            };
            if (_leaderPoints.Count > 2)
            {
                leader.Points = new List<DrawingPoint>(_leaderPoints);
            }
            _scene.Leaders.Add(leader);
        }
        _leaderPoints.Clear();
        _sk.InvalidateVisual();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        System.Windows.Point pos = e.GetPosition(this);
        if (_panning)
        {
            _panX += (float)(pos.X - _lastMouse.X);
            _panY += (float)(pos.Y - _lastMouse.Y);
            _lastMouse = pos;
            _sk.InvalidateVisual();
        }
        else if (_boxSelecting)
        {
            _lastMouse = pos;
            _sk.InvalidateVisual();
        }
        else if (_moveDimensionText != null)
        {
            _dimCursor = ScreenToModel(pos);
            _sk.InvalidateVisual();
        }
        else if (UsesPointerSnap())
        {
            _dimCursor = ResolvePointer(pos);
            _sk.InvalidateVisual();
        }
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (_panning && (e.ChangedButton == MouseButton.Right || e.ChangedButton == MouseButton.Middle))
        {
            _panning = false;
            ReleaseMouseCapture();
        }
        else if (_boxSelecting && e.ChangedButton == MouseButton.Left)
        {
            _boxSelecting = false;
            ReleaseMouseCapture();
            System.Windows.Point pos = e.GetPosition(this);
            double travel = Math.Abs(pos.X - _boxStart.X) + Math.Abs(pos.Y - _boxStart.Y);
            bool additive = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            if (travel < 4)
            {
                SelectAt(pos, additive);
            }
            else
            {
                BoxSelect(_boxStart, pos, additive);
            }
            _sk.InvalidateVisual();
        }
    }

    private bool UsesPointerSnap() => IsDrawingTool() || IsDimensionTool() ||
        _tool is CanvasTool.ContinuousDimension or CanvasTool.Text or CanvasTool.Leader;

    private DrawingPoint ResolvePointer(System.Windows.Point screen)
    {
        DrawingPoint raw = ScreenToModel(screen);
        // The third aligned-dimension point places the dimension line, not a measurement anchor.
        bool placement = IsPlacementStage();
        _snap = _snapEnabled && !placement && _model != null
            ? SnapEngine.Find(_snapIndex.Query(raw, 8f / _zoom), raw, 8f / _zoom, CommandOrigin) : null;
        if (_snap.HasValue) return _snap.Value.Point;
        if (IsDrawingTool() && CommandOrigin is DrawingPoint origin && (_orthoEnabled || Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)))
            return Orthogonal(origin, raw);
        return raw;
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        _snap = null;
        _sk.InvalidateVisual();
    }

    private readonly List<(string Id, bool Path)> _pickCandidates = new();
    private int _pickIndex;

    private void SelectAt(System.Windows.Point screen, bool additive) =>
        SelectAtModel(ScreenToModel(screen), 6f / _zoom, additive);

    internal void SelectAtModel(DrawingPoint point, float threshold, bool additive)
    {
        _pickCandidates.Clear();
        _pickIndex = 0;
        if (!additive)
        {
            _selection.Clear();
            _selectedItems.Clear();
        }
        // Foreground annotations first, then the nearest editable lines, then fill interiors.
        if (HitTestUserItem(point, threshold) is string annotation)
            _pickCandidates.Add((annotation, false));
        var lines = new List<(string Id, float Distance)>();
        foreach (var path in EffectiveModel.Polylines)
        {
            if (IsLocked(path)) continue;
            float distance = DistanceToPolyline(point, path.Points, path.Closed);
            if (distance <= threshold) lines.Add((path.PathId, distance));
        }
        foreach (var hit in lines.OrderBy(hit => hit.Distance))
            _pickCandidates.Add((hit.Id, true));
        foreach (var hatch in _scene.Hatches.AsEnumerable().Reverse())
            if (hatch.Region.Count >= 3 && hatch.Contains(point)) _pickCandidates.Add((hatch.Id, false));

        if (_pickCandidates.Count == 0) return;
        ApplyPick(additive);
        if (additive) _pickCandidates.Clear();
        else if (_pickCandidates.Count > 1)
            DrawingStatus?.Invoke($"此处有 {_pickCandidates.Count} 个候选对象，按 Tab 切换。");
    }

    private void ApplyPick(bool additive)
    {
        var (id, path) = _pickCandidates[_pickIndex];
        if (path) SelectPathGroup(id, additive);
        else if (!_selectedItems.Add(id) && additive) _selectedItems.Remove(id);
        _sk.InvalidateVisual();
    }

    internal bool CyclePick()
    {
        if (_tool != CanvasTool.Select || _pickCandidates.Count < 2 || _boxSelecting || _panning) return false;
        _pickIndex = (_pickIndex + 1) % _pickCandidates.Count;
        _selection.Clear();
        _selectedItems.Clear();
        ApplyPick(false);
        DrawingStatus?.Invoke($"当前选择 {_pickIndex + 1}/{_pickCandidates.Count}，按 Tab 继续切换。");
        return true;
    }

    private string? HitTestUserItem(DrawingPoint m, float threshold)
    {
        // 引线：点到线距离
        foreach (LeaderItem l in _scene.Leaders)
        {
            var points = l.EffectivePoints;
            var arrow = LeaderGeometry.Arrow(l);
            if (DistanceToPolyline(m, points, false) <= threshold || Polygon.Contains(arrow, m) ||
                DistanceToPolyline(m, arrow, true) <= threshold ||
                DimensionCollisionLayout.LabelBounds(points[^1], 0, l.Text, l.TextSize).Contains(m))
            {
                return l.Id;
            }
        }
        // 文本：点到位置
        foreach (TextItem t in _scene.Texts)
        {
            var bounds = DimensionCollisionLayout.LabelBounds(t.Position, t.Rotation, t.Value, t.Size, 0);
            bounds.Inflate(threshold, threshold);
            if (bounds.Contains(m))
            {
                return t.Id;
            }
        }
        // Give relocated dimension labels priority over nearby extension lines.
        var geometries = new List<(DimensionItem, DimensionGeometry)>();
        foreach (DimensionItem item in _scene.Dimensions.AsEnumerable().Reverse())
        {
            var geometry = DimensionGeometry.Compute(item, _dimensionStyle);
            if (DimensionCollisionLayout.HitText(geometry, m, threshold)) return item.Id;
            geometries.Add((item, geometry));
        }
        geometries.Reverse();
        // 尺寸：点到尺寸线/延伸线/文字
        foreach (var (d, g) in geometries)
        {
            if (g.Lines.Any(l => DistanceToSegment(m, l.A, l.B) <= threshold) ||
                g.Arcs.Any(a => DistanceToPolyline(m, a, false) <= threshold) ||
                g.Arrows.Any(a => DistanceToPolyline(m, a, true) <= threshold || Polygon.Contains(a, m)))
            {
                return d.Id;
            }
        }
        foreach (DetailViewItem detail in _scene.DetailViews)
        {
            if (Math.Abs(Distance(m,detail.Destination)-detail.Radius*detail.Factor)<=threshold ||
                detail.Content.Any(p=>DistanceToPolyline(m,p.Points,p.Closed)<=threshold)) return detail.Id;
        }
        // 图框：靠近边框
        foreach (FrameItem f in _scene.Frames)
        {
            if (DistanceToRectEdges(f.Bounds, m) <= threshold)
            {
                return f.Id;
            }
        }
        return null;
    }

    /// <summary>删除选中的用户标注项。</summary>
    /// <summary>对齐选中的用户标注项（8 种命令）。</summary>
    public void AlignSelected(AlignCommand command)
    {
        var boxes = new List<DrawingRect>();
        var moves = new List<Action<float, float>>();

        foreach (DimensionItem d in _scene.Dimensions)
        {
            if (!_selectedItems.Contains(d.Id)) continue;
            var g = DimensionGeometry.Compute(d, _dimensionStyle);
            boxes.Add(PolyBounds(new[] { g.Ext1Start, g.Ext1End, g.Ext2Start, g.Ext2End, g.TextPosition }));
            moves.Add((dx, dy) => d.Translate(dx, dy));
        }
        foreach (TextItem t in _scene.Texts)
        {
            if (!_selectedItems.Contains(t.Id)) continue;
            boxes.Add(new DrawingRect(t.Position.X - t.Size / 2f, t.Position.Y - t.Size / 2f, t.Size, t.Size));
            moves.Add((dx, dy) => t.Translate(dx, dy));
        }
        foreach (LeaderItem l in _scene.Leaders)
        {
            if (!_selectedItems.Contains(l.Id)) continue;
            var points = l.EffectivePoints;
            boxes.Add(DrawingRect.Union(PolyBounds(points.Concat(LeaderGeometry.Arrow(l)).ToList()),
                DimensionCollisionLayout.LabelBounds(points[^1], 0, l.Text, l.TextSize)));
            moves.Add((dx, dy) => l.Translate(dx, dy));
        }
        foreach (HatchItem h in _scene.Hatches)
        {
            if (!_selectedItems.Contains(h.Id)) continue;
            boxes.Add(PolyBounds(h.Region));
            moves.Add((dx, dy) => h.Translate(dx, dy));
        }
        foreach (FrameItem f in _scene.Frames)
        {
            if (!_selectedItems.Contains(f.Id)) continue;
            boxes.Add(f.Bounds);
            moves.Add((dx, dy) => f.Translate(dx, dy));
        }
        foreach (DetailViewItem dv in _scene.DetailViews)
        {
            if (!_selectedItems.Contains(dv.Id)) continue;
            boxes.Add(PolyBounds(dv.DestinationCircle()));
            moves.Add((dx, dy) => dv.Translate(dx, dy));
        }

        if (boxes.Count == 0)
        {
            return;
        }
        List<DrawingPoint> deltas = AlignLayout.Compute(boxes, command);
        PushUndo();
        for (int i = 0; i < moves.Count; i++)
        {
            moves[i](deltas[i].X, deltas[i].Y);
        }
        _sk.InvalidateVisual();
    }

    internal void AcceptGeometryReview()
    {
        if (!_scene.NeedsGeometryReview) return;
        PushUndo();
        _scene.NeedsGeometryReview = false;
    }

    public void DeleteSelected()
    {
        if (_selectedItems.Count == 0 && _selection.Count == 0) return;
        PushUndo();
        foreach (var path in SelectedPaths()) DrawingPathEditor.Delete(_scene, path);
        _scene.Dimensions.RemoveAll(d => _selectedItems.Contains(d.Id));
        _scene.Texts.RemoveAll(t => _selectedItems.Contains(t.Id));
        _scene.Leaders.RemoveAll(l => _selectedItems.Contains(l.Id));
        _scene.Hatches.RemoveAll(h => _selectedItems.Contains(h.Id));
        _scene.Frames.RemoveAll(f => _selectedItems.Contains(f.Id));
        _scene.DetailViews.RemoveAll(dv => _selectedItems.Contains(dv.Id));
        _scene.ClearReviewIfEmpty();
        _selectedItems.Clear();
        _selection.Clear();
        RefreshGeometry();
    }

    private static float DistanceToRectEdges(DrawingRect r, DrawingPoint p)
    {
        var tl = new DrawingPoint(r.Left, r.Top);
        var tr = new DrawingPoint(r.Right, r.Top);
        var br = new DrawingPoint(r.Right, r.Bottom);
        var bl = new DrawingPoint(r.Left, r.Bottom);
        return Math.Min(
            Math.Min(DistanceToSegment(p, tl, tr), DistanceToSegment(p, tr, br)),
            Math.Min(DistanceToSegment(p, br, bl), DistanceToSegment(p, bl, tl)));
    }

    private void BoxSelect(System.Windows.Point a, System.Windows.Point b, bool additive)
    {
        _pickCandidates.Clear();
        DrawingPoint ma = ScreenToModel(a);
        DrawingPoint mb = ScreenToModel(b);
        float minX = Math.Min(ma.X, mb.X);
        float maxX = Math.Max(ma.X, mb.X);
        float minY = Math.Min(ma.Y, mb.Y);
        float maxY = Math.Max(ma.Y, mb.Y);

        if (!additive)
        {
            _selection.Clear();
            _selectedItems.Clear();
        }
        var expanded = new HashSet<string>();
        bool crossing = b.X < a.X;
        if (_model != null)
        {
            for (int i = 0; i < _model.Polylines.Count; i++)
            {
                DrawingRect bbox = PolyBounds(_model.Polylines[i].BoundsPoints().ToList());
                var path = _model.Polylines[i];
                var window = DrawingRect.FromLTRB(minX, minY, maxX, maxY);
                if(IsLocked(path))continue;
                if (crossing ? PathIntersects(path, window) :
                    bbox.Left >= minX && bbox.Right <= maxX && bbox.Top >= minY && bbox.Bottom <= maxY)
                    if (!_scene.Groups.TryGetValue(path.PathId, out var group) || expanded.Add(group))
                        AddGroupSelection(path.PathId);
            }
        }
    }

    // ---------- 几何辅助 ----------

    private static DrawingRect PolyBounds(IReadOnlyList<DrawingPoint> points)
    {
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        foreach (DrawingPoint p in points)
        {
            minX = Math.Min(minX, p.X);
            minY = Math.Min(minY, p.Y);
            maxX = Math.Max(maxX, p.X);
            maxY = Math.Max(maxY, p.Y);
        }
        return DrawingRect.FromLTRB(minX, minY, maxX, maxY);
    }

    private static float DistanceToPolyline(DrawingPoint m, IReadOnlyList<DrawingPoint> points, bool closed)
    {
        float best = float.MaxValue;
        int count = closed ? points.Count : points.Count - 1;
        for (int i = 0; i < count; i++)
        {
            DrawingPoint a = points[i];
            DrawingPoint b = points[(i + 1) % points.Count];
            float d = DistanceToSegment(m, a, b);
            if (d < best)
            {
                best = d;
            }
        }
        return best;
    }

    private static float DistanceToSegment(DrawingPoint p, DrawingPoint a, DrawingPoint b)
    {
        float abx = b.X - a.X;
        float aby = b.Y - a.Y;
        float len2 = abx * abx + aby * aby;
        if (len2 <= 1e-12f)
        {
            return Distance(p, a);
        }
        float t = Math.Clamp(((p.X - a.X) * abx + (p.Y - a.Y) * aby) / len2, 0f, 1f);
        return Distance(p, new DrawingPoint(a.X + t * abx, a.Y + t * aby));
    }

    private static float Distance(DrawingPoint a, DrawingPoint b)
    {
        float dx = a.X - b.X;
        float dy = a.Y - b.Y;
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    private static float NiceSpacing(float v)
    {
        if (v <= 0)
        {
            return 100f;
        }
        float pow = MathF.Pow(10f, MathF.Floor(MathF.Log10(v)));
        float m = v / pow;
        float nice = m <= 1 ? 1 : m <= 2 ? 2 : m <= 5 ? 5 : 10;
        return nice * pow;
    }

    private static SKColor ParseColor(string hex, SKColor fallback)
    {
        try
        {
            string h = (hex ?? "").Trim().TrimStart('#');
            if (h.Length == 6)
            {
                byte r = Convert.ToByte(h.Substring(0, 2), 16);
                byte g = Convert.ToByte(h.Substring(2, 2), 16);
                byte b = Convert.ToByte(h.Substring(4, 2), 16);
                return new SKColor(r, g, b);
            }
        }
        catch
        {
            // 非法颜色回退默认。
        }
        return fallback;
    }
}
