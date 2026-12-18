using System.Windows;
using System.Windows.Controls;

namespace Nova.Views;

public partial class WelcomeView : UserControl
{
    public WelcomeView() => InitializeComponent();

    public string Sub { set => SubText.Text = value; }

    /// <summary>Bármelyik kártya: a saját szövegét küldi el üzenetként.</summary>
    private void Card_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Content: string text }) (Window.GetWindow(this) as MainWindow)?.SendText(text);
    }
}
