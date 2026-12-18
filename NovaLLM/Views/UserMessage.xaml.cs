using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Nova.Controls;
using Nova.Models;

namespace Nova.Views;

public partial class UserMessage : UserControl
{
    public UserMessage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            if (DataContext is not ChatMessage m) return;
            Bubble.Visibility = m.Content.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (!m.IsFresh) return;
            m.IsFresh = false;
            Motion.Play(this, Entrance.Up);
        };
    }

    private MainWindow? Main => Window.GetWindow(this) as MainWindow;

    private void Copy_Click(object sender, RoutedEventArgs e) { if (DataContext is ChatMessage m) Main?.CopyText(m.Content); }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ChatMessage m) return;
        EditBox.Text = m.Content;
        Show(true);
        EditBox.Focus();
        EditBox.CaretIndex = EditBox.Text.Length;
    }

    private void Show(bool editing)
    {
        Editor.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
        TextView.Visibility = editing ? Visibility.Collapsed : Visibility.Visible;
        Bubble.Visibility = Visibility.Visible;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Show(false);

    private void Resend_Click(object sender, RoutedEventArgs e)
    {
        Show(false);
        if (DataContext is ChatMessage m) Main?.EditMessage(m, EditBox.Text);
    }

    private void EditBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Show(false); e.Handled = true; }
        if (e.Key == Key.Enter && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) { Resend_Click(sender, e); e.Handled = true; }
    }
}
