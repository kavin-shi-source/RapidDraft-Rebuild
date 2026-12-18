using System.IO;
using System.IO.Pipes;
using System.Text;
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
    private const string ReloadPipe="RapidDraft.App.MeshReload";
    private readonly CancellationTokenSource _shutdown=new();
    private readonly SemaphoreSlim _importGate=new(1,1);

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) => TraceStartup("Unhandled UI exception: " + args.Exception);
        TraceStartup("Startup: " + string.Join(" ", e.Args));
        try
        {
            await StartAsync(e);
        }
        catch (Exception ex)
        {
            TraceStartup("Startup failed: " + ex);
            if (!e.Args.Contains("--startup-smoke"))
                MessageBox.Show("3AD 启动失败：" + ex.Message + "\n诊断日志：" + StartupLog, "3AD", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private static string StartupLog => Path.Combine(Path.GetTempPath(), "3AD-startup.log");

    private static void TraceStartup(string message)
    {
        try { File.AppendAllText(StartupLog, $"{DateTimeOffset.Now:O} [{Environment.ProcessId}] {message}{Environment.NewLine}"); }
        catch { /* Logging must never prevent startup. */ }
    }

    private async Task StartAsync(StartupEventArgs e)
    {
        if (e.Args.Length == 2 && e.Args[0] == "--startup-smoke")
        {
            var choices = new Queue<MessageBoxResult>(new[] { MessageBoxResult.Cancel, MessageBoxResult.Yes });
            var smokeWindow = new MainWindow(() => choices.Dequeue());
            MainWindow = smokeWindow;
            smokeWindow.Show();
            await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            smokeWindow.VerifyStartupCommands();
            if (choices.Count != 0) throw new InvalidOperationException("Missing save confirmations.");
            File.WriteAllText(e.Args[1], "OK: WPF drawing, saved revisions, cancelled close, same-file reopen, fill selection and review verified.");
            Shutdown(0);
            return;
        }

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
            _singleInstanceMutex = new Mutex(true, "RapidDraft.App.SingleInstance", out bool createdNew);
            if (!createdNew)
            {
                try
                {
                    using var client=new NamedPipeClientStream(".",ReloadPipe,PipeDirection.InOut,PipeOptions.Asynchronous);
                    await client.ConnectAsync(6000);
                    using var writer=new StreamWriter(client,new UTF8Encoding(false),1024,true){AutoFlush=true};
                    using var reader=new StreamReader(client,Encoding.UTF8,false,1024,true);
                    await writer.WriteLineAsync(Path.GetFullPath(e.Args[1]));
                    using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(6));
                    if(await reader.ReadLineAsync(timeout.Token)!="OK")throw new IOException("现有窗口未确认导入请求。");
                    Shutdown(0);
                }
                catch(Exception ex)
                {
                    TraceStartup("Reload notification failed: " + ex);
                    MessageBox.Show("无法通知现有窗口，请关闭旧窗口后重新从 Max 启动： "+ex.Message,"3AD");
                    Shutdown(1);
                }
                return;
            }

            TraceStartup("Creating mesh window");
            var meshWindow=new MainWindow();
            MainWindow=meshWindow;
            meshWindow.Show();
            TraceStartup("Mesh window shown");
            _=RunReloadServer(_shutdown.Token);
            await LoadMeshAsync(meshWindow,e.Args[1],_shutdown.Token);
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

    private async Task LoadMeshAsync(MainWindow window,string path,CancellationToken token)
    {
        bool entered=false;
        try
        {
            await _importGate.WaitAsync(token);entered=true;
            TraceStartup("Reading mesh: " + path);
            window.SetImportStatus("正在读取 Max 网格…");
            var input=await Task.Run(()=>{
                var meshes=RawMeshReader.Read(path, out string? view, retainNormals: false);
                return (Meshes:meshes,View:view);
            },token);
            if(input.Meshes.Count==0||!input.Meshes.Any(obj=>obj.Faces.Count>0))
                throw new InvalidDataException("没有可投影的网格。");
            if(!window.IsLoaded||token.IsCancellationRequested)return;
            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            window.Activate();
            TraceStartup("Showing projection options");
            var settings=new ProjectionViewDialog(input.View,window.HasDocument){Owner=window};
            if(settings.ShowDialog()!=true) { window.SetImportStatus("已取消导入。"); TraceStartup("Projection cancelled"); return; }
            var views=settings.SelectedViews.ToArray();
            bool append=settings.Append,hidden=settings.IncludeHidden;
            double angle=settings.CreaseAngle;
            window.SetImportStatus("正在提取轮廓与消隐，窗口可响应…");
            window.IsEnabled=false;
            ContourDocument document;
            try
            {
                document=await Task.Run(()=>SilhouetteExtractor.BuildDocument(input.Meshes,views,hidden,angle,token),token);
            }
            finally{window.IsEnabled=true;}
            if(!window.IsLoaded||token.IsCancellationRequested)return;
            if(document.Polylines.Count==0)throw new InvalidDataException("所选视图没有可见轮廓。");
            TraceStartup($"Projection completed: {document.Polylines.Count} paths");
            if(append&&window.HasDocument)window.AppendProjection(document);
            else window.LoadDocument(document,"3ds Max 网格 · "+string.Join(" / ",views));
        }
        catch(OperationCanceledException)when(token.IsCancellationRequested){}
        catch(Exception ex)
        {
            TraceStartup("Mesh load failed: " + ex);
            if(window.IsLoaded) { window.SetImportStatus("网格加载失败。"); MessageBox.Show(window,"网格加载失败："+ex.Message+"\n诊断日志："+StartupLog,"3AD",MessageBoxButton.OK,MessageBoxImage.Warning); }
        }
        finally
        {
            if(entered)_importGate.Release();
            // Only delete files created by the new script under the OS temp root.
            try
            {
                string full=Path.GetFullPath(path);
                if(full.StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase)&&
                   Path.GetFileName(full).StartsWith("rdmesh-",StringComparison.Ordinal)&&Path.GetExtension(full)==".txt")File.Delete(full);
            }
            catch{}
        }
    }

    private async Task RunReloadServer(CancellationToken token)
    {
        while(!token.IsCancellationRequested)
        {
            try
            {
                using var server=new NamedPipeServerStream(ReloadPipe,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync(token).ConfigureAwait(false);
                using var reader=new StreamReader(server,Encoding.UTF8,false,1024,true);
                using var writer=new StreamWriter(server,new UTF8Encoding(false),1024,true){AutoFlush=true};
                using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
                deadline.CancelAfter(TimeSpan.FromSeconds(6));
                string? path=await reader.ReadLineAsync(deadline.Token).ConfigureAwait(false);
                if(!string.IsNullOrWhiteSpace(path)&&path.Length<32768&&File.Exists(path))
                {
                    await writer.WriteLineAsync("OK").ConfigureAwait(false);
                    await writer.FlushAsync(deadline.Token).ConfigureAwait(false);
                    _=Dispatcher.BeginInvoke(new Action(async ()=>{
                        if(MainWindow is MainWindow window)await LoadMeshAsync(window,path,token);
                    }));
                }
                else await writer.WriteLineAsync("ERROR").ConfigureAwait(false);
            }
            catch(OperationCanceledException)when(token.IsCancellationRequested){break;}
            catch(IOException){}
            catch(OperationCanceledException){}
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _shutdown.Cancel();
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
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
