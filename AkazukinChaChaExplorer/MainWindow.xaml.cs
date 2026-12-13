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

    public MainWindow()
    {
        InitializeComponent();
        DataContext = state;
        Nav.ItemsSource = roots;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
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
        var home = new NavNode("ROM", () => new HomePage());
        roots.Add(home);

        var scripts = new NavNode("Scripts") { IsExpanded = true };
        foreach (var block in state.Script!.Blocks)
        {
            var b = block;
            scripts.Add(new NavNode($"{b.Name}  (${b.Config.Start:X6}, {b.Strings.Count} strings)", () => new ScriptBankPage(b))
            {
                ToolTip = b.Config.Title,
            });
        }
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
