namespace RapidDraft.Core.Settings;

/// <summary>画布配色（appearance.json）。M1 被画布消费。</summary>
public sealed class AppearanceSettings
{
    public string Interface { get; set; } = "#6F6F6F";

    public string Outline { get; set; } = "#1E1E1E";

    public string HiddenLine { get; set; } = "#8A8A8A";

    public string Grid { get; set; } = "#2A2A2A";

    public string Dimension { get; set; } = "#3D8BFF";

    public string Frame { get; set; } = "#8FA4BC";
}
