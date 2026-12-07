namespace RapidDraft.Core.Export;

public static class ExportService
{
    public static void Export(ExportSceneDto dto, string format, string path)
    {
        switch (format.ToLowerInvariant())
        {
            case "svg":
                File.WriteAllText(path, SvgRenderer.Render(dto));
                break;
            case "dxf":
                File.WriteAllText(path, DxfRenderer.Render(dto));
                break;
            case "pdf":
                using (FileStream fs = File.Create(path))
                {
                    PdfRenderer.Render(dto, fs);
                }
                break;
            default:
                throw new NotSupportedException($"不支持的导出格式：{format}");
        }
    }
}
