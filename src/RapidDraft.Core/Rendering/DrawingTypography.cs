using SkiaSharp;

namespace RapidDraft.Core.Rendering;

/// <summary>Common drawing font for the canvas and PDF; use the installed system font, never ship font files.</summary>
public static class DrawingTypography
{
    public const string Family = "Microsoft YaHei";
    public const string SvgFontFamilies = "Microsoft YaHei, Noto Sans CJK SC, sans-serif";

    private static readonly Lazy<SKTypeface> Face = new(ResolveTypeface);

    public static SKFont CreateFont(float size) => new SKFont { Typeface = Face.Value, Size = size };

    private static SKTypeface ResolveTypeface()
    {
        var face = SKTypeface.FromFamilyName(Family, SKFontStyle.Normal);
        if (face != null && face.FamilyName.Equals(Family, StringComparison.OrdinalIgnoreCase))
            return face;

        // Some Windows editions do not have the optional Chinese fonts installed.
        // Ask the platform for a font supporting Simplified Chinese.
        var fallback = SKFontManager.Default.MatchCharacter(Family, SKFontStyle.Normal, new[] { "zh-Hans" }, (int)'中');
        if (fallback != null)
            return fallback;
        return face ?? SKTypeface.Default;
    }
}
