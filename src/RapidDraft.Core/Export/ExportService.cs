namespace RapidDraft.Core.Export;

public static class ExportService
{
    public static void Export(ExportSceneDto dto, string format, string path, PdfExportOptions? pdfOptions = null)
    {
        switch (format.ToLowerInvariant())
        {
            case "svg":
                WriteAtomically(path, stage=>File.WriteAllText(stage,SvgRenderer.Render(dto)));
                break;
            case "dxf":
                WriteDxf(dto, path);
                break;
            case "dwg":
                ExportDwg(dto, path);
                break;
            case "pdf":
                WriteAtomically(path,stage=>{using var output=File.Create(stage);PdfRenderer.Render(dto,output,pdfOptions);});
                break;
            default:
                throw new NotSupportedException($"不支持的导出格式：{format}");
        }
    }

    // Stage beside the destination so a failed serializer cannot truncate a previous drawing.
    private static void WriteDxf(ExportSceneDto dto, string path) =>
        WriteAtomically(path,stage=>{using var output=File.Create(stage);DxfRenderer.Write(dto,output);});

    private static void WriteAtomically(string path,Action<string> write)
    {
        string target = Path.GetFullPath(path);
        string directory = Path.GetDirectoryName(target)!;
        string stage = Path.Combine(directory, ".RapidDraft_" + Guid.NewGuid().ToString("N") + Path.GetExtension(target));
        try
        {
            write(stage);
            if (File.Exists(target)) File.Replace(stage, target, null);
            else File.Move(stage, target);
        }
        finally
        {
            if (File.Exists(stage)) File.Delete(stage);
        }
    }

    private static void ExportDwg(ExportSceneDto dto, string path)
    {
        string dxf = Path.Combine(Path.GetTempPath(), "RapidDraft_" + Guid.NewGuid().ToString("N") + ".dxf");
        bool success = false;
        try
        {
            WriteDxf(dto, dxf);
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
