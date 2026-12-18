using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Nova.Controls;

/// <summary>Formázott (markdown) szöveg: címsor, lista, táblázat, kódblokk. Kijelölhető és másolható.</summary>
public partial class MarkdownView : RichTextBox
{
    public static readonly DependencyProperty MarkdownProperty = DependencyProperty.Register(
        nameof(Markdown), typeof(string), typeof(MarkdownView),
        new PropertyMetadata("", (d, _) => ((MarkdownView)d).Render()));

    public string Markdown { get => (string)GetValue(MarkdownProperty); set => SetValue(MarkdownProperty, value); }

    public MarkdownView()
    {
        IsReadOnly = true;
        IsDocumentEnabled = true;
        BorderThickness = new Thickness(0);
        Background = Brushes.Transparent;
        Padding = new Thickness(0);
        VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        FocusVisualStyle = null;
        SetResourceReference(ForegroundProperty, "TextBrush");
        SetResourceReference(SelectionBrushProperty, "Accent1Brush");
    }

    private void Render()
    {
        var doc = new FlowDocument { PagePadding = new Thickness(0), TextAlignment = TextAlignment.Left };
        doc.SetBinding(FlowDocument.FontFamilyProperty, new System.Windows.Data.Binding(nameof(FontFamily)) { Source = this });
        doc.SetBinding(FlowDocument.FontSizeProperty, new System.Windows.Data.Binding(nameof(FontSize)) { Source = this });
        foreach (var b in Blocks((Markdown ?? "").Replace("\r\n", "\n"))) doc.Blocks.Add(b);
        if (doc.Blocks.FirstBlock is { } f) f.Margin = new Thickness(f.Margin.Left, 0, f.Margin.Right, f.Margin.Bottom);
        if (doc.Blocks.LastBlock is { } l) l.Margin = new Thickness(l.Margin.Left, l.Margin.Top, l.Margin.Right, 0);
        Document = doc;
    }

    // ---------------- bekezdések, listák, táblázatok ----------------

