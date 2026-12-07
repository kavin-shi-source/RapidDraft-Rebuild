using System.Windows;
using System.Windows.Controls;

namespace RapidDraft.App;

/// <summary>简单的文字输入对话框（用于文本/引线内容输入）。</summary>
public sealed class TextInputDialog : Window
{
    private readonly TextBox _box = new TextBox();

    public string Value => _box.Text;

    public TextInputDialog(string title)
    {
        Title = title;
        Width = 380;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;

        var panel = new StackPanel { Margin = new Thickness(14) };
        panel.Children.Add(new TextBlock { Text = "文字内容：", Margin = new Thickness(0, 0, 0, 6) });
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
        panel.Children.Add(ok);

        Content = panel;
        Loaded += (_, _) => _box.Focus();
    }
}
