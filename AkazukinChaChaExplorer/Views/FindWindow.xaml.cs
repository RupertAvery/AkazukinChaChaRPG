using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AkazukinChaChaExplorer.Core;
using AkazukinChaChaExplorer.ViewModels;

namespace AkazukinChaChaExplorer.Views;

/// <summary>Ctrl+F: a dialog that stays open while you step through the matches with Find next / Find previous.</summary>
public partial class FindWindow : Window
{
    public static readonly RoutedCommand FindNextCommand = new(nameof(FindNextCommand), typeof(FindWindow));
    public static readonly RoutedCommand FindPreviousCommand = new(nameof(FindPreviousCommand), typeof(FindWindow));

    private readonly MainWindow main;
    private readonly SearchOptions options;
    private SearchHit? lastHit;
    private bool loading;

    public FindWindow(MainWindow main, SearchOptions options, string? query)
    {
        InitializeComponent();
        this.main = main;
        this.options = options;
        Owner = main;
        loading = true;
        QueryBox.Text = query ?? options.Query;
        RomajiBox.IsChecked = options.Romaji;
        IgnoreTagsBox.IsChecked = options.IgnoreTags;
        MatchCaseBox.IsChecked = options.MatchCase;
        InOriginalBox.IsChecked = options.InOriginal;
        InTranslationBox.IsChecked = options.InTranslation;
        InLabelsBox.IsChecked = options.InLabels;
        AllBanksBox.IsChecked = options.Block == null;
        CurrentBankBox.IsChecked = options.Block != null;
        loading = false;
        ReadOptions();
        QueryBox.SelectAll();
    }

    public void FocusQuery()
    {
        Activate();
        QueryBox.Focus();
        QueryBox.SelectAll();
    }

    public void SetQuery(string text)
    {
        QueryBox.Text = text;
        QueryBox.SelectAll();
    }

    private void Options_Changed(object sender, RoutedEventArgs e)
    {
        if (loading) return;
        ReadOptions();
        lastHit = null;
    }

    private void ReadOptions()
    {
        options.Query = QueryBox.Text;
        options.Romaji = RomajiBox.IsChecked == true;
        options.IgnoreTags = IgnoreTagsBox.IsChecked == true;
        options.MatchCase = MatchCaseBox.IsChecked == true;
        options.InOriginal = InOriginalBox.IsChecked == true;
        options.InTranslation = InTranslationBox.IsChecked == true;
        options.InLabels = InLabelsBox.IsChecked == true;
        options.Block = CurrentBankBox.IsChecked == true ? 0 : null;   // the real bank is taken at search time

        KanaText.Text = "";
        if (options.Romaji && options.Query.Length > 0)
        {
            TextSearch.OriginalNeedle(options, out bool converted);
            var kana = converted ? Romaji.ToHiragana(options.Query)! : "";
            KanaText.Text = converted
                ? $"Original: {kana} / {Romaji.ToKatakana(kana)}"
                : Romaji.LooksLikeRomaji(options.Query) ? "Not romaji: searching for the text as typed." : "";
        }
        StatusText.Text = "";
    }

    private void FindNext_Click(object sender, RoutedEventArgs e) => Find(false);

    private void FindPrevious_Click(object sender, RoutedEventArgs e) => Find(true);

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_Closed(object? sender, EventArgs e) => main.Activate();

    /// <summary>Goes to the next (or previous) match after the string shown in the main window.</summary>
    public void Find(bool backward)
    {
        var db = AppState.Current.Script;
        if (db == null) return;
        ReadOptions();
        if (options.Query.Length == 0) { Status("Type something to find.", false); return; }
        if (!options.InOriginal && !options.InTranslation && !options.InLabels) { Status("Tick Original, Translation or Labels.", false); return; }

        var page = main.CurrentScriptPage;
        bool currentBank = CurrentBankBox.IsChecked == true && page != null;
        var search = new SearchOptions
        {
            Query = options.Query, Romaji = options.Romaji, IgnoreTags = options.IgnoreTags, MatchCase = options.MatchCase,
            InOriginal = options.InOriginal, InTranslation = options.InTranslation, InLabels = options.InLabels,
            Block = currentBank ? page!.BlockIndex : null,
        };
        var hits = TextSearch.FindAll(db, AppState.Current.Translation, search);
        if (hits.Count == 0)
        {
            Status(currentBank ? $"Not found in {page!.Block.Name}." : "Not found.", false);
            lastHit = null;
            return;
        }

        // Start from the last match if it is still the string on screen, else from the string on screen.
        SearchHit cursor;
        if (lastHit != null && page?.CurrentString == lastHit.String) cursor = lastHit;
        else if (page?.CurrentString is { } cur)
            cursor = new SearchHit(page.BlockIndex, page.Block.Strings.IndexOf(cur), (SearchField)(-1), backward ? 0 : -1, 0, cur);
        else cursor = new SearchHit(-1, -1, (SearchField)(-1), 0, 0, hits[0].String);

        bool wrapped = false;
        SearchHit? hit;
        if (!backward)
        {
            hit = hits.FirstOrDefault(h => h.CompareTo(cursor) > 0);
            if (hit == null) { hit = hits[0]; wrapped = true; }
        }
        else
        {
            hit = hits.LastOrDefault(h => h.CompareTo(cursor) < 0);
            if (hit == null) { hit = hits[^1]; wrapped = true; }
        }

        lastHit = hit;
        main.ShowHit(hit);
        int n = hits.IndexOf(hit) + 1;
        var where = hit.Field switch
        {
            SearchField.Label => "label",
            SearchField.Original => "original",
            _ => "translation",
        };
        Status($"Match {n} of {hits.Count}: {hit.String.Label} ({db.Blocks[hit.Block].Name}, {where})" +
               (wrapped ? (backward ? ". Wrapped to the end." : ". Wrapped to the start.") : "."), true);
    }

    private void Status(string text, bool ok)
    {
        StatusText.Text = text;
        StatusText.Foreground = ok ? Brushes.Black : new SolidColorBrush(Color.FromRgb(0xC6, 0x28, 0x28));
    }
}
