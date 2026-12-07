using System.Windows;

namespace RapidDraft.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var window = new MainWindow();
        MainWindow = window;
        window.Show();

        // 参数：<json路径> [--pipe <名称>]。M1 只消费 json 路径，--pipe 留 M4。
        if (e.Args.Length > 0 && !e.Args[0].StartsWith("--", StringComparison.Ordinal))
        {
            window.LoadFile(e.Args[0]);
        }
    }
}
