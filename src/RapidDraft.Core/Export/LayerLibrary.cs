using RapidDraft.Core.Settings;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Rendering;

namespace RapidDraft.Core.Export;

/// <summary>导出图层库：读取 export-layers.json，缺省时用内置三档。</summary>
public static class LayerLibrary
{
    public static IReadOnlyList<ExportLayerInfo> Defaults() => new List<ExportLayerInfo>
    {
        new ExportLayerInfo { Id = "thin", Name = "细线", WidthScale = 0.13f },
        new ExportLayerInfo { Id = "medium", Name = "中线", WidthScale = 0.25f },
        new ExportLayerInfo { Id = "thick", Name = "粗线", WidthScale = 0.5f }
    };

    public static bool Valid(IReadOnlyList<ExportLayerInfo> layers)=>layers.Count>0&&layers.All(l=>l.IsValid())&&
        layers.Select(l=>l.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count()==layers.Count&&
        layers.Select(l=>l.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()==layers.Count;

    public static IReadOnlyList<ExportLayerInfo> Effective(CanvasScene? scene,IReadOnlyList<ExportLayerInfo>? defaults) =>
        scene!=null&&Valid(scene.LayerDefinitions)?scene.LayerDefinitions:defaults??Defaults();

    public static ExportLayerInfo? Resolve(RenderPolyline path,CanvasScene? scene,IReadOnlyList<ExportLayerInfo> layers)
    {
        if(scene==null)return null;
        if(!scene.LayerAssignments.TryGetValue(path.PathId,out string? id)&&!scene.LayerAssignments.TryGetValue(path.ObjectId,out id))return null;
        return layers.FirstOrDefault(layer=>string.Equals(layer.Id,id,StringComparison.OrdinalIgnoreCase));
    }

    public static IReadOnlyList<ExportLayerInfo> Load()
    {
        var list = AppConfiguration.ReadJson<List<ExportLayerInfo>>("export-layers.json");
        return Valid(list) ? list : Defaults();
    }
}
