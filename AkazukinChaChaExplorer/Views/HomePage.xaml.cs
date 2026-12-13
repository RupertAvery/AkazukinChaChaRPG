using System.Windows;
using System.Windows.Controls;
using AkazukinChaChaExplorer.Core;
using AkazukinChaChaExplorer.ViewModels;

namespace AkazukinChaChaExplorer.Views;

public partial class HomePage : UserControl
{
    private readonly AppState state = AppState.Current;
    private bool loading;

    public HomePage()
    {
        InitializeComponent();
        if (state.Rom == null)
        {
            RomInfo.Text = "No ROM loaded. Use File > Open ROM and pick the clean Japanese ROM " +
                           "(\"Akazukin Chacha (Japan).sfc\", headerless or with a copier header).";
            LayoutPanel.Visibility = Visibility.Collapsed;
            WarningsExpander.Visibility = Visibility.Collapsed;
            return;
        }
        var rom = state.Rom;
        RomInfo.Text =
            $"ROM: {rom.Path}\n" +
            $"Internal title: {rom.InternalTitle}    Size: 0x{rom.Length:X} bytes{(rom.HadCopierHeader ? " (copier header removed)" : "")}\n" +
            $"MD5: {rom.Md5}\n" +
            $"Config: {state.Config.BaseDirectory}\n" +
            $"English font: {state.EnglishVariable?.SourcePath ?? "not found"}";
        UseDictionary.IsChecked = state.Translation.UseDictionary;
        loading = true;
        StrategyBox.ItemsSource = state.Config.Layout.Strategies;
        StrategyBox.SelectedItem = state.LayoutStrategy;
        loading = false;
        Warnings.Text = string.Join(Environment.NewLine, state.LoadWarnings);
        WarningsExpander.Header = $"Load warnings ({state.LoadWarnings.Count})";
        Recalculate();
    }

    private void Recalculate()
    {
        if (state.Script == null || state.Rom == null || state.Encoder == null) return;
        var strategy = state.LayoutStrategy;
        var layout = state.Translation.Layout(state.Script, state.Rom, state.Encoder, strategy);
        StrategyDescription.Text = strategy.Description +
            " Saving the translation writes the new offsets, the encoded bytes of every moved string and every pointer change to the JSON file.";
        RomSizeText.Text = $"Patched ROM: 0x{strategy.RomSize:X} bytes ({strategy.RomSize / 1024} KB)";
        BlockGrid.ItemsSource = layout.Blocks.Select(b => new
        {
            b.Name,
            Range = $"${b.Start:X6}-${b.End:X6}",
            Placed = b.Strings.Count == 0 ? "" : $"${b.PlacedStart:X6}-${b.PlacedEnd:X6}",
            Strings = b.Strings.Count,
            Translated = b.Strings.Count(s => s.Translated),
            b.Used,
            b.Capacity,
            Free = strategy.Relocates ? "" : (b.Capacity - b.Used).ToString(),
            Problems = (b.Overflow ? $"over by {b.Used - b.Capacity} bytes; " : "") +
                       $"{b.Strings.Count(s => s.Errors.Count > 0)} strings with errors",
        }).ToList();

        RegionPanel.Visibility = strategy.Relocates ? Visibility.Visible : Visibility.Collapsed;
        RegionGrid.ItemsSource = layout.Regions.Select(r => new
        {
            r.Name,
            Range = $"${r.Start:X6}-${r.End:X6}",
            Cpu = $"${state.Rom.ToCpu(r.Start):X6}-${state.Rom.ToCpu(r.End):X6}",
            r.Capacity,
            r.Used,
            r.Padding,
            Free = r.Overflow ? $"over by {-r.Free}" : r.Free.ToString(),
            Next = $"${r.Next:X6}",
        }).ToList();
        FreedText.Text = layout.Freed.Count == 0 ? "" :
            $"Freed: the original script ranges ({string.Join(", ", layout.Freed.Select(f => $"${f.Start:X6}-${f.End:X6}"))}, " +
            $"{layout.Freed.Sum(f => f.Capacity)} bytes) are no longer read by the script and can be reused.";

        int changed = layout.Pointers.Count(p => p.OldTarget != p.NewTarget);
        int moved = layout.Blocks.SelectMany(b => b.Strings).Count(s => s.Data != null);
        PointerSummary.Text = $"{layout.Pointers.Count} pointers to text outside the script ({layout.Pointers.Count(p => p.Uncertain)} uncertain matches in bank $C0); " +
                              $"{changed} change with this layout. {moved} strings are rewritten.";
        ProblemList.ItemsSource = layout.Blocks.SelectMany(b => b.Strings)
            .Where(s => s.Errors.Count > 0)
            .Take(200)
            .Select(s => $"{s.Label}: {string.Join(" ", s.Errors)}")
            .ToList();
    }

    private void Strategy_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (loading || StrategyBox.SelectedItem is not LayoutStrategyConfig s) return;
        if (state.Translation.LayoutStrategy != s.Id)
        {
            state.Translation.LayoutStrategy = s.Id;
            state.Translation.Dirty = true;
        }
        Recalculate();
    }

    private void Recalculate_Click(object sender, RoutedEventArgs e) => Recalculate();

    private void UseDictionary_Click(object sender, RoutedEventArgs e)
    {
        state.Translation.UseDictionary = UseDictionary.IsChecked == true;
        state.Translation.Dirty = true;
        Recalculate();
    }
}
