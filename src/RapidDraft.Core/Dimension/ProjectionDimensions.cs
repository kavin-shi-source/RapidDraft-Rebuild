using System.Drawing;
using RapidDraft.Core.Document;

namespace RapidDraft.Core.Dimension;

/// <summary>把文档里的投影标注（ProjectionDimensions）转换为可渲染的 DimensionItem 列表。</summary>
public static class ProjectionDimensions
{
    public static List<DimensionItem> ToDimensions(ContourDocument document, float textSize = 140f)
    {
        var dims = new List<DimensionItem>();
        foreach (DrawingObjectInfo obj in document.DrawingObjects)
        {
            foreach (ProjectionDimensionInfo proj in obj.ProjectionDimensions)
            {
                PointF center = proj.Center.Length >= 2 ? new PointF(proj.Center[0], proj.Center[1]) : default;
                foreach (ProjectionDimensionAxis axis in proj.Axes)
                {
                    if (axis.A.Length < 2 || axis.B.Length < 2)
                    {
                        continue;
                    }
                    var first = new PointF(axis.A[0], axis.A[1]);
                    var second = new PointF(axis.B[0], axis.B[1]);
                    dims.Add(new DimensionItem
                    {
                        Id = "projection-" + Guid.NewGuid().ToString("N"),
                        Kind = "Aligned",
                        First = first,
                        Second = second,
                        LinePosition = center,
                        TextSize = textSize
                    });
                }
            }
        }
        return dims;
    }
}
