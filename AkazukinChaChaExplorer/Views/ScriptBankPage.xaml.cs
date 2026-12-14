using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Text.RegularExpressions;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AkazukinChaChaExplorer.Core;
using AkazukinChaChaExplorer.Graphics;
using AkazukinChaChaExplorer.ViewModels;

namespace AkazukinChaChaExplorer.Views;

/// <summary>The strings of one script bank, with the original, the translation and a balloon preview.</summary>
public partial class ScriptBankPage : UserControl
{
    private readonly AppState state = AppState.Current;
    private readonly ScriptBlock block;
    private readonly List<ScriptRow> rows;
    private readonly ICollectionView view;
    private readonly DispatcherTimer previewTimer;
    private readonly HashSet<string> formatting;
    private ScriptRow? current;
    private bool loadingText;

    private static readonly Regex LabelRx = new(@"[@$]?[0-9A-Fa-f]{6}", RegexOptions.Compiled);

    public ScriptBlock Block => block;
    public int BlockIndex => state.Script!.Blocks.IndexOf(block);
    public ScriptString? CurrentString => current?.String;

    public ScriptBankPage(ScriptBlock block)
    {
        InitializeComponent();
        this.block = block;
        formatting = state.Config.Script.FormattingTags.Select(t => t.ToUpperInvariant()).ToHashSet();
        rows = block.Strings.Select(s => new ScriptRow(s, state.Translation)).ToList();
        view = CollectionViewSource.GetDefaultView(rows);
        view.Filter = FilterRow;
        Grid.ItemsSource = view;
        TitleText.Text = $"{block.Name}  ${block.Config.Start:X6}-${block.Config.End:X6}";
        TitleText.ToolTip = block.Config.Title;
        previewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        previewTimer.Tick += (_, _) => { previewTimer.Stop(); UpdatePreview(); };
        UpdateCount();
        if (rows.Count > 0) Grid.SelectedIndex = 0;
    }

    private void Page_Loaded(object sender, RoutedEventArgs e) => state.Options.PropertyChanged += Options_Changed;

    private void Page_Unloaded(object sender, RoutedEventArgs e) => state.Options.PropertyChanged -= Options_Changed;

    private void Options_Changed(object? sender, PropertyChangedEventArgs e) => UpdatePreview();

