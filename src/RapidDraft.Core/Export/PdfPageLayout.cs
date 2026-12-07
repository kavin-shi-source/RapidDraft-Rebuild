using System.Drawing;

namespace RapidDraft.Core.Export;

/// <summary>A3 fit-to-page, centered, with 10 mm margins. CAD model coordinates are untouched.</summary>
public readonly record struct PdfPageLayout(RectangleF Bounds, float WidthMm, float HeightMm, float Scale, float OffsetX, float OffsetY)
{
    public static PdfPageLayout Fit(ExportSceneDto dto)
    {
        var b = dto.BoundsIncludingDimensions();
        if (!float.IsFinite(b.X) || !float.IsFinite(b.Y) || !float.IsFinite(b.Width) ||
            !float.IsFinite(b.Height) || b.Width <= 0 || b.Height <= 0)
            throw new InvalidDataException("PDF 图纸范围无效。");
        float width = b.Width >= b.Height ? 420f : 297f;
        float height = b.Width >= b.Height ? 297f : 420f;
        float scale = Math.Min((width - 20f) / b.Width, (height - 20f) / b.Height);
        if (!float.IsFinite(scale) || scale <= 0) throw new InvalidDataException("PDF 比例无效。");
        return new(b, width, height, scale, (width - b.Width * scale) / 2f, (height - b.Height * scale) / 2f);
    }
}
