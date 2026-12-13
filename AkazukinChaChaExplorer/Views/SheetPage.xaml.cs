using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using AkazukinChaChaExplorer.Core;
using AkazukinChaChaExplorer.Graphics;
using AkazukinChaChaExplorer.ViewModels;

namespace AkazukinChaChaExplorer.Views;

/// <summary>A sheet of tiles from the ROM (or a font file), as described in Config/graphics.json.</summary>
public partial class SheetPage : UserControl
{
    private readonly AppState state = AppState.Current;
    private readonly SheetConfig sheet;
    private readonly byte[] data;
    private readonly int dataOffset;
    private readonly int length;
    private bool ready;
    private BitmapSource? bitmap;

    public SheetPage(SheetConfig sheet)
    {
        InitializeComponent();
        this.sheet = sheet;
        TitleText.Text = sheet.Name;
        NotesText.Text = sheet.Notes ?? "";

        if (sheet.File != null)
        {
            var path = state.Config.ResolvePath(sheet.File);
            data = path != null ? File.ReadAllBytes(path) : Array.Empty<byte>();
            InfoText.Text = path != null ? $"File {path}, format {sheet.Format}" : $"File '{sheet.File}' not found.";
        }
        else
        {
            data = state.Rom!.Data;
            InfoText.Text = $"ROM ${sheet.Offset:X6}-${sheet.Offset + sheet.Length - 1:X6} (CPU ${sheet.Offset + state.Config.Rom.CpuBase:X6}), " +
                            $"format {sheet.Format}, {sheet.Length / TileDecoder.TileBytes(sheet.Format)} tiles";
        }
        dataOffset = sheet.Offset;
        length = sheet.Length > 0 ? sheet.Length : Math.Max(0, data.Length - dataOffset);

        bool font = sheet.Format.StartsWith("font");
        int bpp = TileDecoder.BppOf(sheet.Format);
        for (int i = 0; i < state.Config.Rom.PaletteSetCount; i++) PaletteSetBox.Items.Add(i);
        int subs = bpp >= 8 ? 1 : 256 / (1 << bpp);
        for (int i = 0; i < Math.Min(subs, 16); i++) PaletteBox.Items.Add(i);
        foreach (var c in new[] { 8, 16, 24, 32, 48, 64 }) ColumnsBox.Items.Add(c);
        if (!ColumnsBox.Items.Contains(sheet.Columns)) ColumnsBox.Items.Add(sheet.Columns);
        foreach (var z in new[] { 1, 2, 3, 4 }) ZoomBox.Items.Add(z);

        PaletteSetBox.SelectedItem = sheet.PaletteSet;
        PaletteBox.SelectedItem = Math.Min(sheet.Palette, PaletteBox.Items.Count - 1);
        ColumnsBox.SelectedItem = sheet.Columns;
        ZoomBox.SelectedItem = 2;
        PaletteSetBox.IsEnabled = PaletteBox.IsEnabled = GrayBox.IsEnabled = !font;
        ready = true;
        Render();
    }

    private void Option_Changed(object sender, RoutedEventArgs e)
    {
        if (ready) Render();
    }

    private void Zoom_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ready) ApplyZoom();
    }

    private int Columns => ColumnsBox.SelectedItem is int c ? c : 16;

    private void Render()
    {
        var fmt = sheet.Format;
        int tileBytes = TileDecoder.TileBytes(fmt);
        var (tw, th) = TileDecoder.TileSize(fmt);
        int count = length / tileBytes;
        int cols = Columns;
        int rows = Math.Max(1, (count + cols - 1) / cols);
        var img = new PixelBuffer(cols * tw, rows * th, PixelBuffer.Argb(32, 32, 32));

        int bpp = TileDecoder.BppOf(fmt);
        uint[] colours;
        var rangePalettes = new List<(int Start, int End, uint[] Colours)>();
        if (fmt.StartsWith("font"))
        {
            colours = new[] { PixelBuffer.Argb(255, 255, 255), PixelBuffer.Argb(0, 0, 0) };
        }
        else if (GrayBox.IsChecked == true || state.Rom == null)
        {
            colours = SnesPalette.Gray(bpp);
        }
        else
        {
            int set = PaletteSetBox.SelectedItem is int s ? s : sheet.PaletteSet;
            int sub = PaletteBox.SelectedItem is int p ? p : sheet.Palette;
            colours = SnesPalette.Sub(SnesPalette.PaletteSet(state.Rom, state.Config.Rom, set), sub, bpp);
            foreach (var r in sheet.PaletteRanges)
                rangePalettes.Add((r.Offset, r.Offset + r.Length,
                    SnesPalette.Sub(SnesPalette.PaletteSet(state.Rom, state.Config.Rom, r.PaletteSet), r.Palette, bpp)));
        }

        for (int i = 0; i < count; i++)
        {
            int at = dataOffset + i * tileBytes;
            if (at + tileBytes > data.Length) break;
            var c = colours;
            foreach (var r in rangePalettes)
                if (at >= r.Start && at < r.End) c = r.Colours;
            img.DrawIndexed(TileDecoder.Decode(data, at, fmt), (i % cols) * tw, (i / cols) * th, c);
        }
        bitmap = img.ToBitmap();
        SheetImage.Source = bitmap;
        ApplyZoom();
    }

    private void ApplyZoom()
    {
        if (bitmap == null) return;
        int z = ZoomBox.SelectedItem is int v ? v : 2;
        SheetImage.Width = bitmap.PixelWidth * z;
        SheetImage.Height = bitmap.PixelHeight * z;
    }

    private void Image_MouseMove(object sender, MouseEventArgs e)
    {
        if (bitmap == null) return;
        var p = e.GetPosition(SheetImage);
        var (tw, th) = TileDecoder.TileSize(sheet.Format);
        double sx = SheetImage.ActualWidth / bitmap.PixelWidth;
        int tx = (int)(p.X / sx) / tw, ty = (int)(p.Y / sx) / th;
        int index = ty * Columns + tx;
        int at = dataOffset + index * TileDecoder.TileBytes(sheet.Format);
        HoverText.Text = sheet.File == null
            ? $"tile ${index:X3}  offset ${at:X6}  CPU ${at + state.Config.Rom.CpuBase:X6}"
            : $"glyph ${index:X3}  offset ${at:X4}";
    }
}
