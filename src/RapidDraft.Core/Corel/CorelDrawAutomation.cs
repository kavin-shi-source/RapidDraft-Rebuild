using System.Runtime.InteropServices;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("RapidDraft.Core.Tests")]

namespace RapidDraft.Core.Corel;

public sealed record CorelDrawResult(string OutputPath, bool ClosedApplication);

/// <summary>
/// 发送 SVG 到 CorelDRAW 并另存为 CDR（简化版，用 dynamic 免去 VGCore 互操作依赖）。
/// ⚠ 未经 CorelDRAW 实测：Import 走自动识别（按 .svg 扩展名），未做原生形状拟合/图层解锁。
/// </summary>
public static class CorelDrawAutomation
{
    public static Task<CorelDrawResult> SendAsync(string svgPath, string outputPath, CorelDrawInstallation installation, bool closeAfterSend)
    {
        var tcs = new TaskCompletionSource<CorelDrawResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                tcs.SetResult(Send(svgPath, outputPath, installation, closeAfterSend));
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });
        thread.IsBackground = true;
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return tcs.Task;
    }

    private static CorelDrawResult Send(string svgPath, string outputPath, CorelDrawInstallation installation, bool closeAfterSend)
    {
        Type type = Type.GetTypeFromProgID(installation.ProgId, throwOnError: false)
            ?? throw new InvalidOperationException($"无法创建 {installation.ProgId}，请确认该版本 CorelDRAW 已正确注册 COM。");
        string? dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        object? appObject = null;
        try
        {
            try
            {
                Guid clsid = type.GUID;
                GetActiveObject(ref clsid, IntPtr.Zero, out appObject);
            }
            catch
            {
                appObject = Activator.CreateInstance(type);
            }

            return WriteDocument(appObject!, svgPath, outputPath, CorelFileFormat.ForInstallation(installation).Version, closeAfterSend);
        }
        finally
        {
            if (appObject != null)
            {
                Marshal.ReleaseComObject(appObject);
            }
        }
    }

    internal static CorelDrawResult WriteDocument(object application, string svgPath, string outputPath,
        object version, bool closeAfterSend)
    {
        dynamic app = application;
        app.Visible = true;
        dynamic doc = app.CreateDocument();
        // COM activation can return a shared application, even after GetActiveObject failed.
        // The only object whose lifetime belongs to this export is the new document.
        try
        {
            doc.Unit = 3;
            doc.ActiveLayer.Import(svgPath);
            dynamic saveOptions = app.CreateStructSaveAsOptions();
            saveOptions.Version = (dynamic)version;
            saveOptions.Overwrite = true;
            doc.SaveAs(outputPath, saveOptions);
        }
        catch
        {
            if (closeAfterSend)
            {
                try { doc.Close(); }
                catch (Exception error) { System.Diagnostics.Trace.TraceWarning(error.Message); }
            }
            throw;
        }
        if (closeAfterSend) doc.Close();
        return new CorelDrawResult(outputPath, false);
    }

    [DllImport("oleaut32.dll", PreserveSig = false)]
    private static extern void GetActiveObject(ref Guid rclsid, nint reserved, [MarshalAs(UnmanagedType.Interface)] out object value);
}
