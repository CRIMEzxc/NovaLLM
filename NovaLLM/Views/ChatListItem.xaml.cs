using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Nova.Models;

namespace Nova.Views;

public partial class ChatListItem : UserControl
{
    public ChatListItem() => InitializeComponent();

    private MainWindow? Main => Window.GetWindow(this) as MainWindow;
    private Chat? Chat => DataContext as Chat;

    private void Pin_Click(object sender, RoutedEventArgs e) { if (Chat is not null) Main?.Engine.TogglePin(Chat); }
    private void Delete_Click(object sender, RoutedEventArgs e) { if (Chat is not null) Main?.DeleteChat(Chat); }

    private void Rename_Click(object sender, RoutedEventArgs e)
    {
        if (Chat is null) return;
        RenameBox.Text = Chat.Title;
        Chat.IsRenaming = true;
        UpdateLayout(); // a mező csak azután kaphat fókuszt, hogy láthatóvá vált
        RenameBox.Focus();
        RenameBox.SelectAll();
    }

    private void RenameBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { FinishRename(true); e.Handled = true; }
        if (e.Key == Key.Escape) { FinishRename(false); e.Handled = true; }
    }

    private void RenameBox_LostFocus(object sender, KeyboardFocusChangedEventArgs e) => FinishRename(true);

    private void FinishRename(bool keep)
    {
        if (Chat is not { IsRenaming: true } chat) return;
        chat.IsRenaming = false;
        if (keep) Main?.Engine.Rename(chat, RenameBox.Text);
    }
}
