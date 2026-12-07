namespace RapidDraft.Core.Hatch;

/// <summary>PAT 图案里的一条线族：angle, x, y, deltaX, deltaY[, dash...]。</summary>
public sealed class PatLineFamily
{
    /// <summary>角度（度）。</summary>
    public float Angle;

    public float X;

    public float Y;

    /// <summary>沿线方向的相位偏移。</summary>
    public float DeltaX;

    /// <summary>线族间距（法向）。</summary>
    public float DeltaY;

    /// <summary>虚线周期（正=画、负=空、0=点）；空=实线。</summary>
    public List<float> Dashes = new List<float>();
}

/// <summary>一个填充图案（*name,desc 头 + 若干线族）。</summary>
public sealed class PatPattern
{
    public string Name { get; set; } = "";

    public string Description { get; set; } = "";

    public List<PatLineFamily> Lines { get; } = new List<PatLineFamily>();
}
