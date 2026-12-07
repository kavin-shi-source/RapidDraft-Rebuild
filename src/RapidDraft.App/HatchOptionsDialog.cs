using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using RapidDraft.Core.Hatch;

namespace RapidDraft.App;

internal sealed class HatchOptionsDialog:Window
{
    public PatPattern Pattern{get;private set;}=PatHatchPatterns.Cross(100);
    public float ScaleValue{get;private set;}=1;
    public float RotationValue{get;private set;}

    public HatchOptionsDialog()
    {
        Title="填充设置";Width=420;SizeToContent=SizeToContent.Height;ResizeMode=ResizeMode.NoResize;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var panel=new StackPanel{Margin=new Thickness(16)};
        var diagonal=PatHatchPatterns.Horizontal(100);diagonal.Name="45° 斜线";diagonal.Lines[0].Angle=45;
        var patterns=new ObservableCollection<PatPattern>{PatHatchPatterns.Cross(100),PatHatchPatterns.Horizontal(100),PatHatchPatterns.Vertical(100),diagonal,PatHatchPatterns.Solid()};
        patterns[0].Name="十字线";patterns[1].Name="水平线";patterns[2].Name="垂直线";
        var choice=new ComboBox{ItemsSource=patterns,DisplayMemberPath="Name",SelectedIndex=0};
        panel.Children.Add(choice);
        var import=new Button{Content="导入 PAT 图案…",Margin=new Thickness(0,8,0,0)};
        import.Click+=(_,_)=>{
            var file=new Microsoft.Win32.OpenFileDialog{Filter="PAT 图案 (*.pat)|*.pat"};
            if(file.ShowDialog(this)!=true)return;
            try{var loaded=PatHatchPatterns.Parse(PatHatchPatterns.ReadFile(file.FileName));foreach(var p in loaded.Where(p=>p.Lines.Count>0))patterns.Add(p);if(loaded.Count>0)choice.SelectedItem=patterns[^1];}
            catch(Exception ex){MessageBox.Show(this,ex.Message,Title);}
        };
        panel.Children.Add(import);
        var scale=DimensionDialogFields.Number(panel,"图案比例（越大越稀疏）","1");
        var rotation=DimensionDialogFields.Number(panel,"旋转角（度）","0");
        DimensionDialogFields.Buttons(panel,this,()=>{
            if(choice.SelectedItem is not PatPattern pattern||!DimensionDialogFields.TryNumber(scale.Text,out float s)||s<=0||
                !DimensionDialogFields.TryNumber(rotation.Text,out float r)){MessageBox.Show(this,"请选择图案并输入有效比例及角度。",Title);return false;}
            Pattern=pattern.Clone();ScaleValue=s;RotationValue=r;return true;
        });
        Content=panel;
    }
}
