using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using RapidDraft.Core.Dimension;

namespace RapidDraft.App;

/// <summary>Small shared dialog helpers; dimension options are stored in model millimetres.</summary>
internal static class DimensionDialogFields
{
    public static TextBox Number(StackPanel panel, string label, string value)
    {
        panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 6, 0, 3) });
        var box = new TextBox { Text = value, MinHeight = 25 };
        panel.Children.Add(box);
        return box;
    }

    public static bool TryNumber(string text, out float value) =>
        (float.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value) ||
         float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) && float.IsFinite(value);

    public static void Buttons(StackPanel panel, Window window, Func<bool> accept)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        var ok = new Button { Content = "确定", IsDefault = true, MinWidth = 76, Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) => { if (accept()) window.DialogResult = true; };
        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 76 };
        row.Children.Add(ok);
        row.Children.Add(cancel);
        panel.Children.Add(row);
    }
}

public sealed class DimensionTextSizeDialog : Window
{
    public float TextSize { get; private set; }
    public int Scope { get; private set; }

    public DimensionTextSizeDialog(float current)
    {
        Title = "标注字号";
        Width = 360;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new StackPanel { Margin = new Thickness(14) };
        var size = DimensionDialogFields.Number(panel, "字高（模型 mm，随图纸比例缩放）", current.ToString("g", CultureInfo.CurrentCulture));
        var scope = new ComboBox { Margin = new Thickness(0, 8, 0, 0), SelectedIndex = 0 };
        scope.Items.Add("仅设置新建标注默认字号");
        scope.Items.Add("调整选中的已有标注");
        scope.Items.Add("调整当前图纸全部已有标注");
        scope.SelectedIndex = 0;
        panel.Children.Add(scope);
        DimensionDialogFields.Buttons(panel, this, () =>
        {
            if (!DimensionDialogFields.TryNumber(size.Text, out float value) || !DimensionStyle.IsValidTextSize(value))
            {
                MessageBox.Show(this, "请输入 1～100000 mm 的有效字高。", Title);
                return false;
            }
            TextSize = value;
            Scope = scope.SelectedIndex;
            return true;
        });
        Content = panel;
        Loaded += (_, _) => { size.Focus(); size.SelectAll(); };
    }
}

public sealed class AutoDimensionDialog : Window
{
    public AutoDimensionOptions Options { get; private set; } = new();
    public bool SelectedOnly { get; private set; }

    public AutoDimensionDialog(float defaultSize, bool hasSelection)
    {
        Title = "自动标注设置";
        Width = 430;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new StackPanel { Margin = new Thickness(14) };
        var minimum = DimensionDialogFields.Number(panel, "最小独立尺寸（mm，0 表示不限制）", "300");
        var maximum = DimensionDialogFields.Number(panel, "最大独立尺寸（mm，留空表示不限制）", "");
        var size = DimensionDialogFields.Number(panel, "标注字高（mm）", defaultSize.ToString("g", CultureInfo.CurrentCulture));
        CheckBox Check(string label, bool value)
        {
            var box = new CheckBox { Content = label, IsChecked = value, Margin = new Thickness(0, 6, 0, 0) };
            panel.Children.Add(box);
            return box;
        }
        var horizontal = Check("水平尺寸", true);
        var vertical = Check("垂直尺寸", true);
        var individual = Check("对象独立尺寸（按范围筛选）", true);
        var overall = Check("保留整体尺寸（不受范围限制）", true);
        var selected = Check("仅对选中对象标注", hasSelection);
        selected.IsEnabled = hasSelection;
        var compact = Check("合并重复尺寸、错开重叠尺寸行", true);
        panel.Children.Add(new TextBlock { Text = "取消独立尺寸即可仅生成总尺寸。重新生成会替换当前图纸全部旧自动标注（包括其他范围），保留手工标注；可撤销。", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) });
        DimensionDialogFields.Buttons(panel, this, () =>
        {
            float? upper = null;
            if (!string.IsNullOrWhiteSpace(maximum.Text))
            {
                if (!DimensionDialogFields.TryNumber(maximum.Text, out float parsed)) return Invalid();
                upper = parsed;
            }
            if (!DimensionDialogFields.TryNumber(minimum.Text, out float lower) || lower < 0 ||
                (upper.HasValue && upper.Value < lower) ||
                !DimensionDialogFields.TryNumber(size.Text, out float height) || !DimensionStyle.IsValidTextSize(height) ||
                (horizontal.IsChecked != true && vertical.IsChecked != true) ||
                (individual.IsChecked != true && overall.IsChecked != true)) return Invalid();
            Options = new AutoDimensionOptions
            {
                MinimumSize = lower, MaximumSize = upper, TextSize = height,
                Horizontal = horizontal.IsChecked == true, Vertical = vertical.IsChecked == true,
                IncludeIndividual = individual.IsChecked == true, IncludeOverall = overall.IsChecked == true,
                Compact = compact.IsChecked == true
            };
            SelectedOnly = selected.IsChecked == true;
            return true;
        });
        Content = panel;

        bool Invalid()
        {
            MessageBox.Show(this, "请检查尺寸范围、字高和标注类型。最大尺寸不能小于最小尺寸，至少选择一个方向和一种标注类型。", Title);
            return false;
        }
    }
}