    private void PreviewTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.OriginalSource != PreviewTabs || PreviewTabs.SelectedIndex < 0) return;
        state.Options.ShowJapanesePreview = PreviewTabs.SelectedIndex == 1;
    }

    // ------------------------------------------------------------------ list

    private bool FilterRow(object o)
    {
        var r = (ScriptRow)o;
        if (UntranslatedOnly?.IsChecked == true && state.Translation.IsTranslated(r.Label)) return false;
        var f = FilterBox?.Text;
        if (string.IsNullOrEmpty(f)) return true;
        return r.Label.Contains(f, StringComparison.OrdinalIgnoreCase)
               || r.String.FlatText.Contains(f, StringComparison.OrdinalIgnoreCase)
               || state.Translation.GetText(r.Label).Contains(f, StringComparison.OrdinalIgnoreCase);
    }

    private void Filter_Changed(object sender, RoutedEventArgs e)
    {
        view.Refresh();
        UpdateCount();
    }

    private void UpdateCount()
    {
        int shown = view.Cast<object>().Count();
        int done = rows.Count(r => state.Translation.IsTranslated(r.Label));
        CountText.Text = $"{shown} shown  -  {done} / {rows.Count} translated";
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        current = Grid.SelectedItem as ScriptRow;
        loadingText = true;
        if (current == null)
        {
            OriginalBox.Text = "";
            TranslationBox.Text = "";
            TranslationBox.IsEnabled = false;
            RefsList.ItemsSource = null;
            RefsHeader.Text = "References";
        }
        else
        {
            var s = current.String;
            OriginalHeader.Text = $"Original  {s.Label}  ${s.Offset:X6}-${s.End - 1:X6}  ({s.Length} bytes)" +
                                  (s.Refs.Count > 0 ? $"  refs: {ScriptDatabase.FormatRefs(s.Refs)}" : "");
            OriginalBox.Text = s.DumpText;
            TranslationBox.Text = state.Translation.GetText(s.Label);
            TranslationBox.IsEnabled = true;
            ShowReferences(s);
        }
        loadingText = false;
        UpdatePreview();
    }

    // ------------------------------------------------------------------ references and navigation

    private void ShowReferences(ScriptString s)
    {
        var db = state.Script!;
        var items = new List<ReferenceItem>();
        var outgoing = db.OutgoingRefs(s);
        foreach (var r in outgoing)
        {
            var at = db.Labels.TryGetValue(r.TargetLabel, out var l) ? l : default;
            items.Add(new ReferenceItem
            {
                Arrow = "→",
                Label = r.TargetLabel,
                Tag = r.TagText,
                Snippet = at.Owner != null ? Snippet(at.Owner, at.Offset) : "(outside the script blocks)",
                ToolTip = at.Owner != null ? $"{r.TagText} in this string goes to {r.TargetLabel} (in string {at.Owner.Label})" : $"{r.TagText}: fixed address outside the script",
                GoString = at.Owner,
                GoOffset = at.Owner != null ? at.Offset : 0,
            });
        }
        // A string's jumps to its own inner labels are already listed as outgoing.
        var incoming = db.IncomingRefs(s).Where(r => r.From != s).ToList();
        foreach (var r in incoming)
        {
            items.Add(new ReferenceItem
            {
                Arrow = "←",
                Label = r.From.Label,
                Tag = r.TagText,
                Snippet = Snippet(r.From, r.From.Offset),
                ToolTip = $"{r.TagText} in string {r.From.Label} comes here",
                GoString = r.From,
                GoOffset = r.From.Offset,
                Highlight = r.TagText,
            });
        }
        // Pointers from code, tables and event scripts that start this string or one of its inner labels.
        var tables = state.Config.Script.PointerTables;
        var types = state.Config.Script.PointerTypes;
        var external = PointerRows.Into(db, s);
        foreach (var p in external)
        {
            var table = tables.FirstOrDefault(t => t.Contains(p.Location));
            var what = table != null
                ? $"{table.Name}, {table.EntryName.Replace("{n}", ((p.Location - table.Start) / table.EntrySize + 1).ToString())}"
                : types.FirstOrDefault(t => t.Id == p.Type)?.Title ?? p.Type;
            var into = p.Target == s.Offset ? "" : $" → {db.LabelName(p.Target)}";
            items.Add(new ReferenceItem
            {
                Arrow = "⇐",
                Label = "$" + Hex.X6(p.Location),
                Tag = what + into,
                ToolTip = $"Pointer at ${Hex.X6(p.Location)} ({p.Type}){(p.Uncertain ? ", unchecked" : "")}: {what}. Click to see it with the others of its kind.",
                Pointer = p,
            });
        }
        RefsList.ItemsSource = items;
        RefsHeader.Text = items.Count == 0
            ? "References: none"
            : $"References: {outgoing.Count} out, {incoming.Count} in, {external.Count} from outside the script";
    }

    /// <summary>The first few characters of text at a label, for the references list.</summary>
    private static string Snippet(ScriptString s, int offset)
    {
        var text = s.DumpText;
        if (offset != s.Offset)
        {
            int at = text.IndexOf("[LABEL " + AppState.Current.Script!.LabelName(offset), StringComparison.Ordinal);
            if (at >= 0) { int nl = text.IndexOf('\n', at); text = nl >= 0 ? text[(nl + 1)..] : ""; }
        }
        text = Regex.Replace(text.Replace("\n", " "), @"\[[^\]]*\]", "").Trim();
        return text.Length > 40 ? text[..40] + "…" : text;
    }

    private void Go(ReferenceItem? item)
    {
        if (item?.Pointer != null) { Main?.ShowPointer(item.Pointer); return; }
        if (item?.GoString == null) return;
        Main?.GoTo(item.GoString, item.GoOffset, item.Highlight);
    }

    private MainWindow? Main => Window.GetWindow(this) as MainWindow;

    private void RefLink_Click(object sender, RoutedEventArgs e)
        => Go((sender as FrameworkContentElement)?.DataContext as ReferenceItem);

    private void RefsList_MouseDoubleClick(object sender, MouseButtonEventArgs e) => Go(RefsList.SelectedItem as ReferenceItem);

    private void RefsList_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        Go(RefsList.SelectedItem as ReferenceItem);
        e.Handled = true;
    }

    /// <summary>The label under a character of a text box ("@C62099", "$C3E25E"), if any.</summary>
    private static string? LabelAt(TextBox box, int index)
    {
        if (index < 0) return null;
        var text = box.Text;
        int lineStart = text.LastIndexOf('\n', Math.Max(0, Math.Min(index, text.Length - 1))) + 1;
        int lineEnd = text.IndexOf('\n', lineStart);
        if (lineEnd < 0) lineEnd = text.Length;
        foreach (Match m in LabelRx.Matches(text[lineStart..lineEnd]))
            if (index >= lineStart + m.Index && index <= lineStart + m.Index + m.Length) return m.Value;
        return null;
    }

    private void TextBox_LabelClick(object sender, MouseButtonEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0 || sender is not TextBox box) return;
        var label = LabelAt(box, box.GetCharacterIndexFromPoint(e.GetPosition(box), true));
        if (label != null && Main?.GoTo(label) == true) e.Handled = true;
    }

    private void TextBox_LabelKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.F12 || sender is not TextBox box) return;
        var label = LabelAt(box, box.CaretIndex);
        if (label != null) Main?.GoTo(label);
        e.Handled = true;
    }

    /// <summary>The label under the caret of the focused box, to start Go To with.</summary>
    public string? LabelUnderCaret()
    {
        foreach (var box in new[] { TranslationBox, OriginalBox })
            if (box.IsKeyboardFocusWithin) return LabelAt(box, box.CaretIndex);
        return null;
    }

    /// <summary>The selected text of the focused box, to start Find with.</summary>
    public string? SelectedText()
    {
        foreach (var box in new[] { TranslationBox, OriginalBox })
            if (box.IsKeyboardFocusWithin && box.SelectionLength > 0 && !box.SelectedText.Contains('\n')) return box.SelectedText;
        return null;
    }

    /// <summary>Selects a string, clearing the filter if it hides it, and selects text in it:
    /// a search hit, a [LABEL] line for an inner label, or the given text in the original.</summary>
    public void Show(ScriptString s, int offset, string? highlight = null, SearchHit? hit = null)
    {
        var row = rows.FirstOrDefault(r => r.String == s);
        if (row == null) return;
        if (!FilterRow(row))
        {
            FilterBox.Text = "";
            UntranslatedOnly.IsChecked = false;
            view.Refresh();
            UpdateCount();
        }
        if (Grid.SelectedItem != row) Grid.SelectedItem = row;
        Grid.ScrollIntoView(row);

        TextBox? box = null;
        int start = 0, length = 0;
        if (hit != null && hit.Field != SearchField.Label)
        {
            box = hit.Field == SearchField.Original ? OriginalBox : TranslationBox;
            start = hit.Start;
            length = hit.Length;
        }
        else if (offset != s.Offset)
        {
            var name = "[LABEL " + state.Script!.LabelName(offset);
            int at = OriginalBox.Text.IndexOf(name, StringComparison.Ordinal);
            if (at >= 0)
            {
                int end = OriginalBox.Text.IndexOf(']', at);
                box = OriginalBox; start = at; length = (end >= 0 ? end + 1 : at + name.Length) - at;
            }
        }
        else if (!string.IsNullOrEmpty(highlight))
        {
            int at = OriginalBox.Text.IndexOf(highlight, StringComparison.Ordinal);
            if (at >= 0) { box = OriginalBox; start = at; length = highlight.Length; }
        }

        OriginalBox.Select(0, 0);
        OriginalBox.ScrollToHome();
        if (box == null) return;
        box.Select(Math.Min(start, box.Text.Length), Math.Min(length, Math.Max(0, box.Text.Length - start)));
        // The box lays its lines out after the text change: scroll once it has.
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            int line = box.GetLineIndexFromCharacterIndex(box.SelectionStart);
            if (line >= 0) box.ScrollToLine(line);
        });
    }

    // ------------------------------------------------------------------ editing

    private void Translation_Changed(object sender, TextChangedEventArgs e)
    {
        if (loadingText || current == null) return;
        state.Translation.SetText(current.Label, TranslationBox.Text);
        current.Refresh();
        previewTimer.Stop();
        previewTimer.Start();
    }

    private void CopyOriginal_Click(object sender, RoutedEventArgs e)
    {
        if (current == null) return;
        if (TranslationBox.Text.Length > 0 &&
            MessageBox.Show(Window.GetWindow(this)!, "Replace the translation with the original text?", "Copy original",
                MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        TranslationBox.Text = current.String.TemplateText;
        TranslationBox.Focus();
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        if (current == null) return;
        TranslationBox.Text = "";
        UpdateCount();
    }

    // ------------------------------------------------------------------ preview

    private void UpdatePreview()
    {
        var dialog = state.Dialog;
        int zoom = state.Options.PreviewZoom;
        EnglishPreview.ItemsSource = null;
        JapanesePreview.ItemsSource = null;
        ProblemsList.ItemsSource = null;
        EncodeStatus.Text = "";
        ShowProblemCount(0, false);
        bool showJp = state.Options.ShowJapanesePreview;
        PreviewTabs.SelectedIndex = showJp ? 1 : 0;
        if (current == null || dialog == null)
        {
            NoPreview.Visibility = Visibility.Visible;
            return;
        }

        var s = current.String;
        var text = state.Translation.GetText(s.Label);
        var problems = new List<string>();

        if (!string.IsNullOrWhiteSpace(text))
        {
            NoPreview.Visibility = Visibility.Collapsed;
            if (dialog.English == null)
            {
                problems.Add("No English font: check englishFont in Config/explorer.json.");
            }
            else if (!showJp) // only the visible tab is rendered
            {
                var pages = dialog.LayoutEnglish(text, state.Options.AutoWrap).Select(dialog.Render).ToList();
                EnglishPreview.ItemsSource = pages.Select((p, i) => ToPreview(p, i, pages.Count, zoom)).ToList();
            }

            if (state.Encoder != null)
            {
                var enc = state.Encoder.Encode(text, state.Translation.UseDictionary);
                int diff = enc.Length - s.Length;
                EncodeStatus.Text = $"Encoded: {enc.Length} bytes (original {s.Length}, {(diff >= 0 ? "+" : "")}{diff})";
                problems.AddRange(enc.Errors);
                var defined = enc.Definitions.Select(d => d.Label).ToHashSet();
                foreach (var (_, inner) in s.InnerLabels)
                    if (!defined.Contains(inner)) problems.Add($"[LABEL {inner}] is missing.");
                foreach (var (_, target) in enc.Fixups)
                    if (state.Script != null && !state.Script.Labels.ContainsKey(target)) problems.Add($"Unknown label {target}.");
            }
            problems.AddRange(LogicCheck.Compare(s.TemplateText, text, formatting));
        }
        else
        {
            NoPreview.Visibility = Visibility.Visible;
        }

        if (showJp)
        {
            var jp = dialog.LayoutJapanese(s).Select(dialog.Render).ToList();
            JapanesePreview.ItemsSource = jp.Select((p, i) => ToPreview(p, i, jp.Count, zoom)).ToList();
        }
        ProblemsList.ItemsSource = problems;
        ShowProblemCount(problems.Count, !string.IsNullOrWhiteSpace(text));
    }

    private void ShowProblemCount(int count, bool hasText)
    {
        if (count > 0)
        {
            ProblemsHeader.Text = count == 1 ? "1 problem" : $"{count} problems";
            ProblemsHeader.Foreground = new SolidColorBrush(Color.FromRgb(0xC6, 0x28, 0x28));
        }
        else
        {
            ProblemsHeader.Text = hasText ? "No problems" : "";
            ProblemsHeader.Foreground = new SolidColorBrush(Color.FromRgb(0x2E, 0x7D, 0x32));
        }
    }

    private static PreviewPage ToPreview(DialogRenderer.RenderedPage r, int index, int count, int zoom)
    {
        var caption = r.Page.Blurb.Name + (r.Page.Speaker != null ? "  -  " + r.Page.Speaker : "");
        if (count > 1) caption = $"{index + 1}/{count}  {caption}";
        return new PreviewPage
        {
            Caption = caption,
            Image = r.Image.ToBitmap(),
            Width = r.Image.Width * zoom,
            Height = r.Image.Height * zoom,
            Problems = string.Join(" ", r.Problems),
        };
    }
}
