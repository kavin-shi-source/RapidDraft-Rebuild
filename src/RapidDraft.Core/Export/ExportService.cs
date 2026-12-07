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
            case "dwg":
                ExportDwg(dto, path);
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

    private static void ExportDwg(ExportSceneDto dto, string path)
    {
        string dxf = Path.Combine(Path.GetTempPath(), "RapidDraft_" + Guid.NewGuid().ToString("N") + ".dxf");
        bool success = false;
        try
        {
            File.WriteAllText(dxf, DxfRenderer.Render(dto));
            AutoCadDwgConversionResult result = AutoCadDwgConverter.Convert(dxf, path);
            if (!result.Success)
            {
                throw new InvalidDataException((result.Error ?? "DWG 转换失败。") + "；中间 DXF：" + dxf);
            }
            success = true;
        }
        finally
        {
            if (success && File.Exists(dxf))
            {
                File.Delete(dxf);
            }
        }
    }
}
