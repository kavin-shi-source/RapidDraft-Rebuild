using System.Drawing;

namespace RapidDraft.Core.Export;

public sealed record PdfExportOptions(string Paper = "A3", string Orientation = "Auto", float ScaleDenominator = 0, bool OnePagePerFrame = false, float MarginMm = 10, bool MonochromeLines = true);

/// <summary>Bounded paper size, optional explicit 1:n scale, or centered fit.</summary>
public readonly record struct PdfPageLayout(RectangleF Bounds, float WidthMm, float HeightMm, float Scale, float OffsetX, float OffsetY)
{
    public static PdfPageLayout Fit(ExportSceneDto dto, PdfExportOptions? options=null, RectangleF? crop=null)
    {
        options??=new();
        var b=crop??dto.BoundsIncludingDimensions();
        if (!float.IsFinite(b.X) || !float.IsFinite(b.Y) || !float.IsFinite(b.Width) ||
            !float.IsFinite(b.Height) || b.Width <= 0 || b.Height <= 0)
            throw new InvalidDataException("PDF 图纸范围无效。");
        (float shortSide,float longSide)=options.Paper switch
        {
            "A0"=>(841,1189),"A1"=>(594,841),"A2"=>(420,594),"A3"=>(297,420),"A4"=>(210,297),
            _=>throw new ArgumentException("不支持的纸张。")
        };
        bool landscape=options.Orientation switch{"Auto"=>b.Width>=b.Height,"Landscape"=>true,"Portrait"=>false,_=>throw new ArgumentException("不支持的纸张方向。")};
        float width=landscape?longSide:shortSide,height=landscape?shortSide:longSide;
        float margin=options.MarginMm;
        if(!float.IsFinite(margin)||margin<0||margin*2>=Math.Min(width,height)||
           !float.IsFinite(options.ScaleDenominator)||options.ScaleDenominator<0)
            throw new ArgumentException("PDF 边距或比例非法。");
        float fit=Math.Min((width-2*margin)/b.Width,(height-2*margin)/b.Height);
        float scale=options.ScaleDenominator==0?fit:1f/options.ScaleDenominator;
        if(!float.IsFinite(scale)||scale<=0)throw new InvalidDataException("PDF 比例无效。");
        if(scale>fit*(1+1e-6f))throw new InvalidDataException($"指定比例不能放入 {options.Paper} 纸张；请使用至少 1:{Math.Ceiling(1/fit)} 或更大纸张。");
        return new(b,width,height,scale,(width-b.Width*scale)/2,(height-b.Height*scale)/2);
    }
}
