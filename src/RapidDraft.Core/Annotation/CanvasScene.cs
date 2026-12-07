using RapidDraft.Core.Dimension;
using RapidDraft.Core.Hatch;

namespace RapidDraft.Core.Annotation;

/// <summary>用户在画布上创建的标注内容（区别于从 3ds Max 导入的轮廓几何）。</summary>
public sealed class CanvasScene
{
    public List<DimensionItem> Dimensions { get; } = new List<DimensionItem>();

    public List<TextItem> Texts { get; } = new List<TextItem>();

    public List<LeaderItem> Leaders { get; } = new List<LeaderItem>();

    public List<HatchItem> Hatches { get; } = new List<HatchItem>();

    public List<FrameItem> Frames { get; } = new List<FrameItem>();

    /// <summary>轮廓 objectId → 导出图层 Id。</summary>
    public Dictionary<string, string> LayerAssignments { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
}
