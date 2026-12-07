using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace RapidDraft.App;

/// <summary>简单的文字输入对话框（用于文本/引线内容输入）。</summary>
public sealed class TextInputDialog : Window
{
    private readonly TextBox _box = new TextBox();

    public string Value => _box.Text;

    public TextInputDialog(string title, string initialValue = "", string? instruction = null)
    {
        Title = title;
        FontFamily = new System.Windows.Media.FontFamily("Microsoft YaHei");
        Width = 430;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;

        var panel = new StackPanel { Margin = new Thickness(14) };
        panel.Children.Add(new TextBlock { Text = "文字内容：", Margin = new Thickness(0, 0, 0, 6) });
        if (!string.IsNullOrWhiteSpace(instruction))
            panel.Children.Add(new TextBlock { Text = instruction, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        _box.Text = initialValue;
        InputMethod.SetIsInputMethodEnabled(_box, true);
        _box.MinHeight = 26;
        _box.Margin = new Thickness(0, 0, 0, 12);
        panel.Children.Add(_box);

        var ok = new Button
        {
            Content = "确定",
            IsDefault = true,
            MinWidth = 84,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        ok.Click += (_, _) => DialogResult = true;
        var cancel = new Button { Content = "取消", IsCancel = true, MinWidth = 84, Margin = new Thickness(0, 0, 8, 0) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        panel.Children.Add(buttons);

        Content = panel;
        Loaded += (_, _) => { _box.Focus(); _box.SelectAll(); };
    }
}
