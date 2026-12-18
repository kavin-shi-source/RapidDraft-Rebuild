using RapidDraft.Core.Dimension;
using RapidDraft.Core.Hatch;
using RapidDraft.Core.Rendering;
using RapidDraft.Core.Export;

namespace RapidDraft.Core.Annotation;

/// <summary>用户在画布上创建的标注内容（区别于从 3ds Max 导入的轮廓几何）。</summary>
public sealed class CanvasScene
{
    // Edits are in laid-out model coordinates. Null is a deletion tombstone.
    public Dictionary<string, RenderPolyline?> PathEdits { get; set; } = new(StringComparer.Ordinal);
    public List<RenderPolyline> DrawnPaths { get; set; } = new();
    public List<ExportLayerInfo> LayerDefinitions { get; set; } = new();
    public Dictionary<string,string> Groups { get; set; } = new(StringComparer.Ordinal);
    public bool HasGeometryEdits() => PathEdits.Count != 0 || DrawnPaths.Count != 0;

    public List<DimensionItem> Dimensions { get; set; } = new List<DimensionItem>();

    public List<TextItem> Texts { get; set; } = new List<TextItem>();

    public List<LeaderItem> Leaders { get; set; } = new List<LeaderItem>();

    public List<HatchItem> Hatches { get; set; } = new List<HatchItem>();

    public List<FrameItem> Frames { get; set; } = new List<FrameItem>();

    public List<DetailViewItem> DetailViews { get; set; } = new List<DetailViewItem>();

    /// <summary>轮廓 objectId → 导出图层 Id。</summary>
    public Dictionary<string, string> LayerAssignments { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    private bool _reviewPending;
    public bool NeedsGeometryReview
    {
        get => _reviewPending && HasAnnotations();
        set => _reviewPending = value;
    }

    private bool HasAnnotations() => Dimensions.Count > 0 || Hatches.Count > 0 || DetailViews.Count > 0 ||
        Texts.Count > 0 || Leaders.Count > 0;

    public void MarkGeometryChanged() => _reviewPending = HasAnnotations();

    public void ClearReviewIfEmpty()
    {
        if (!HasAnnotations()) _reviewPending = false;
    }

    /// <summary>Approximate snapshot cost including editable geometry, excluding the immutable source model.</summary>
    public long EstimateHistoryBytes()
    {
        long bytes = 1024L + 192L * (LayerAssignments.Count + Groups.Count + LayerDefinitions.Count +
            Dimensions.Count + Texts.Count + Frames.Count + PathEdits.Count + DrawnPaths.Count);
        foreach (var path in DrawnPaths) bytes += 8L * path.Points.Count;
        foreach (var path in PathEdits.Values) bytes += 8L * (path?.Points.Count ?? 0);
        foreach (var leader in Leaders) bytes += 192L + 8L * (leader.Points?.Count ?? 0);
        foreach (var detail in DetailViews)
            foreach (var path in detail.Content) bytes += 192L + 8L * path.Points.Count;
        foreach (var hatch in Hatches)
        {
            bytes += 256L + 8L * hatch.Region.Count;
            foreach (var hole in hatch.Holes) bytes += 48L + 8L * hole.Count;
            foreach (var line in hatch.Pattern.Lines) bytes += 128L + 4L * line.Dashes.Count;
        }
        return bytes;
    }

    public CanvasScene Clone()
    {
        var c = new CanvasScene { NeedsGeometryReview = NeedsGeometryReview };
        foreach (var edit in PathEdits) c.PathEdits[edit.Key] = edit.Value?.Clone();
        foreach (var path in DrawnPaths) c.DrawnPaths.Add(path.Clone());
        foreach (var layer in LayerDefinitions)c.LayerDefinitions.Add(layer.Clone());
        foreach(var entry in Groups)c.Groups[entry.Key]=entry.Value;
        foreach (DimensionItem d in Dimensions) c.Dimensions.Add(d.Clone());
        foreach (TextItem t in Texts) c.Texts.Add(t.Clone());
        foreach (LeaderItem l in Leaders) c.Leaders.Add(l.Clone());
        foreach (HatchItem h in Hatches) c.Hatches.Add(h.Clone());
        foreach (FrameItem f in Frames) c.Frames.Add(f.Clone());
        foreach (DetailViewItem dv in DetailViews) c.DetailViews.Add(dv.Clone());
        foreach (KeyValuePair<string, string> kv in LayerAssignments) c.LayerAssignments[kv.Key] = kv.Value;
        return c;
    }
}
