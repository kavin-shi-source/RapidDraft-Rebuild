using System.Windows;
using System.Windows.Controls;
using RapidDraft.Core.Rendering;

namespace RapidDraft.App;

/// <summary>Choose projection directions before generating geometry, never mirror an existing drawing.</summary>
internal sealed class ProjectionViewDialog : Window
{
    public IReadOnlyList<string> SelectedViews { get; private set; } = Array.Empty<string>();

    public bool IncludeHidden{get;private set;}
    public double CreaseAngle{get;private set;}=30;
    public bool Append{get;private set;}

    public ProjectionViewDialog(string? activeView,bool hasDocument=false)
    {
        Title = "选择施工图视图";
        FontFamily = new System.Windows.Media.FontFamily("Microsoft YaHei");
        Width = 390;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock
        {
            Text = activeView == null
                ? "当前 Max 视口不是可识别的标准正交视图（或旧版脚本未传入），请选择方向。"
                : "检测到 Max 当前视口：" + activeView + "。默认生成与其对应的施工图。",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 12)
        });
        var checks = new Dictionary<string, CheckBox>();
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
        foreach (string view in OrthographicViews.Standard)
        {
            var check = new CheckBox
            {
                Content = view,
                IsChecked = activeView != null ? view == activeView : OrthographicViews.Default.Contains(view),
                Margin = new Thickness(0, 6, 0, 6)
            };
            checks.Add(view, check);
            grid.Children.Add(check);
        }
        panel.Children.Add(grid);
        var presets = new WrapPanel { Margin = new Thickness(0, 8, 0, 8) };
        AddPreset("当前视口", activeView == null ? null : new[] { activeView });
        AddPreset("标准三视图", OrthographicViews.Default);
        AddPreset("全部六视图", OrthographicViews.Standard);
        panel.Children.Add(presets);
        var angle=DimensionDialogFields.Number(panel,"特征边夹角阈值（0～90°，默认30°）","30");
        var hidden=new CheckBox{Content="显示遮挡线（虚线）",Margin=new Thickness(0,6,0,0)};panel.Children.Add(hidden);
        var append=new CheckBox{Content="追加为独立视图（排在当前图纸右侧）",IsEnabled=hasDocument,Margin=new Thickness(0,6,0,6)};panel.Children.Add(append);
        panel.Children.Add(new TextBlock
        {
            Text = "视图按世界坐标正交投影，毫米尺寸不变。重新生成会按现有流程提示替换旧图纸；已保存工程不会自动镜像。",
            TextWrapping = TextWrapping.Wrap
        });
        DimensionDialogFields.Buttons(panel, this, () =>
        {
            var selected = OrthographicViews.Standard.Where(view => checks[view].IsChecked == true).ToArray();
            if (selected.Length == 0)
            {
                MessageBox.Show(this, "请至少选择一个视图。", Title);
                return false;
            }
            if(!DimensionDialogFields.TryNumber(angle.Text,out float value)||value<0||value>90)
            {MessageBox.Show(this,"请输入0～90°的夹角。",Title);return false;}
            IncludeHidden=hidden.IsChecked==true;CreaseAngle=value;Append=append.IsChecked==true;
            SelectedViews = selected;
            return true;
        });
        Content = panel;

        void AddPreset(string label, IReadOnlyList<string>? views)
        {
            var button = new Button { Content = label, IsEnabled = views != null, Margin = new Thickness(0, 0, 6, 4), Padding = new Thickness(6, 3, 6, 3) };
            button.Click += (_, _) =>
            {
                if (views == null) return;
                foreach (var pair in checks) pair.Value.IsChecked = views.Contains(pair.Key);
            };
            presets.Children.Add(button);
        }
    }
}
