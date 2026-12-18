using System.Windows;
using System.Windows.Controls;
using RapidDraft.Core.Annotation;

namespace RapidDraft.App;

internal sealed class FrameOptionsDialog : Window
{
    public FrameItem Frame { get; private set; } = new();
    public bool SelectedOnly { get; private set; }
    public float ModelMarginMm { get; private set; }
    public FrameOptionsDialog(bool hasSelection)
    {
        Title="图框与标题栏";Width=420;SizeToContent=SizeToContent.Height;ResizeMode=ResizeMode.NoResize;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var panel=new StackPanel{Margin=new Thickness(16)};
        var project=DimensionDialogFields.Number(panel,"工程名称","");
        var drawing=DimensionDialogFields.Number(panel,"图纸名称","");
        var number=DimensionDialogFields.Number(panel,"图号 / 页码","01");
        var scale=DimensionDialogFields.Number(panel,"比例说明（文字，不改变实际 PDF 比例）","按出图设置");
        var designer=DimensionDialogFields.Number(panel,"设计人","");
        var date=DimensionDialogFields.Number(panel,"日期",DateTime.Today.ToString("yyyy-MM-dd"));
        var margin=DimensionDialogFields.Number(panel,"模型边距（mm）","500");
        var selected=new CheckBox{Content="仅为选中轮廓生成图框",IsChecked=hasSelection,IsEnabled=hasSelection,Margin=new Thickness(0,8,0,0)};
        panel.Children.Add(selected);
        DimensionDialogFields.Buttons(panel,this,()=>
        {
            if(!DimensionDialogFields.TryNumber(margin.Text,out float m)||m<=0||m>1000000)
            {MessageBox.Show(this,"请输入有效正边距。",Title);return false;}
            Frame=new FrameItem{Structured=true,Title=project.Text.Trim(),DrawingName=drawing.Text.Trim(),
                SheetNumber=number.Text.Trim(),ScaleNote=scale.Text.Trim(),Designer=designer.Text.Trim(),Date=date.Text.Trim()};
            SelectedOnly=selected.IsChecked==true;ModelMarginMm=m;return true;
        });
        Content=panel;
    }
}

internal sealed class DetailOptionsDialog : Window
{
    public float Factor { get; private set; }=2f;
    public string Label { get; private set; }="局部详图";
    public DetailOptionsDialog()
    {
        Title="局部详图设置";Width=360;SizeToContent=SizeToContent.Height;ResizeMode=ResizeMode.NoResize;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var panel=new StackPanel{Margin=new Thickness(16)};
        var factor=DimensionDialogFields.Number(panel,"相对原图的放大倍率","2");
        var label=DimensionDialogFields.Number(panel,"详图编号或名称","局部详图 A");
        panel.Children.Add(new TextBlock{Text="详图是放大副本，不自动换算标注尺寸。施工尺寸以原模型为准。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)});
        DimensionDialogFields.Buttons(panel,this,()=>
        {
            if(!DimensionDialogFields.TryNumber(factor.Text,out float f)||f<0.1f||f>100)
            {MessageBox.Show(this,"倍率须在 0.1～100 之间。",Title);return false;}
            Factor=f;Label=label.Text.Trim();return true;
        });
        Content=panel;
    }
}
