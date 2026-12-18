using System.Windows;
using System.Windows.Controls;
using Nova.Controls;
using Nova.Models;

namespace Nova.Views;

public partial class BotMessage : UserControl
{
    public BotMessage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            if (DataContext is not ChatMessage { IsFresh: true } m) return;
            m.IsFresh = false;
            Motion.Play(this, Entrance.Up, 90);
        };
    }

    private MainWindow? Main => Window.GetWindow(this) as MainWindow;

    private void Copy_Click(object sender, RoutedEventArgs e) { if (DataContext is ChatMessage m) Main?.CopyText(m.Text); }
    private void Speak_Click(object sender, RoutedEventArgs e)
    {
        if (Services.Speaker.IsSpeaking) { Services.Speaker.Stop(); return; }
        if (DataContext is ChatMessage m && Services.Speaker.Say(m.Text) is { } problem) Main?.ShowToast(problem);
    }

    private void Redo_Click(object sender, RoutedEventArgs e) => Main?.Regenerate();
}
