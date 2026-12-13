using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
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
        }
        else
        {
            var s = current.String;
            OriginalHeader.Text = $"Original  {s.Label}  ${s.Offset:X6}-${s.End - 1:X6}  ({s.Length} bytes)" +
                                  (s.Refs.Count > 0 ? $"  refs: {ScriptDatabase.FormatRefs(s.Refs)}" : "");
            OriginalBox.Text = s.DumpText;
            TranslationBox.Text = state.Translation.GetText(s.Label);
            TranslationBox.IsEnabled = true;
        }
        loadingText = false;
        UpdatePreview();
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
