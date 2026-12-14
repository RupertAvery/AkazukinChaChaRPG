using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using AkazukinChaChaExplorer.Core;
using AkazukinChaChaExplorer.ViewModels;

namespace AkazukinChaChaExplorer.Views;

/// <summary>A pointer table, or every pointer of one type: where each pointer is, what it points at, and the text there.</summary>
public partial class PointerPage : UserControl
{
    private readonly List<PointerRow> rows;
    private readonly ICollectionView view;

    /// <summary>The table this page shows, or null for a pointer type.</summary>
    public PointerTableConfig? Table { get; }
    /// <summary>The pointer type this page shows, or null for a table.</summary>
    public string? Type { get; }

    public PointerPage(PointerTableConfig table) : this(PointerRows.ForTable(AppState.Current, table))
    {
        Table = table;
        TitleText.Text = $"{table.Name}  ${table.Start:X6}-${table.End:X6}";
        DescriptionText.Text = table.Description;
        ReadByText.Text = string.IsNullOrEmpty(table.ReadBy) ? "" : "Read by " + table.ReadBy;
        CountText.Text = $"{table.Count} entries of {table.EntrySize} bytes";
        if (rows.All(r => r.Note.Length == 0)) NoteColumn.Visibility = Visibility.Collapsed;
    }

    public PointerPage(string type) : this(PointerRows.ForType(AppState.Current, type))
    {
        Type = type;
        var info = AppState.Current.Config.Script.PointerTypes.FirstOrDefault(t => t.Id == type);
        TitleText.Text = info != null ? $"{info.Title}  ({type})" : type;
        DescriptionText.Text = info?.Description ?? "";
        ReadByText.Visibility = Visibility.Collapsed;
        TypeColumn.Visibility = Visibility.Collapsed;
        NameColumn.Header = "Table";
        if (rows.All(r => r.Name.Length == 0)) NameColumn.Visibility = Visibility.Collapsed;
        if (rows.All(r => r.Note.Length == 0)) NoteColumn.Visibility = Visibility.Collapsed;
        CountText.Text = $"{rows.Count} pointers";
    }

    private PointerPage(List<PointerRow> rows)
    {
        InitializeComponent();
        this.rows = rows;
        view = CollectionViewSource.GetDefaultView(rows);
        view.Filter = o =>
        {
            var f = FilterBox?.Text;
            if (string.IsNullOrEmpty(f)) return true;
            var r = (PointerRow)o;
            return new[] { r.Name, r.LocationText, r.CpuText, r.TargetLabel, r.Kind, r.Original, r.Translation, r.Note, r.Context }
                .Any(x => x.Contains(f, StringComparison.OrdinalIgnoreCase));
        };
        Grid.ItemsSource = view;
    }

    public int? SelectedLocation => (Grid.SelectedItem as PointerRow)?.Location;

    /// <summary>Selects the row for a pointer location.</summary>
    public void Select(int location)
    {
        var row = rows.FirstOrDefault(r => r.Location == location);
        if (row == null) return;
        if (!view.Filter(row)) { FilterBox.Text = ""; view.Refresh(); }
        Grid.SelectedItem = row;
        Grid.ScrollIntoView(row);
    }

    private void Filter_Changed(object sender, TextChangedEventArgs e) => view.Refresh();

    private void Go(PointerRow? row)
    {
        if (row?.GoString == null) return;
        (Window.GetWindow(this) as MainWindow)?.GoTo(row.GoString, row.GoOffset);
    }

    private void Target_Click(object sender, RoutedEventArgs e) => Go((sender as FrameworkContentElement)?.DataContext as PointerRow);

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => Go(Grid.SelectedItem as PointerRow);

    private void Grid_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        Go(Grid.SelectedItem as PointerRow);
        e.Handled = true;
    }
}
