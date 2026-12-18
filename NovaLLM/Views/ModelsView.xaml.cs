using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Nova.Services;

namespace Nova.Views;

public partial class ModelsView : UserControl
{
    private readonly MainWindow? _main;
    private CancellationTokenSource? _search;
    private string? _deleteArmed;

    public ModelsView() => InitializeComponent();

    public ModelsView(MainWindow main)
    {
        _main = main;
        InitializeComponent();
        List.DataContext = main.Engine.Provider;
        DownloadBar.DataContext = main.Downloads;
        main.Engine.StatusChanged += Refresh;
        Unloaded += (_, _) => { main.Engine.StatusChanged -= Refresh; _search?.Cancel(); };
        if (!main.Engine.Provider.CanDownload) MineTab.IsChecked = true;
        Show();
        Loaded += (_, _) => SearchBox.Focus();
    }

    private void Refresh() { if (MineTab.IsChecked == true) Show(); }
    private void Tab_Checked(object sender, RoutedEventArgs e) => Show();
    private void Filter_Checked(object sender, RoutedEventArgs e) => Show();
    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => Show();

    private async void Show()
    {
        if (_main is null || List is null || Filters is null || EmptyText is null || ByNameButton is null) return; // még töltődik
        _search?.Cancel();
        var provider = _main.Engine.Provider;
        var q = SearchBox.Text.Trim();
        Filters.Visibility = LibraryTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ByNameButton.Visibility = provider.CanDownload && MineTab.IsChecked != true ? Visibility.Visible : Visibility.Collapsed;
        ByNameButton.IsEnabled = q.Length > 0;

        if (MineTab.IsChecked == true)
        {
            Fill(_main.Engine.Status.Models.Where(m => m.Id.Contains(q, StringComparison.OrdinalIgnoreCase)),
                _main.Engine.Status.Running ? "No models here yet. Pick one in the Library tab." : $"{provider.Name} is not running, so its models can't be listed.");
        }
        else if (!provider.CanDownload)
        {
            Fill([], "A custom server manages its own models. Switch to Ollama or LM Studio in Settings to download models here.");
        }
        else if (LibraryTab.IsChecked == true)
        {
            var all = provider.Id == "lmstudio" ? ModelCatalog.LmStudio : ModelCatalog.Ollama;
            Fill(all.Where(m => m.Name.Contains(q, StringComparison.OrdinalIgnoreCase) && Passes(m)),
                provider.Id == "lmstudio" ? "Nothing like that in the short list. The Hugging Face tab has thousands more." : "Nothing like that in the library. Try the Hugging Face tab, or download by exact name.");
        }
        else
        {
            if (q.Length < 2) { Fill([], "Type at least two letters to search thousands of GGUF models. Only your search words are sent to huggingface.co."); return; }
            var cts = _search = new CancellationTokenSource();
            Fill([], "Searching...");
            try
            {
                await Task.Delay(350, cts.Token); // megvárjuk, amíg befejezed a gépelést
                var found = await ModelCatalog.SearchHuggingFace(q, provider.Id, cts.Token);
                if (!cts.IsCancellationRequested) Fill(found, "No GGUF model matches this.");
            }
            catch (Exception) when (cts.IsCancellationRequested) { /* közben mást írtál be */ }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException) { Fill([], "Hugging Face can't be reached right now. Check your internet connection."); }
        }
    }

    private void Fill(IEnumerable<object> items, string empty)
    {
        var list = items.ToList();
        List.ItemsSource = list;
        EmptyText.Text = empty;
        EmptyText.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private bool Passes(CatalogModel m) =>
        VisionFilter.IsChecked == true ? m.Vision
        : ReasoningFilter.IsChecked == true ? m.Reasoning
        : FitsFilter.IsChecked == true ? m.Sizes.Any(s => s.Fit == 0)
        : TinyFilter.IsChecked == true ? m.Sizes.Any(s => s.Gb is > 0 and < 2)
        : CodeFilter.IsChecked != true || new[] { "cod", "devstral", "sql", "magicoder", "starcoder" }.Any(w => m.Name.Contains(w));

    private void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        // Enter csak akkor tölt le, ha ez láthatóan egy pontos név (van benne méret vagy útvonal).
        if (e.Key == Key.Enter && (SearchBox.Text.Contains(':') || SearchBox.Text.Contains('/'))) ByName_Click(sender, e);
    }

    private void ByName_Click(object sender, RoutedEventArgs e)
    {
        if (_main?.Engine.Provider.CanDownload == true && SearchBox.Text.Trim() is { Length: > 0 } name) _main.Download(name);
    }

    private void Stop_Click(object sender, RoutedEventArgs e) => _main?.Downloads.Cancel();

    private void Use_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ModelInfo m }) _main?.UseModel(m.Id);
    }

    /// <summary>Törlés két kattintással: az első csak figyelmeztet.</summary>
    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_main is null || sender is not FrameworkElement { DataContext: ModelInfo m }) return;
        if (_deleteArmed != m.Id)
        {
            _deleteArmed = m.Id;
            _main.ShowToast($"Click the bin again to delete {m.Id}");
            await Task.Delay(3000);
            if (_deleteArmed == m.Id) _deleteArmed = null;
            return;
        }
        _deleteArmed = null;
        try { await _main.Engine.Provider.DeleteAsync(m.Id); _main.ShowToast("Deleted " + m.Id); }
        catch (Exception ex) when (ex is LlmException or HttpRequestException or IOException) { _main.ShowToast(ex.Message); }
        await _main.Engine.Refresh();
        Show();
    }
}
