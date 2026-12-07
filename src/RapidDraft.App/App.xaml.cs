using System.IO;
using System.Text.Json;
using System.Threading;
using System.Windows;
using RapidDraft.Core.Document;
using RapidDraft.Core.Export;
using RapidDraft.Core.Rendering;

namespace RapidDraft.App;

public partial class App : Application
{
    private static readonly JsonSerializerOptions Json = new JsonSerializerOptions();

    private static Mutex? _singleInstanceMutex;
    private static EventWaitHandle? _reloadEvent;
    private static string? _meshPath;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 无头导出：RapidDraft.App --export <json路径> <输出目录>
        if (e.Args.Length >= 3 && e.Args[0] == "--export")
        {
            try
            {
                RunHeadlessExport(e.Args[1], e.Args[2]);
                Shutdown(0);
            }
            catch (Exception ex)
            {
                File.WriteAllText(Path.Combine(e.Args[2], "error.txt"), ex.ToString());
                Shutdown(1);
            }
            return;
        }

        // 原始网格入口：RapidDraft.App --mesh <网格文件>（Max 侧 dump 网格，C# 提取剪影）
        if (e.Args.Length >= 2 && e.Args[0] == "--mesh")
        {
            _meshPath = e.Args[1];
            _singleInstanceMutex = new Mutex(true, "RapidDraft.App.SingleInstance", out bool createdNew);
            if (!createdNew)
            {
                // 已有实例在运行：通知它刷新，然后本实例退出（避免窗口累积）
                try
                {
                    EventWaitHandle? existing = EventWaitHandle.OpenExisting("RapidDraft.App.Reload");
                    existing.Set();
                }
                catch
                {
                }
                Shutdown(0);
                return;
            }
            _reloadEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "RapidDraft.App.Reload");

            var meshWindow = new MainWindow();
            MainWindow = meshWindow;
            meshWindow.Show();
            LoadMesh(meshWindow, e.Args[1]);
            ThreadPool.QueueUserWorkItem(_ => ReloadWatcher());
            return;
        }

        // 无头诊断：RapidDraft.App --mesh-export <网格文件> <输出目录>
        if (e.Args.Length >= 3 && e.Args[0] == "--mesh-export")
        {
            var objs = RawMeshReader.Read(e.Args[1]);
            var doc = SilhouetteExtractor.BuildDocument(objs);
            var dto = ExportSceneDto.From(RenderModel.From(doc));
            Directory.CreateDirectory(e.Args[2]);
            string baseName = Path.GetFileNameWithoutExtension(e.Args[1]);
            ExportService.Export(dto, "svg", Path.Combine(e.Args[2], baseName + ".svg"));
            ExportService.Export(dto, "dxf", Path.Combine(e.Args[2], baseName + ".dxf"));
            File.WriteAllText(Path.Combine(e.Args[2], "count.txt"), doc.Polylines.Count.ToString());
            Shutdown(0);
            return;
        }

        var window = new MainWindow();
        MainWindow = window;
        window.Show();

        // 参数：<json路径> [--pipe <名称>] [--max-version <年份>]
        if (e.Args.Length > 0 && !e.Args[0].StartsWith("--", StringComparison.Ordinal))
        {
            window.LoadFile(e.Args[0]);
        }
        for (int i = 0; i + 1 < e.Args.Length; i++)
        {
            if (e.Args[i] == "--pipe")
            {
                window.ConnectBridge(e.Args[i + 1]);
            }
        }
    }

    private static void LoadMesh(MainWindow window, string path)
    {
        try
        {
            var objs = RawMeshReader.Read(path, out string? activeView);
            if (objs.Count == 0 || !objs.Any(obj => obj.Faces.Count > 0))
                throw new InvalidDataException("没有可投影的网格。");
            var dialog = new ProjectionViewDialog(activeView) { Owner = window };
            if (dialog.ShowDialog() != true) return;
            var doc = SilhouetteExtractor.BuildDocument(objs, dialog.SelectedViews);
            if (doc.Polylines.Count == 0)
                throw new InvalidDataException("所选视图没有可见轮廓，请尝试其他方向。");
            window.LoadDocument(doc, "3ds Max 网格 · " + string.Join(" / ", dialog.SelectedViews));
        }
        catch (Exception ex)
        {
            MessageBox.Show("网格加载失败：" + ex.Message, "RapidDraft",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static void ReloadWatcher()
    {
        while (_reloadEvent != null)
        {
            try
            {
                _reloadEvent.WaitOne();
            }
            catch
            {
                break;
            }
            if (_meshPath == null)
            {
                continue;
            }
            Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                if (Application.Current.MainWindow is MainWindow w)
                {
                    LoadMesh(w, _meshPath);
                    w.Activate();
                }
            });
        }
    }

    private static void RunHeadlessExport(string jsonPath, string outDir)
    {
        var doc = JsonSerializer.Deserialize<ContourDocument>(File.ReadAllText(jsonPath), Json)
            ?? throw new InvalidDataException("文档内容为空。");
        var dto = ExportSceneDto.From(RenderModel.From(doc));

        Directory.CreateDirectory(outDir);
        string baseName = Path.GetFileNameWithoutExtension(jsonPath);
        ExportService.Export(dto, "svg", Path.Combine(outDir, baseName + ".svg"));
        ExportService.Export(dto, "pdf", Path.Combine(outDir, baseName + ".pdf"));
        ExportService.Export(dto, "dxf", Path.Combine(outDir, baseName + ".dxf"));
    }
}
