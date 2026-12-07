using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using RapidDraft.Core.Document;
using RapidDraft.Core.Rendering;
using RapidDraft.Core.Settings;

namespace RapidDraft.App;

public partial class MainWindow : Window
{
    private static readonly JsonSerializerOptions Json = new JsonSerializerOptions();

    public MainWindow()
    {
        InitializeComponent();
        Canvas.SetAppearance(AppConfiguration.ReadJson<AppearanceSettings>("appearance.json"));
    }

    /// <summary>载入场景 JSON；失败弹窗提示并开空画布，不崩溃。</summary>
    public void LoadFile(string path)
    {
        try
        {
            string json = File.ReadAllText(path);
            var doc = JsonSerializer.Deserialize<ContourDocument>(json, Json)
                ?? throw new InvalidDataException("文档内容为空。");
            var model = RenderModel.From(doc);
            Canvas.SetModel(model);
            Canvas.FitToView();
            StatusText.Text = $"已加载：{Path.GetFileName(path)}（{model.Polylines.Count} 条轮廓）";
        }
        catch (Exception ex)
        {
            MessageBox.Show("加载失败：" + ex.Message, "RapidDraft",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            StatusText.Text = "加载失败";
        }
    }

    private void FitButton_Click(object sender, RoutedEventArgs e) => Canvas.FitToView();

    private void GridToggle_Click(object sender, RoutedEventArgs e) => Canvas.SetGridVisible(GridToggle.IsChecked == true);

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        // 导出接线在任务 11 完成；此处保留入口。
        StatusText.Text = "导出功能将在后续任务接入。";
    }
}