    private List<Block> Blocks(string src)
    {
        var result = new List<Block>();
        var lines = src.Split('\n');
        var para = new List<string>();
        var lists = new Stack<(int Indent, List List)>();

        void EndPara()
        {
            if (para.Count == 0) return;
            result.Add(Para(string.Join("\n", para)));
            para.Clear();
        }
        void End() { EndPara(); lists.Clear(); }

        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            Match m;

            if ((m = Fence().Match(line)).Success)
            {
                EndPara();
                var mark = m.Groups[1].Value;
                var code = new List<string>();
                for (i++; i < lines.Length && !IsFenceEnd(lines[i], mark); i++) code.Add(lines[i]);
                var block = CodeBlock(m.Groups[2].Value, string.Join("\n", code));
                // Behúzott kódblokk a lista aktuális pontjához tartozik.
                if (lists.Count > 0 && line.StartsWith(' ')) lists.Peek().List.ListItems.LastListItem.Blocks.Add(block);
                else { lists.Clear(); result.Add(block); }
                continue;
            }
            if (line.Trim().Length == 0) { EndPara(); continue; }
            if ((m = Heading().Match(line)).Success)
            {
                End();
                int level = m.Groups[1].Length;
                var p = Para(m.Groups[2].Value);
                p.FontSize = level switch { 1 => 23, 2 => 20, 3 => 17, _ => 15 };
                p.FontWeight = FontWeights.Bold;
                p.Margin = new Thickness(0, 16, 0, 6);
                result.Add(p);
                continue;
            }
            if (Rule().IsMatch(line))
            {
                End();
                var hr = new Border { Height = 1 };
                hr.SetResourceReference(Border.BackgroundProperty, "LineBrush");
                result.Add(new BlockUIContainer(hr) { Margin = new Thickness(0, 14, 0, 14) });
                continue;
            }
            if ((m = ListLine().Match(line)).Success)
            {
                EndPara();
                int indent = m.Groups[1].Value.Replace("\t", "    ").Length;
                bool ordered = char.IsDigit(m.Groups[2].Value[0]);
                while (lists.Count > 1 && indent < lists.Peek().Indent) lists.Pop();

                bool nested = lists.Count > 0 && indent >= lists.Peek().Indent + 2;
                bool sameKind = lists.Count > 0 && (lists.Peek().List.MarkerStyle == TextMarkerStyle.Decimal) == ordered;
                if (lists.Count == 0 || nested || !sameKind)
                {
                    var list = new List
                    {
                        MarkerStyle = ordered ? TextMarkerStyle.Decimal : TextMarkerStyle.Disc,
                        Padding = new Thickness(24, 0, 0, 0),
                        Margin = new Thickness(0, nested ? 2 : 7, 0, nested ? 2 : 7)
                    };
                    if (ordered && int.TryParse(m.Groups[2].Value.TrimEnd('.', ')'), out int start)) list.StartIndex = Math.Max(1, start);
                    if (!nested && lists.Count > 0) lists.Pop();
                    if (lists.Count > 0) lists.Peek().List.ListItems.LastListItem.Blocks.Add(list);
                    else result.Add(list);
                    lists.Push((indent, list));
                }
                var item = Para(m.Groups[3].Value);
                item.Margin = new Thickness(0, 2, 0, 2);
                lists.Peek().List.ListItems.Add(new ListItem(item));
                continue;
            }
            if (line.StartsWith('>'))
            {
                End();
                var quote = new List<string>();
                for (; i < lines.Length && lines[i].StartsWith('>'); i++) quote.Add(lines[i][1..].TrimStart());
                i--;
                var p = Para(string.Join("\n", quote));
                p.BorderThickness = new Thickness(3, 0, 0, 0);
                p.Padding = new Thickness(14, 1, 0, 1);
                p.SetResourceReference(Block.BorderBrushProperty, "Accent1Brush");
                p.SetResourceReference(TextElement.ForegroundProperty, "DimBrush");
                result.Add(p);
                continue;
            }
            if (line.TrimStart().StartsWith('|') && i + 1 < lines.Length && TableRule().IsMatch(lines[i + 1]))
            {
                End();
                var rows = new List<string>();
                for (; i < lines.Length && lines[i].TrimStart().StartsWith('|'); i++) rows.Add(lines[i]);
                i--;
                result.Add(MakeTable(rows));
                continue;
            }
            // Behúzott folytatás a listaponton belül
            if (lists.Count > 0 && line.StartsWith("  "))
            {
                var extra = Para(line.Trim());
                extra.Margin = new Thickness(0, 2, 0, 2);
                lists.Peek().List.ListItems.LastListItem.Blocks.Add(extra);
                continue;
            }
            lists.Clear();
            para.Add(line);
        }
        EndPara();
        return result;
    }

    private static bool IsFenceEnd(string line, string mark)
    {
        var t = line.Trim();
        return t.Length >= mark.Length && t.All(c => c == '`');
    }

    private Paragraph Para(string text)
    {
        var p = new Paragraph { Margin = new Thickness(0, 8, 0, 8) };
        Inlines(p.Inlines, text);
        return p;
    }

    private Table MakeTable(List<string> rows)
    {
        static string[] Cells(string r) => r.Trim().Trim('|').Split('|').Select(c => c.Trim()).ToArray();

        var table = new Table { CellSpacing = 0, Margin = new Thickness(0, 10, 0, 10), BorderThickness = new Thickness(1, 1, 0, 0) };
        table.SetResourceReference(Block.BorderBrushProperty, "LineBrush");
        var group = new TableRowGroup();
        table.RowGroups.Add(group);
        int columns = Cells(rows[0]).Length;
        for (int c = 0; c < columns; c++) table.Columns.Add(new TableColumn());
        for (int r = 0; r < rows.Count; r++)
        {
            if (r == 1) continue; // a |---|---| sor
            var row = new TableRow();
            if (r == 0)
            {
                row.FontWeight = FontWeights.SemiBold;
                row.SetResourceReference(TextElement.BackgroundProperty, "PanelBrush");
            }
            var cells = Cells(rows[r]);
            for (int c = 0; c < columns; c++)
            {
                var p = Para(c < cells.Length ? cells[c] : "");
                p.Margin = new Thickness(0);
                var cell = new TableCell(p) { Padding = new Thickness(12, 6, 12, 6), BorderThickness = new Thickness(0, 0, 1, 1) };
                cell.SetResourceReference(TableCell.BorderBrushProperty, "LineBrush");
                row.Cells.Add(cell);
            }
            group.Rows.Add(row);
        }
        return table;
    }

    private static BlockUIContainer CodeBlock(string language, string code) =>
        new(new CodeBox { CodeLanguage = language.Length > 0 ? language : "code", Code = code }) { Margin = new Thickness(0, 11, 0, 11) };

    // ---------------- félkövér, dőlt, link, kód a sorban ----------------

    private void Inlines(InlineCollection into, string text)
    {
        int pos = 0;
        foreach (Match m in InlineMark().Matches(text))
        {
            Plain(into, text[pos..m.Index]);
            pos = m.Index + m.Length;
            if (m.Groups["code"].Success)
            {
                var run = new Run(m.Groups["code"].Value) { FontSize = 13.5 };
                run.SetResourceReference(TextElement.FontFamilyProperty, "MonoFont");
                run.SetResourceReference(TextElement.BackgroundProperty, "Panel2Brush");
                into.Add(run);
            }
            else if (m.Groups["label"].Success)
            {
                var link = new Hyperlink { NavigateUri = Uri.TryCreate(m.Groups["url"].Value, UriKind.Absolute, out var u) ? u : null };
                link.SetResourceReference(TextElement.ForegroundProperty, "Accent2Brush");
                link.RequestNavigate += (_, e) => OpenLink(e.Uri);
                Inlines(link.Inlines, m.Groups["label"].Value);
                into.Add(link);
            }
            else if (m.Groups["bold"].Success) into.Add(Nest(new Bold(), m.Groups["bold"].Value));
            else if (m.Groups["del"].Success) into.Add(Nest(new Span { TextDecorations = TextDecorations.Strikethrough }, m.Groups["del"].Value));
            else into.Add(Nest(new Italic(), m.Groups["it"].Value));
        }
        Plain(into, text[pos..]);
    }

    private Span Nest(Span span, string text)
    {
        Inlines(span.Inlines, text);
        return span;
    }

    private static void Plain(InlineCollection into, string text)
    {
        var lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (i > 0) into.Add(new LineBreak());
            if (lines[i].Length > 0) into.Add(new Run(lines[i]));
        }
    }

    private static void OpenLink(Uri uri)
    {
        if (uri.Scheme is not ("http" or "https")) return;
        try { Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception) { /* nincs böngésző beállítva */ }
    }

    [GeneratedRegex(@"^\s*(`{3,})\s*([\w+#-]*)[^`]*$")] private static partial Regex Fence();
    [GeneratedRegex(@"^(#{1,6})\s+(.*?)\s*#*$")] private static partial Regex Heading();
    [GeneratedRegex(@"^\s*([-*_])(\s*\1){2,}\s*$")] private static partial Regex Rule();
    [GeneratedRegex(@"^(\s*)([-*+]|\d+[.)])\s+(.*)$")] private static partial Regex ListLine();
    [GeneratedRegex(@"^\s*\|?\s*:?-{2,}")] private static partial Regex TableRule();
    [GeneratedRegex(@"`(?<code>[^`\n]+)`|\[(?<label>[^\]\n]+)\]\((?<url>https?://[^)\s]+)\)|\*\*(?<bold>.+?)\*\*(?!\*)|~~(?<del>[^~\n]+)~~|(?<![*\w])\*(?<it>[^*\s](?:[^*\n]*[^*\s])?)\*(?![*\w])")]
    private static partial Regex InlineMark();
}
