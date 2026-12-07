using RapidDraft.Core.Settings;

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

    public static IReadOnlyList<ExportLayerInfo> Load()
    {
        var list = AppConfiguration.ReadJson<List<ExportLayerInfo>>("export-layers.json");
        return list.Count > 0 ? list : Defaults();
    }
}
