using System.Windows;
using System.Windows.Controls;

namespace Nova.Controls;

public partial class CodeBox : UserControl
{
    public static readonly DependencyProperty CodeProperty =
        DependencyProperty.Register(nameof(Code), typeof(string), typeof(CodeBox), new PropertyMetadata(""));
    public static readonly DependencyProperty CodeLanguageProperty =
        DependencyProperty.Register(nameof(CodeLanguage), typeof(string), typeof(CodeBox), new PropertyMetadata("code"));

    public string Code { get => (string)GetValue(CodeProperty); set => SetValue(CodeProperty, value); }
    public string CodeLanguage { get => (string)GetValue(CodeLanguageProperty); set => SetValue(CodeLanguageProperty, value); }

    public CodeBox() => InitializeComponent();

    private async void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (!Services.ClipboardHelper.Copy(Code)) return;
        CopyButton.Content = "Copied";
        await Task.Delay(1200);
        CopyButton.Content = "Copy";
    }
}
