using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace RapidDraft.Installer;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        bool smoke = e.Args.Length == 2 && e.Args[0] == "--startup-smoke";
        try
        {
            var window = new MainWindow();
            MainWindow = window;
            window.Show();
            if (!smoke) return;
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            if (!window.IsLoaded || !window.IsEnabled)
                throw new InvalidOperationException("Installer window did not load.");
            RapidDraft.Branding.WindowBranding.VerifyAssets(window);
            RapidDraft.Installer.Core.InstallerCore.ValidatePayload(Path.Combine(AppContext.BaseDirectory, "payload"));
            File.WriteAllText(e.Args[1], "OK: installer window and both icon resources loaded.");
            Shutdown(0);
        }
        catch (Exception ex)
        {
            try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "3AD-startup.log"), ex + Environment.NewLine); }
            catch { }
            if (!smoke) MessageBox.Show("3AD 安装程序启动失败：" + ex.Message, "3AD");
            Shutdown(1);
        }
    }
}
