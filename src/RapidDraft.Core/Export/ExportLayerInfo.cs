namespace RapidDraft.Core.Export;

/// <summary>导出图层定义（对应 export-layers.json）。</summary>
public sealed class ExportLayerInfo
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    /// <summary>线宽（毫米）。</summary>
    public float WidthScale { get; set; } = 0.2f;

    public bool Dashed { get; set; }

    /// <summary>淡显百分比（0~100）。</summary>
    public float Fade { get; set; } = 100f;
    public bool Visible { get; set; } = true;
    public bool Locked { get; set; }
    public string ColorHex { get; set; } = "";
    public ExportLayerInfo Clone() => (ExportLayerInfo)MemberwiseClone();
    public bool IsValid() => !string.IsNullOrWhiteSpace(Id) && !string.IsNullOrWhiteSpace(Name) && Name.Length<=255 &&
        !Name.Any(c=>char.IsControl(c)||"<>/\\\":;?*|=,".Contains(c)) &&
        float.IsFinite(WidthScale)&&WidthScale>=0.01f&&WidthScale<=5f&&float.IsFinite(Fade)&&Fade>=0&&Fade<=100&&
        (string.IsNullOrEmpty(ColorHex)||TryRgb(ColorHex,out _,out _,out _));

    public static bool TryRgb(string? value,out byte r,out byte g,out byte b)
    {
        r=g=b=0;
        if(value==null||value.Length!=7||value[0]!='#'||!int.TryParse(value[1..],System.Globalization.NumberStyles.HexNumber,System.Globalization.CultureInfo.InvariantCulture,out int color))return false;
        r=(byte)(color>>16);g=(byte)(color>>8);b=(byte)color;return true;
    }
}
