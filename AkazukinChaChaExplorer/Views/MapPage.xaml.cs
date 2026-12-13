using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using AkazukinChaChaExplorer.Graphics;
using AkazukinChaChaExplorer.ViewModels;

namespace AkazukinChaChaExplorer.Views;

/// <summary>A field map: the BG2 area map, its VRAM tiles and metatiles (README 3.6).</summary>
public partial class MapPage : UserControl
{
    private readonly AppState state = AppState.Current;
    private readonly MapInfo info;
    private bool ready;
    private BitmapSource? tiles, metas;

    public MapPage(MapInfo info)
    {
        InitializeComponent();
        this.info = info;
        var named = state.Config.Maps.Maps.FirstOrDefault(m => m.Id == info.Number);
        TitleText.Text = $"Map {info.Number}" + (named != null ? $": {named.Name}" : "");
        NotesText.Text = named?.Notes ?? "";
        var sharing = Enumerable.Range(1, state.Config.Maps.MapCount)
            .Where(n => n != info.Number && state.Maps!.Info(n).Area == info.Area).ToList();
        InfoText.Text = $"Area {info.Area}, tileset {info.Tileset}, palette set {info.PaletteSet} (${info.Palette + state.Config.Rom.CpuBase:X6}), " +
                        $"loading list ${info.LoadList + state.Config.Rom.CpuBase:X6}" +
                        (sharing.Count > 0 ? $".  Area {info.Area} is also used by maps {string.Join(", ", sharing)}." : ".");
        foreach (var z in new[] { 1, 2, 3, 4 }) ZoomBox.Items.Add(z);
        ZoomBox.SelectedItem = 1;
        LoadGrid.ItemsSource = state.Maps!.LoadRecords(info).Select((r, i) => new
        {
            Index = i,
            Size = $"${r.Size:X4}",
            Source = $"${r.Source + state.Config.Rom.CpuBase:X6}",
            Dest = $"${r.Dest:X4}",
        }).Where(r => r.Size != "$0000").ToList();
        ready = true;
        RenderMap();
    }

    private int Zoom => ZoomBox.SelectedItem is int z ? z : 1;

    private void RenderMap()
    {
        var r = state.Maps!.Render(info, FullBox.IsChecked == true);
        MapImage.Source = r.Image.ToBitmap();
        ApplyZoom();
    }

    private void ApplyZoom()
    {
        foreach (var img in new[] { MapImage, TilesImage, MetaImage })
        {
            if (img.Source is BitmapSource b)
            {
                int z = img == MapImage ? Zoom : Math.Max(2, Zoom);
                img.Width = b.PixelWidth * z;
                img.Height = b.PixelHeight * z;
            }
        }
    }

    private void Full_Click(object sender, RoutedEventArgs e)
    {
        if (ready) RenderMap();
    }

    private void Zoom_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ready) ApplyZoom();
    }

    private void Tabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ready || e.Source != Tabs) return;
        if (Tabs.SelectedIndex == 1 && tiles == null)
        {
            tiles = state.Maps!.RenderVramTiles(info).ToBitmap();
            TilesImage.Source = tiles;
        }
        else if (Tabs.SelectedIndex == 2 && metas == null)
        {
            metas = state.Maps!.RenderMetatiles(info).ToBitmap();
            MetaImage.Source = metas;
        }
        ApplyZoom();
    }
}
