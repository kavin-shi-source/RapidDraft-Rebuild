using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using RapidDraft.Core.Document;
using RapidDraft.Core.Export;
using RapidDraft.Core.Rendering;
using RapidDraft.Core.Settings;

namespace RapidDraft.App;

public partial class MainWindow : Window
{
    private static readonly JsonSerializerOptions Json = new JsonSerializerOptions();

    private ContourDocument? _document;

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
            _document = doc;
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
        if (_document == null)
        {
            StatusText.Text = "没有可导出的内容。";
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "导出",
            Filter = "SVG 矢量图 (*.svg)|*.svg|PDF 文档 (*.pdf)|*.pdf|DXF 图纸 (*.dxf)|*.dxf",
            FileName = "drawing"
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            var dto = ExportSceneDto.From(RenderModel.From(_document));
            string format = Path.GetExtension(dialog.FileName).TrimStart('.').ToLowerInvariant();
            ExportService.Export(dto, format, dialog.FileName);
            StatusText.Text = $"已导出：{dialog.FileName}";
        }
        catch (Exception ex)
        {
            MessageBox.Show("导出失败：" + ex.Message, "RapidDraft",
                MessageBoxButton.OK, MessageBoxImage.Error);
            StatusText.Text = "导出失败";
        }
    }
}
