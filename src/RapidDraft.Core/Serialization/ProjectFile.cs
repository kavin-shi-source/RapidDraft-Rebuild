using RapidDraft.Core.Annotation;
using RapidDraft.Core.Document;
using RapidDraft.Core.Dimension;

namespace RapidDraft.Core.Serialization;

/// <summary>工程文件：导入的轮廓 + 用户标注内容。</summary>
public sealed class ProjectFile
{
    [System.Text.Json.Serialization.JsonRequired]
    public ContourDocument Source { get; set; } = new ContourDocument();

    [System.Text.Json.Serialization.JsonRequired]
    public CanvasScene Scene { get; set; } = new CanvasScene();
    public DimensionStyle? DimensionStyle { get; set; }
}
