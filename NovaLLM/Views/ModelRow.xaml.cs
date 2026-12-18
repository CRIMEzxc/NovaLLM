using System.Windows;
using System.Windows.Controls;
using Nova.Services;

namespace Nova.Views;

public partial class ModelRow : UserControl
{
    public ModelRow() => InitializeComponent();

    private void Size_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: ModelSize size }) (Window.GetWindow(this) as MainWindow)?.Download(size.PullName);
    }
}
