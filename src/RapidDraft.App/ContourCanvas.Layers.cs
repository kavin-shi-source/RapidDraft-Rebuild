using RapidDraft.Core.Export;
using RapidDraft.Core.Rendering;

namespace RapidDraft.App;

public partial class ContourCanvas
{
    private IReadOnlyList<ExportLayerInfo> _defaultLayers=LayerLibrary.Defaults();
    private readonly Dictionary<string, ExportLayerInfo> _layersById = new(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyList<ExportLayerInfo> ActiveLayers { get; private set; } = LayerLibrary.Defaults();
    public event Action? DrawingLayersChanged;

    private void RefreshLayerIndex()
    {
        ActiveLayers = LayerLibrary.Effective(_scene, _defaultLayers);
        _layersById.Clear();
        foreach (var layer in ActiveLayers) _layersById[layer.Id] = layer;
    }

    public void SetLayerDefaults(IReadOnlyList<ExportLayerInfo> layers)
    {
        _defaultLayers = layers;
        RefreshLayerIndex();
        DrawingLayersChanged?.Invoke();
    }

    private ExportLayerInfo? ResolveLayer(RenderPolyline path)
    {
        string? id = RapidDraft.Core.Geometry.DrawingPathEditor.LayerOf(_scene, path);
        return id != null && _layersById.TryGetValue(id, out var layer) ? layer : null;
    }

    public bool IsLocked(RenderPolyline path) => ResolveLayer(path)?.Locked == true;
    public bool UpdateLayerDefinitions(IReadOnlyList<ExportLayerInfo> layers)
    {
        if(!LayerLibrary.Valid(layers))return false;
        var hidden = layers.Where(layer => !layer.Visible).Select(layer => layer.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool hidesGeometry = hidden.Count > 0 && EffectiveModel.Polylines.Any(path =>
            RapidDraft.Core.Geometry.DrawingPathEditor.LayerOf(_scene, path) is string id && hidden.Contains(id));
        PushUndo();
        if (hidesGeometry) _scene.MarkGeometryChanged();
        _scene.LayerDefinitions = layers.Select(layer => layer.Clone()).ToList();
        RefreshGeometry();
        return true;
    }

    private IEnumerable<string> GroupMembers(string pathId)
    {
        if(_scene.Groups.TryGetValue(pathId,out var group))
            return EffectiveModel.Polylines.Where(p=>!IsLocked(p)&&_scene.Groups.TryGetValue(p.PathId,out var id)&&id==group).Select(p=>p.PathId);
        return new[]{pathId};
    }
    private void SelectPathGroup(string pathId,bool additive)
    {
        var members=GroupMembers(pathId).ToArray();
        if(additive&&members.All(_selection.Contains))foreach(var id in members)_selection.Remove(id);
        else foreach(var id in members)_selection.Add(id);
    }
    private void AddGroupSelection(string pathId)
    { foreach(var id in GroupMembers(pathId))_selection.Add(id); }

    public bool GroupSelected(bool ungroup)
    {
        var selected=SelectedPaths();if(selected.Count<(ungroup?1:2))return false;
        PushUndo();
        if(ungroup)
        {
            var groups=selected.Where(p=>_scene.Groups.ContainsKey(p.PathId)).Select(p=>_scene.Groups[p.PathId]).ToHashSet();
            foreach(var id in _scene.Groups.Where(kv=>groups.Contains(kv.Value)).Select(kv=>kv.Key).ToList())_scene.Groups.Remove(id);
        }
        else
        {
            string group="group-"+Guid.NewGuid().ToString("N");
            foreach(var path in selected)_scene.Groups[path.PathId]=group;
        }
        _sk.InvalidateVisual();return true;
    }
}
