using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using RapidDraft.Core.Dimension;

namespace RapidDraft.App;

internal sealed class DrawingStyleDialog : Window
{
    public DimensionStyle StyleValue { get; private set; }
    public bool ApplyTextHeight {get;private set;}

    public DrawingStyleDialog(DimensionStyle source)
    {
        StyleValue=source;
        Title="标注样式管理";
        Width=440;SizeToContent=SizeToContent.Height;MaxHeight=700;ResizeMode=ResizeMode.NoResize;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var panel=new StackPanel{Margin=new Thickness(16)};
        string F(float v)=>v.ToString("g",CultureInfo.CurrentCulture);
        ComboBox Choice(string name,string[] values,int selected)
        {
            panel.Children.Add(new TextBlock{Text=name,Margin=new Thickness(0,6,0,3)});
            var box=new ComboBox{ItemsSource=values,SelectedIndex=selected};
            panel.Children.Add(box);return box;
        }
        var unit=Choice("显示单位（原始模型仍为 mm）",new[]{"mm","cm","m"},Array.IndexOf(new[]{"mm","cm","m"},source.DisplayUnit));
        var precision=Choice("小数位数",Enumerable.Range(0,7).Select(i=>i.ToString()).ToArray(),source.Precision);
        var arrow=Choice("标注端点",new[]{"实心箭头","实心圆点","建筑斜线"},source.ArrowType);
        var showUnit=new CheckBox{Content="显示单位",IsChecked=source.ShowUnit,Margin=new Thickness(0,8,0,0)};panel.Children.Add(showUnit);
        var height=DimensionDialogFields.Number(panel,"新建字高（mm）",F(source.DefaultTextSize));
        var apply=new CheckBox{Content="同时调整所有已有标注的字高",Margin=new Thickness(0,6,0,0)};panel.Children.Add(apply);
        var size=DimensionDialogFields.Number(panel,"箭头/端点大小（mm，0 自动）",F(source.ArrowSize));
        var gap=DimensionDialogFields.Number(panel,"文字距尺寸线（字高倍数，0.65～10）",F(source.TextGapFactor));
        var origin=DimensionDialogFields.Number(panel,"尺寸界线起点间隙（mm）",F(source.OriginOffset));
        var beyond=DimensionDialogFields.Number(panel,"尺寸界线外伸量（mm）",F(source.ExtensionBeyond));
        DimensionDialogFields.Buttons(panel,this,()=>
        {
            if(!DimensionDialogFields.TryNumber(height.Text,out float h)||!DimensionDialogFields.TryNumber(size.Text,out float s)||
               !DimensionDialogFields.TryNumber(gap.Text,out float g)||!DimensionDialogFields.TryNumber(origin.Text,out float o)||
               !DimensionDialogFields.TryNumber(beyond.Text,out float b)||unit.SelectedItem is not string u)return Invalid();
            var next=new DimensionStyle{DefaultTextSize=h,ArrowSize=s,TextGapFactor=g,OriginOffset=o,ExtensionBeyond=b,
                ArrowType=arrow.SelectedIndex,Precision=precision.SelectedIndex,DisplayUnit=u,ShowUnit=showUnit.IsChecked==true,
                AvoidTextOverlap=source.AvoidTextOverlap};
            if(!next.IsValid())return Invalid();
            StyleValue=next;ApplyTextHeight=apply.IsChecked==true;return true;
        });
        Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        bool Invalid(){MessageBox.Show(this,"请输入有效的非负样式参数。",Title);return false;}
    }
}
