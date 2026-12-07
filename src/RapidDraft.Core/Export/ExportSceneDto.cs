using System.Drawing;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Hatch;
using RapidDraft.Core.Rendering;

namespace RapidDraft.Core.Export;

/// <summary>
/// 本地导出渲染器的输入契约。M1 用固定默认（单图层 "0"、线宽 0.2mm、
/// 隐藏线虚线且 ×0.75、淡显 100、比例 1:1）；真实图层管理随 M2 落地。
/// </summary>
public sealed class ExportSceneDto
{
    public const float DefaultWidth = 0.2f;
    public const float HiddenLineWidthFactor = 0.75f;
    public const float FullFade = 100f;
    public const string DefaultLayer = "0";

    public List<ExportPolylineDto> Polylines { get; } = new List<ExportPolylineDto>();

    public List<DimensionGeometry> Dimensions { get; } = new List<DimensionGeometry>();

    public List<TextItem> Texts { get; } = new List<TextItem>();

    public List<LeaderItem> Leaders { get; } = new List<LeaderItem>();

    public List<HatchItem> Hatches { get; } = new List<HatchItem>();

    public List<FrameItem> Frames { get; } = new List<FrameItem>();

    public RectangleF Bounds { get; set; }

    public static ExportSceneDto From(RenderModel model, CanvasScene? scene = null, DimensionStyle? dimensionStyle = null)
    {
        var dto = new ExportSceneDto { Bounds = model.Bounds };
        foreach (RenderPolyline rp in model.Polylines)
        {
            dto.Polylines.Add(new ExportPolylineDto
            {
                Points = rp.Points,
                Closed = rp.Closed,
                CadLayer = DefaultLayer,
                Width = rp.HiddenLine ? DefaultWidth * HiddenLineWidthFactor : DefaultWidth,
                Dashed = rp.HiddenLine,
                Fade = FullFade
            });
        }

        if (scene != null)
        {
            var style = dimensionStyle ?? new DimensionStyle();
            foreach (DimensionItem d in scene.Dimensions)
            {
                dto.Dimensions.Add(DimensionGeometry.Compute(d, style));
            }
            foreach (TextItem t in scene.Texts)
            {
                dto.Texts.Add(t);
            }
            foreach (LeaderItem l in scene.Leaders)
            {
                dto.Leaders.Add(l);
            }
            foreach (HatchItem h in scene.Hatches)
            {
                dto.Hatches.Add(h);
            }
            foreach (FrameItem f in scene.Frames)
            {
                dto.Frames.Add(f);
            }
        }
        return dto;
    }
}
