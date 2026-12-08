using System.Windows;
using System.Windows.Controls;
using RapidDraft.Core.Export;

namespace RapidDraft.App;

internal sealed class PdfExportDialog:Window
{
    public PdfExportOptions Options {get;private set;}=new();

    public PdfExportDialog(ExportSceneDto dto)
    {
        Title="PDF 出图设置";Width=410;SizeToContent=SizeToContent.Height;ResizeMode=ResizeMode.NoResize;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var panel=new StackPanel{Margin=new Thickness(16)};
        ComboBox Choice(string label,string[] choices,int index)
        {
            panel.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,6,0,3)});
            var box=new ComboBox{ItemsSource=choices,SelectedIndex=index};panel.Children.Add(box);return box;
        }
        var paper=Choice("纸张",new[]{"A0","A1","A2","A3","A4"},3);
        var orientation=Choice("方向",new[]{"自动","横向","纵向"},0);
        var scale=DimensionDialogFields.Number(panel,"比例 1:n（0 = 自动适配）","0");
        var margin=DimensionDialogFields.Number(panel,"边距（纸面 mm）","10");
        var pages=new CheckBox{Content="每个图框独立一页（裁剪至图框边界）",IsEnabled=dto.Frames.Count>0,Margin=new Thickness(0,8,0,0)};
        panel.Children.Add(pages);
        var monochrome = new CheckBox { Content = "黑白线稿（保留彩色平面填充）", IsChecked = true, Margin = new Thickness(0, 8, 0, 0) };
        panel.Children.Add(monochrome);
        panel.Children.Add(new TextBlock{Text="PDF 线宽使用纸面毫米，DXF/DWG 的模型尺寸不变。指定比例无法放入纸张时拒绝导出。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)});
        DimensionDialogFields.Buttons(panel,this,()=>
        {
            if(!DimensionDialogFields.TryNumber(scale.Text,out float denominator)||!DimensionDialogFields.TryNumber(margin.Text,out float pad))return Invalid("比例或边距无效。");
            var options=new PdfExportOptions((string)paper.SelectedItem,new[]{"Auto","Landscape","Portrait"}[orientation.SelectedIndex],denominator,pages.IsChecked==true,pad,monochrome.IsChecked==true);
            try
            {
                if(options.OnePagePerFrame)foreach(var frame in dto.Frames)PdfPageLayout.Fit(dto,options,frame.Bounds);
                else PdfPageLayout.Fit(dto,options);
            }
            catch(Exception ex){return Invalid(ex.Message);}
            Options=options;return true;
        });
        Content=panel;
        bool Invalid(string error){MessageBox.Show(this,error,Title);return false;}
    }
}
