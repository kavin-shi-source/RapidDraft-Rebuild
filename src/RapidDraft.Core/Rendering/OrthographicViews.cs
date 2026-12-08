namespace RapidDraft.Core.Rendering;

/// <summary>
/// A right-handed orthographic camera frame: X right on paper, Y up on paper,
/// depth toward the observer. The same frame is used for outlines and occlusion.
/// </summary>
public static class OrthographicViews
{
    public static IReadOnlyList<string> Standard { get; } =
        Array.AsReadOnly(new[] { "顶视图", "前视图", "左视图", "右视图", "后视图", "底视图" });

    public static IReadOnlyList<string> Default { get; } =
        Array.AsReadOnly(new[] { "顶视图", "前视图", "左视图" });

    public static string? FromMaxViewport(string? type) => type?.Trim().TrimStart('#').ToLowerInvariant() switch
    {
        "view_top" => "顶视图",
        "view_bottom" => "底视图",
        "view_front" => "前视图",
        "view_back" => "后视图",
        "view_left" => "左视图",
        "view_right" => "右视图",
        _ => null
    };

    public static (double X, double Y, double Depth) Project(string view, double x, double y, double z) =>
        view switch
        {
            "顶视图" => (x, y, z),
            "底视图" => (x, -y, -z),
            "前视图" => (x, z, -y),
            "后视图" => (-x, z, y),
            "左视图" => (-y, z, -x),
            "右视图" => (y, z, x),
            _ => throw new ArgumentException("不支持的正交视图：" + view, nameof(view))
        };
}
