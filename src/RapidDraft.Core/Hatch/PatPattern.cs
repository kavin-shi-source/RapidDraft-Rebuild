namespace RapidDraft.Core.Hatch;

/// <summary>PAT 图案里的一条线族：angle, x, y, deltaX, deltaY[, dash...]。</summary>
public sealed class PatLineFamily
{
    /// <summary>角度（度）。</summary>
    public float Angle { get; set; }

    public float X { get; set; }

    public float Y { get; set; }

    /// <summary>沿线方向的相位偏移。</summary>
    public float DeltaX { get; set; }

    /// <summary>线族间距（法向）。</summary>
    public float DeltaY { get; set; }

    /// <summary>虚线周期（正=画、负=空、0=点）；空=实线。</summary>
    public List<float> Dashes { get; set; } = new List<float>();
}

/// <summary>一个填充图案（*name,desc 头 + 若干线族）。</summary>
public sealed class PatPattern
{
    public string Name { get; set; } = "";

    public string Description { get; set; } = "";

    public List<PatLineFamily> Lines { get; set; } = new List<PatLineFamily>();

    public PatPattern Clone()
    {
        var p = new PatPattern { Name = Name, Description = Description };
        foreach (PatLineFamily l in Lines)
        {
            p.Lines.Add(new PatLineFamily
            {
                Angle = l.Angle,
                X = l.X,
                Y = l.Y,
                DeltaX = l.DeltaX,
                DeltaY = l.DeltaY,
                Dashes = new List<float>(l.Dashes)
            });
        }
        return p;
    }
}
