namespace RapidDraft.Core.Document;

/// <summary>
/// 圆弧/贝塞尔跨度元数据。仅用于编辑（区分角点与曲线内部点、弧检测、偏移）。
/// 渲染与导出不消费它——曲线已经以高密度采样点的形式固化在 <see cref="ContourPolyline.Points"/> 里。
/// 与原版一致：本类不带 [JsonPropertyName]，JSON 字段为 PascalCase（Bezier/Start/End）。
/// </summary>
public sealed class ContourArcSpan
{
    public bool Bezier { get; set; }

    public int Start { get; set; }

    public int End { get; set; }
}
