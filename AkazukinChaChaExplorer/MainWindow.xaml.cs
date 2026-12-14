using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using AkazukinChaChaExplorer.Core;
using AkazukinChaChaExplorer.ViewModels;
using AkazukinChaChaExplorer.Views;
using Microsoft.Win32;

namespace AkazukinChaChaExplorer;

public partial class MainWindow : Window
{
    private readonly AppState state = AppState.Current;
    private readonly ObservableCollection<NavNode> roots = new();
    private readonly Dictionary<string, NavNode> blockNodes = new();

    public static readonly RoutedCommand GoToCommand = new(nameof(GoToCommand), typeof(MainWindow));
    public static readonly RoutedCommand FindNextCommand = new(nameof(FindNextCommand), typeof(MainWindow));
    public static readonly RoutedCommand FindPreviousCommand = new(nameof(FindPreviousCommand), typeof(MainWindow));

    private readonly SearchOptions searchOptions = new();
    private FindWindow? findWindow;
    /// <summary>A place to come back to: a string in a script page, or a row of a pointer page.</summary>
    private sealed record Place(ScriptString? String, int Offset, NavNode? PointerNode, int PointerLocation);
    private readonly List<Place> back = new();
    private readonly List<Place> forward = new();
    private readonly Dictionary<string, NavNode> tableNodes = new();
    private readonly Dictionary<string, NavNode> typeNodes = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = state;
        Nav.ItemsSource = roots;
    }

    private bool started;

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        // Loaded can be raised again when the window is re-laid out; load the ROM only once.
        if (started) return;
        started = true;
        var configPath = Path.Combine(AppContext.BaseDirectory, "Config", "explorer.json");
        try
        {
            state.LoadConfig(configPath);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Could not read {configPath}:\n{ex.Message}", Title, MessageBoxButton.OK, MessageBoxImage.Error);
            Close();
            return;
        }
        state.Translation.Changed += (_, _) => UpdateTranslationStatus();

        var rom = state.FindStartupRom();
        if (rom != null) TryLoadRom(rom);
        else ShowWelcome();

        if (state.Rom != null && state.Settings.LastTranslation is { } last && File.Exists(last))
            TryLoadTranslation(last);
    }

    private void ShowWelcome()
    {
        roots.Clear();
        ContentHost.Content = new HomePage();
        StatusText.Text = "Open the original ROM with File > Open ROM.";
    }

    private bool TryLoadRom(string path)
    {
        try
        {
            Mouse.OverrideCursor = Cursors.Wait;
            state.LoadRom(path);
            BuildTree();
            StatusText.Text = $"{Path.GetFileName(path)}: {state.Script!.Blocks.Sum(b => b.Strings.Count)} strings, " +
                              $"{state.Script.Pointers.Count} text pointers" +
                              (state.LoadWarnings.Count > 0 ? $", {state.LoadWarnings.Count} warnings" : "");
            UpdateTranslationStatus();
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Could not open {path}:\n{ex.Message}", Title, MessageBoxButton.OK, MessageBoxImage.Error);
            ShowWelcome();
            return false;
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }
    }

    private void BuildTree()
    {
        roots.Clear();
        blockNodes.Clear();
        tableNodes.Clear();
        typeNodes.Clear();
        back.Clear();
        forward.Clear();
        findWindow?.Close();
        var home = new NavNode("ROM", () => new HomePage());
        roots.Add(home);

        var scripts = new NavNode("Scripts") { IsExpanded = true };
        foreach (var block in state.Script!.Blocks)
        {
            var b = block;
            blockNodes[b.Name] = scripts.Add(new NavNode($"{b.Name}  (${b.Config.Start:X6}, {b.Strings.Count} strings)", () => new ScriptBankPage(b))
            {
                ToolTip = b.Config.Title,
            });
        }
        scripts.Add(PointerNodes());
        scripts.Add(PointerTypeNodes());
        roots.Add(scripts);

        var gfx = new NavNode("Graphics") { IsExpanded = true };
        foreach (var g in state.Config.Graphics.Groups) gfx.Add(GroupNode(g));
        gfx.Add(new NavNode("Speech balloons", () => new BalloonsPage()) { ToolTip = "Every BLURB type, drawn from the templates in Config/explorer.json" });
        roots.Add(gfx);

        var maps = new NavNode("Maps") { IsExpanded = true };
        var mapCfg = state.Config.Maps;
        var infos = Enumerable.Range(1, mapCfg.MapCount).Select(n => state.Maps!.Info(n)).ToList();
        foreach (var area in infos.Select(i => i.Area).Distinct().OrderBy(a => a))
        {
            var areaName = mapCfg.Areas.FirstOrDefault(a => a.Id == area)?.Name;
            var an = new NavNode($"Area {area}" + (areaName != null && areaName != $"Area {area}" ? $": {areaName}" : ""));
            foreach (var info in infos.Where(i => i.Area == area))
            {
                var mi = info;
                var named = mapCfg.Maps.FirstOrDefault(m => m.Id == mi.Number);
                an.Add(new NavNode($"Map {mi.Number:D2}" + (named != null ? $": {named.Name}" : ""), () => new MapPage(mi))
                {
                    ToolTip = named?.Notes,
                });
            }
            maps.Add(an);
        }
        roots.Add(maps);

        home.IsExpanded = true;
        ContentHost.Content = new HomePage();
    }

    private NavNode PointerNodes()
    {
        var node = new NavNode("Pointer tables") { ToolTip = "Tables of text pointers the game code reads: what each entry is and the text it starts" };
        foreach (var t in state.Config.Script.PointerTables)
        {
            var table = t;
            tableNodes[t.Name] = node.Add(new NavNode($"{t.Name}  (${t.Start:X6}, {t.Count})", () => new PointerPage(table)) { ToolTip = t.Description });
        }
        return node;
    }

    private NavNode PointerTypeNodes()
    {
        var node = new NavNode("Pointers by type") { ToolTip = "Every pointer to text found outside the script, grouped by what holds it" };
        foreach (var g in state.Script!.Pointers.GroupBy(p => p.Type).OrderByDescending(g => g.Count()))
        {
            var type = g.Key;
            var info = state.Config.Script.PointerTypes.FirstOrDefault(t => t.Id == type);
            typeNodes[type] = node.Add(new NavNode($"{info?.Title ?? type}  ({g.Count()})", () => new PointerPage(type)) { ToolTip = info?.Description });
        }
        return node;
    }

    private NavNode GroupNode(SheetGroupConfig g)
    {
        var node = new NavNode(g.Name);
        foreach (var sub in g.Groups) node.Add(GroupNode(sub));
        foreach (var s in g.Sheets)
        {
            var sheet = s;
            node.Add(new NavNode(sheet.Name, () => new SheetPage(sheet)) { ToolTip = sheet.Notes });
        }
        return node;
    }

    private void Nav_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is NavNode { CreatePage: not null } node)
        {
            try
            {
                Mouse.OverrideCursor = Cursors.Wait;
                ContentHost.Content = node.CreatePage();
            }
            finally
            {
                Mouse.OverrideCursor = null;
            }
        }
    }

    // ------------------------------------------------------------------ navigation: Go To, links, Find, Back / Forward

    public ScriptBankPage? CurrentScriptPage => ContentHost.Content as ScriptBankPage;

    /// <summary>Shows the bank holding the string (switching page if needed) and returns its page.</summary>
    private ScriptBankPage? OpenBank(ScriptString s)
    {
        var block = state.Script?.Blocks.FirstOrDefault(b => b.Name == s.Block);
        if (block == null) return null;
        if (CurrentScriptPage?.Block == block) return CurrentScriptPage;
        if (blockNodes.TryGetValue(block.Name, out var node))
        {
            SelectNode(node);
        }
        if (CurrentScriptPage?.Block != block) ContentHost.Content = new ScriptBankPage(block);
        // Let the new page lay out before rows are selected and scrolled to.
        ContentHost.UpdateLayout();
        return CurrentScriptPage;
    }

    private Place? CurrentPlace()
    {
        if (CurrentScriptPage?.CurrentString is { } cur) return new Place(cur, cur.Offset, null, 0);
        if (ContentHost.Content is PointerPage pp && Nav.SelectedItem is NavNode node)
            return new Place(null, 0, node, pp.SelectedLocation ?? -1);
        return null;
    }

    private void Remember()
    {
        if (CurrentPlace() is not { } here) return;
        if (back.Count > 0 && back[^1] == here) return;
        back.Add(here);
        if (back.Count > 100) back.RemoveAt(0);
        forward.Clear();
    }

    private void Restore(Place p)
    {
        if (p.String != null) { OpenBank(p.String)?.Show(p.String, p.Offset); return; }
        if (p.PointerNode == null) return;
        SelectNode(p.PointerNode);
        if (ContentHost.Content is PointerPage pp && p.PointerLocation >= 0) pp.Select(p.PointerLocation);
    }

    private void SelectNode(NavNode node)
    {
        foreach (var r in roots) Expand(r, node);
        UpdateLayout();            // make the tree items of newly expanded groups
        node.IsSelected = true;    // the tree's selection handler creates the page
        UpdateLayout();
        if (Nav.SelectedItem != node && node.CreatePage != null) ContentHost.Content = node.CreatePage();
    }

    private static bool Expand(NavNode parent, NavNode target)
    {
        foreach (var c in parent.Children)
            if (c == target || Expand(c, target)) { parent.IsExpanded = true; return true; }
        return false;
    }

    /// <summary>Shows a pointer in its table page if it is in a known table, else in its type's page.</summary>
    public void ShowPointer(TextPointer p)
    {
        var table = state.Config.Script.PointerTables.FirstOrDefault(t => t.Contains(p.Location));
        var node = table != null && tableNodes.TryGetValue(table.Name, out var tn) ? tn
                 : typeNodes.TryGetValue(p.Type, out var yn) ? yn : null;
        if (node == null) return;
        Remember();
        SelectNode(node);
        (ContentHost.Content as PointerPage)?.Select(p.Location);
    }

    /// <summary>Goes to a string (and an inner label or text in it), remembering where we were for Back.</summary>
    public void GoTo(ScriptString s, int offset, string? highlight = null)
    {
        if (CurrentScriptPage?.CurrentString != s) Remember();
        OpenBank(s)?.Show(s, offset, highlight);
    }

    /// <summary>Goes to a label or address typed or clicked; false when it is not in the script.</summary>
    public bool GoTo(string label)
    {
        var r = state.Script?.Resolve(label);
        if (r == null)
        {
            StatusText.Text = $"{label} is not in the script blocks.";
            return false;
        }
        GoTo(r.Value.String, r.Value.Offset);
        StatusText.Text = $"Went to {state.Script!.LabelName(r.Value.Offset)}. Alt+Left goes back.";
        return true;
    }

    public void ShowHit(SearchHit hit)
    {
        if (CurrentScriptPage?.CurrentString != hit.String) Remember();
        OpenBank(hit.String)?.Show(hit.String, hit.String.Offset, null, hit);
    }

    private void HasScript_CanExecute(object sender, CanExecuteRoutedEventArgs e) => e.CanExecute = state.Script != null;

    private void GoTo_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        var page = CurrentScriptPage;
        var dlg = new GoToWindow(state.Script!, page?.LabelUnderCaret()) { Owner = this };
        if (dlg.ShowDialog() == true && dlg.Result is { } r)
        {
            GoTo(r.String, r.Offset);
            StatusText.Text = $"Went to {state.Script!.LabelName(r.Offset)}. Alt+Left goes back.";
        }
    }

    private void Find_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        var selected = CurrentScriptPage?.SelectedText();
        if (findWindow == null)
        {
            findWindow = new FindWindow(this, searchOptions, selected);
            findWindow.Closed += (_, _) => findWindow = null;
            findWindow.Show();
        }
        else if (selected != null) findWindow.SetQuery(selected);
        findWindow.FocusQuery();
    }

    private void FindNext_Executed(object sender, ExecutedRoutedEventArgs e) => FindAgain(false);

    private void FindPrevious_Executed(object sender, ExecutedRoutedEventArgs e) => FindAgain(true);

    private void FindAgain(bool backward)
    {
        if (string.IsNullOrEmpty(searchOptions.Query) && findWindow == null) { Find_Executed(this, null!); return; }
        if (findWindow == null)
        {
            findWindow = new FindWindow(this, searchOptions, null);
            findWindow.Closed += (_, _) => findWindow = null;
            findWindow.Show();
            Activate();
        }
        findWindow.Find(backward);
    }

    private void Back_CanExecute(object sender, CanExecuteRoutedEventArgs e) => e.CanExecute = back.Count > 0;

    private void Forward_CanExecute(object sender, CanExecuteRoutedEventArgs e) => e.CanExecute = forward.Count > 0;

    private void Back_Executed(object sender, ExecutedRoutedEventArgs e) => Step(back, forward);

    private void Forward_Executed(object sender, ExecutedRoutedEventArgs e) => Step(forward, back);

    private void Step(List<Place> from, List<Place> to)
    {
        if (from.Count == 0) return;
        var p = from[^1];
        from.RemoveAt(from.Count - 1);
        if (CurrentPlace() is { } here) to.Add(here);
        Restore(p);
    }

    private void Window_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.XButton1 && back.Count > 0) { Step(back, forward); e.Handled = true; }
        else if (e.ChangedButton == MouseButton.XButton2 && forward.Count > 0) { Step(forward, back); e.Handled = true; }
    }

    // ------------------------------------------------------------------ translation files

    public void UpdateTranslationStatus()
    {
        var t = state.Translation;
        int total = state.Script?.Blocks.Sum(b => b.Strings.Count) ?? 0;
        var name = t.FilePath != null ? Path.GetFileName(t.FilePath) : "(unsaved translation)";
        TranslationStatus.Text = $"{name}{(t.Dirty ? " *" : "")}  -  {t.Texts.Count} / {total} strings translated";
    }

    private bool ConfirmDiscard()
    {
        if (!state.Translation.Dirty) return true;
        var r = MessageBox.Show(this, "Save changes to the translation?", Title, MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        if (r == MessageBoxResult.Cancel) return false;
        if (r == MessageBoxResult.Yes) return SaveTranslation(state.Translation.FilePath);
        return true;
    }

    private void SetTranslation(TranslationProject p)
    {
        // Strings now end at [CHOICEn] as well: move text saved under the old, longer strings.
        var notes = state.Script != null ? p.SplitAtStringStarts(state.Script) : new List<string>();
        if (notes.Count > 0)
            MessageBox.Show(this, "Strings now also end at [CHOICEn], so some translated text belongs to the next string. " +
                                  "It has been moved (save to keep the change):\n\n" + string.Join("\n", notes.Take(30)) +
                                  (notes.Count > 30 ? $"\n… and {notes.Count - 30} more" : ""),
                Title, MessageBoxButton.OK, MessageBoxImage.Information);
        state.Translation = p;
        p.Changed += (_, _) => UpdateTranslationStatus();
        UpdateTranslationStatus();
        // Re-create the current page so it shows the new texts.
        if (Nav.SelectedItem is NavNode { CreatePage: not null } node) ContentHost.Content = node.CreatePage();
    }

    private void TryLoadTranslation(string path)
    {
        try
        {
            var p = TranslationProject.Load(path);
            SetTranslation(p);
            state.Settings.LastTranslation = path;
            StatusText.Text = $"Opened {Path.GetFileName(path)}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Could not open {path}:\n{ex.Message}", Title, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private bool SaveTranslation(string? path)
    {
        if (state.Rom == null || state.Script == null || state.Encoder == null) return false;
        if (path == null)
        {
            var dlg = new SaveFileDialog
            {
                Filter = "Translation (*.json)|*.json|All files|*.*",
                FileName = $"translation-{state.Translation.Language}.json",
            };
            if (dlg.ShowDialog(this) != true) return false;
            path = dlg.FileName;
        }
        try
        {
            state.Translation.Save(path, state.Script, state.Rom, state.Encoder, state.LayoutStrategy);
            state.Settings.LastTranslation = path;
            UpdateTranslationStatus();
            StatusText.Text = $"Saved {Path.GetFileName(path)}";
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Could not save {path}:\n{ex.Message}", Title, MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    private void OpenRom_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "SNES ROM (*.sfc;*.smc)|*.sfc;*.smc|All files|*.*" };
        if (dlg.ShowDialog(this) == true) TryLoadRom(dlg.FileName);
    }

    private void NewTranslation_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmDiscard()) return;
        state.Settings.LastTranslation = null;
        SetTranslation(new TranslationProject());
    }

    private void OpenTranslation_Click(object sender, RoutedEventArgs e)
    {
        if (state.Rom == null || !ConfirmDiscard()) return;
        var dlg = new OpenFileDialog { Filter = "Translation (*.json)|*.json|All files|*.*" };
        if (dlg.ShowDialog(this) == true) TryLoadTranslation(dlg.FileName);
    }

    private void SaveTranslation_Click(object sender, RoutedEventArgs e) => SaveTranslation(state.Translation.FilePath);

    private void SaveTranslationAs_Click(object sender, RoutedEventArgs e) => SaveTranslation(null);

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!ConfirmDiscard()) { e.Cancel = true; return; }
        state.SaveSettings();
    }
}
