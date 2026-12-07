using System.IO;
using System.Windows;
using System.Windows.Controls;
using RapidDraft.Installer.Core;

namespace RapidDraft.Installer;

public partial class MainWindow : Window
{
    private readonly PackageCatalog _catalog = PackageCatalog.Default();
    private readonly List<DetectedMaxInstallation> _installations = new();
    private readonly List<CheckBox> _checkboxes = new();

    public MainWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    private void Refresh()
    {
        _installations.Clear();
        _checkboxes.Clear();
        VersionPanel.Children.Clear();

        var versions = _catalog.Versions.ToDictionary(v => v.Year, v => v.RegistryVersion, StringComparer.OrdinalIgnoreCase);
        _installations.AddRange(MaxInstallationDetector.Detect(versions));

        foreach (DetectedMaxInstallation inst in _installations)
        {
            var cb = new CheckBox
            {
                Content = $"3ds Max {inst.Year}  —  {inst.InstallDirectory}",
                IsChecked = true,
                Margin = new Thickness(0, 3, 0, 3)
            };
            _checkboxes.Add(cb);
            VersionPanel.Children.Add(cb);
        }

        StatusText.Text = _installations.Count == 0
            ? "未检测到受支持的 3ds Max 版本（2022–2027）。"
            : $"已检测到 {_installations.Count} 个受支持版本，可开始安装。";
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => Refresh();

    private void InstallButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = new List<DetectedMaxInstallation>();
        for (int i = 0; i < _installations.Count; i++)
        {
            if (_checkboxes[i].IsChecked == true)
            {
                selected.Add(_installations[i]);
            }
        }
        if (selected.Count == 0)
        {
            StatusText.Text = "请至少勾选一个版本。";
            return;
        }

        string payloadDir = Path.Combine(AppContext.BaseDirectory, "payload");
        if (!Directory.Exists(payloadDir))
        {
            StatusText.Text = $"未找到 payload 目录：{payloadDir}\n请先执行发布步骤生成 payload。";
            return;
        }

        try
        {
            int total = 0;
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            foreach (DetectedMaxInstallation inst in selected)
            {
                var files = InstallerCore.Install(inst.InstallDirectory, localAppData, inst.Year, payloadDir);
                total += files.Count;
            }
            StatusText.Text = $"安装完成：已安装 {selected.Count} 个版本，共 {total} 个文件。";
        }
        catch (Exception ex)
        {
            StatusText.Text = "安装失败：" + ex.Message;
        }
    }
}
