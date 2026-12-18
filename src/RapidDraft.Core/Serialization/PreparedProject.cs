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

        if (scene.Dimensions.Any(d => d == null || !DimensionStyle.IsValidTextSize(d.TextSize)) ||
            scene.Leaders.Any(l => l == null || l.Text == null || !float.IsFinite(l.TextSize) || l.TextSize <= 0) ||
            scene.Texts.Any(t => t == null || t.Value == null || !float.IsFinite(t.Size) || t.Size <= 0 || !float.IsFinite(t.Rotation)) ||
            scene.Frames.Any(f => f == null || f.Title == null || f.Bounds.Width <= 0 || f.Bounds.Height <= 0) ||
            scene.DetailViews.Any(v => v?.Content == null || !float.IsFinite(v.Factor * v.Radius) || v.Factor <= 0 || v.Radius <= 0))
            throw new InvalidDataException("工程标注、图框或详图无效。");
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
                    !float.IsFinite(line.Angle) || !float.IsFinite(line.DeltaX) ||
                    !float.IsFinite(line.X) || !float.IsFinite(line.Y) || line.Dashes.Any(d => !float.IsFinite(d))) ||
                !float.IsFinite(hatch.Scale) || !float.IsFinite(hatch.Rotation))
                throw new InvalidDataException("工程填充无效。");

        var model = RenderModel.From(file.Source);
        ValidatePaths(model, scene);
        int repaired = NormalizeAnnotationIds(scene);
        var dto = ExportSceneDto.From(model, scene, style, layers);
        var extent = dto.BoundsIncludingDimensions();
        if (!float.IsFinite(extent.Right) || !float.IsFinite(extent.Bottom) ||
            !float.IsFinite(extent.Width) || !float.IsFinite(extent.Height) ||
            dto.Dimensions.Any(d => !float.IsFinite(d.Value)))
            throw new InvalidDataException("工程范围或标注超出数值范围。");
        return new PreparedProject(model, style, extent) { RepairedIds = repaired };
    }

    public int RepairedIds { get; private init; }

    private static void ValidatePaths(RenderModel source, Annotation.CanvasScene scene)
    {
        var original = source.Polylines.Select(p => p.PathId).ToHashSet(StringComparer.Ordinal);
        var ids = original.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, edit) in scene.PathEdits)
            if (!original.Contains(key) || (edit != null && edit.PathId != key))
                throw new InvalidDataException("工程中的路径修改无法匹配原轮廓：" + key);
        foreach (var path in scene.DrawnPaths)
            if (string.IsNullOrWhiteSpace(path.PathId) || !ids.Add(path.PathId))
                throw new InvalidDataException("手绘路径缺少唯一标识，无法安全区分图元。");
        foreach (var (key, group) in scene.Groups)
            if (!ids.Contains(key) || string.IsNullOrWhiteSpace(group))
                throw new InvalidDataException("编组成员引用无效：" + key);
    }

    // Annotation IDs are selection keys only. No persistent geometry references depend on them.
    private static int NormalizeAnnotationIds(Annotation.CanvasScene scene)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        int count = 0;
        string Unique(string? id, string prefix)
        {
            if (!string.IsNullOrWhiteSpace(id) && ids.Add(id)) return id;
            count++;
            string fresh;
            do { fresh = prefix + Guid.NewGuid().ToString("N"); } while (!ids.Add(fresh));
            return fresh;
        }
        foreach (var d in scene.Dimensions) d.Id = Unique(d.Id, d.Id?.StartsWith("auto-", StringComparison.Ordinal) == true ? "auto-" : "dim-");
        foreach (var t in scene.Texts) t.Id = Unique(t.Id, "text-");
        foreach (var l in scene.Leaders) l.Id = Unique(l.Id, "leader-");
        foreach (var f in scene.Frames) f.Id = Unique(f.Id, "frame-");
        foreach (var h in scene.Hatches) h.Id = Unique(h.Id, "hatch-");
        foreach (var d in scene.DetailViews) d.Id = Unique(d.Id, "detail-");
        return count;
    }
}
