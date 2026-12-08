using RapidDraft.Core.Geometry;
using RapidDraft.Core.Rendering;
using DrawingPoint=System.Drawing.PointF;

namespace RapidDraft.App;

public partial class ContourCanvas
{
    private bool IsLineEditTool()=>_tool is CanvasTool.OffsetPath or CanvasTool.TrimPath or CanvasTool.ExtendPath or CanvasTool.StretchPath;

    private RenderPolyline? PreviewLineEdit(DrawingPoint point)
    {
        var target=SelectedPaths().SingleOrDefault();
        if(target==null)return null;
        if(_tool==CanvasTool.OffsetPath)return PathEditingOperations.Offset(target,point);
        if(_drawingPoints.Count==0)return null;
        if(_tool==CanvasTool.StretchPath)return PathEditingOperations.AdjustEnd(target,_drawingPoints[0],point);
        var boundary=_model?.Polylines.Where(p=>p.PathId!=target.PathId&&PathEditingOperations.IsLine(p))
            .OrderBy(p=>DistanceToPolyline(point,p.Points,false)).FirstOrDefault();
        if(boundary==null||DistanceToPolyline(point,boundary.Points,false)>8f/_zoom)return null;
        return PathEditingOperations.TrimOrExtend(target,_drawingPoints[0],boundary,_tool==CanvasTool.ExtendPath);
    }

    private void HandleLineEdit(DrawingPoint point)
    {
        if(_tool!=CanvasTool.OffsetPath&&_drawingPoints.Count==0)
        { _drawingPoints.Add(point);_sk.InvalidateVisual();return; }
        var result=PreviewLineEdit(point);
        if(result==null){DrawingStatus?.Invoke("没有有效的编辑结果，请检查端点或边界。");return;}
        PushUndo();
        if(_tool==CanvasTool.OffsetPath)
        {
            var original=SelectedPaths()[0];
            result=DrawingPathEditor.Copy(_scene,result,DrawingPathEditor.LayerOf(_scene,original));
        }
        else DrawingPathEditor.Replace(_scene,result);
        _drawingPoints.Clear();_snap=null;RefreshGeometry();
        DrawingStatus?.Invoke("已编辑轮廓，请复核现有标注。");
    }

    public bool JoinSelectedPaths()
    {
        var paths=SelectedPaths();
        if(paths.Count<2)return false;
        string? layer=DrawingPathEditor.LayerOf(_scene,paths[0]);
        if(paths.Any(p=>DrawingPathEditor.LayerOf(_scene,p)!=layer))return false;
        var joined=PathEditingOperations.Join(paths);
        if(joined==null)return false;
        PushUndo();
        foreach(var path in paths)DrawingPathEditor.Delete(_scene,path);
        _scene.DrawnPaths.Add(joined);
        if(layer!=null)_scene.LayerAssignments[joined.PathId]=layer;
        _selection.Clear();_selection.Add(joined.PathId);RefreshGeometry();return true;
    }

    public bool CornerSelected(float amount,bool fillet)
    {
        var paths=SelectedPaths();
        if(paths.Count!=2||paths[0].View!=paths[1].View||paths[0].HiddenLine!=paths[1].HiddenLine)return false;
        string? layer=DrawingPathEditor.LayerOf(_scene,paths[0]);
        if(DrawingPathEditor.LayerOf(_scene,paths[1])!=layer)return false;
        var result=PathEditingOperations.Corner(paths[0],paths[1],amount,fillet);
        if(result==null)return false;
        PushUndo();
        DrawingPathEditor.Replace(_scene,result.Value.A);
        DrawingPathEditor.Replace(_scene,result.Value.B);
        var connector=result.Value.Connector;
        connector.HiddenLine=paths[0].HiddenLine;
        _scene.DrawnPaths.Add(connector);
        if(layer!=null)_scene.LayerAssignments[connector.PathId]=layer;
        _selection.Add(connector.PathId);RefreshGeometry();return true;
    }

    public int RepairSelectedPaths(float tolerance=1f)
    {
        var paths=SelectedPaths();
        if(paths.Count==0)return 0;
        var repairs=new List<RenderPolyline>();
        foreach(var path in paths)
        {
            if(path.Closed||path.Curve!=null||path.Points.Count<4||
                Distance(path.Points[0],path.Points[^1])>tolerance)continue;
            var copy=path.Clone();copy.Points.RemoveAt(copy.Points.Count-1);
            if(copy.Points.Distinct().Count()<3)continue;
            copy.Closed=true;repairs.Add(copy);
        }
        if(repairs.Count==0)return 0;
        PushUndo();
        foreach(var path in repairs)DrawingPathEditor.Replace(_scene,path);
        RefreshGeometry();return repairs.Count;
    }
}
