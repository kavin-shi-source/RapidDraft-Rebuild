namespace RapidDraft.Core.Export;

/// <summary>DWG 转换结果。</summary>
public sealed record AutoCadDwgConversionResult(bool Success, string? ConsolePath = null, string? Error = null)
{
    public static AutoCadDwgConversionResult Failed(string error) => new(false, null, error);
}
