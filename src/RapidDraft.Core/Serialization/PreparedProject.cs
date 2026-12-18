using System.Drawing;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Export;
using RapidDraft.Core.Rendering;

namespace RapidDraft.Core.Serialization;

/// <summary>Resolve and validate a replacement without touching the active canvas or its history.</summary>
public sealed record PreparedProject(RenderModel Model, DimensionStyle Style, RectangleF Extent)
{
    public static PreparedProject Prepare(ProjectFile file, DimensionStyle defaults, IReadOnlyList<ExportLayerInfo> layers)
    {
        var scene = file.Scene;
        if (file.Source == null || scene == null || scene.Groups == null || scene.LayerAssignments == null ||
            scene.PathEdits == null || scene.DrawnPaths == null || scene.LayerDefinitions == null ||
            scene.Dimensions == null || scene.Leaders == null || scene.Texts == null ||
            scene.Frames == null || scene.Hatches == null || scene.DetailViews == null)
            throw new InvalidDataException("工程缺少必要的图纸或场景数据。");

        var style = (file.DimensionStyle?.IsValid() == true ? file.DimensionStyle : defaults).Copy();
        if (!style.IsValid()) style = new DimensionStyle();
        if (scene.LayerDefinitions.Count > 0 && !LayerLibrary.Valid(scene.LayerDefinitions))
            throw new InvalidDataException("工程图层无效。");
        foreach (var path in scene.DrawnPaths.Concat(scene.PathEdits.Values.OfType<RenderPolyline>())
                     .Concat(scene.DetailViews.SelectMany(d => d.Content)))
            if (path?.Points == null || path.Points.Count < 2 || path.ObjectId == null || path.PathId == null ||
                path.Curve is { IsValid: false } || path.Points.Any(p => !float.IsFinite(p.X) || !float.IsFinite(p.Y)))
                throw new InvalidDataException("工程路径无效。");
        foreach (var hatch in scene.Hatches)
            if (hatch?.Region == null || hatch.Region.Count < 3 || hatch.Holes == null ||
                hatch.Holes.Any(h => h == null || h.Count < 3) || hatch.Pattern?.Lines == null ||
                hatch.Pattern.Lines.Any(line => line?.Dashes == null || !float.IsFinite(line.DeltaY) ||
                    !float.IsFinite(line.Angle) || line.Dashes.Any(d => !float.IsFinite(d))) ||
                !float.IsFinite(hatch.Scale) || !float.IsFinite(hatch.Rotation))
                throw new InvalidDataException("工程填充无效。");

        var model = RenderModel.From(file.Source);
        var dto = ExportSceneDto.From(model, scene, style, layers);
        var extent = dto.BoundsIncludingDimensions();
        if (!float.IsFinite(extent.Right) || !float.IsFinite(extent.Bottom) ||
            !float.IsFinite(extent.Width) || !float.IsFinite(extent.Height) ||
            dto.Dimensions.Any(d => !float.IsFinite(d.Value)))
            throw new InvalidDataException("工程范围或标注超出数值范围。");
        return new PreparedProject(model, style, extent);
    }
}
