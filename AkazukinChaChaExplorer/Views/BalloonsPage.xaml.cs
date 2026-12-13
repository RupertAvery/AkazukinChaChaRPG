using System.Text;
using System.Windows.Controls;
using AkazukinChaChaExplorer.Graphics;
using AkazukinChaChaExplorer.ViewModels;

namespace AkazukinChaChaExplorer.Views;

public partial class BalloonsPage : UserControl
{
    private const string Sample = "The quick brown fox jumps over the lazy dog while Chacha, Riiya and Shiine watch it all happen";

    public BalloonsPage()
    {
        InitializeComponent();
        var state = AppState.Current;
        var dialog = state.Dialog;
        if (dialog == null) return;
        int zoom = Math.Max(2, state.Options.PreviewZoom);

        // First original page that uses each balloon type.
        var examples = new Dictionary<int, (DialogPage Page, string Label)>();
        foreach (var s in state.Script!.Blocks.SelectMany(b => b.Strings))
        {
            foreach (var p in dialog.LayoutJapanese(s))
                examples.TryAdd(p.Blurb.Code, (p, s.Label));
            if (examples.Count >= dialog.Blurbs.Count) break;
        }

        var items = new List<object>();
        foreach (var b in dialog.Blurbs.OrderBy(b => b.Code))
        {
            var text = new StringBuilder($"[{b.Name}]");
            var words = Sample.Split(' ');
            for (int line = 0, w = 0; line < b.Lines; line++)
            {
                var sb = new StringBuilder();
                while (true)
                {
                    var next = sb.Length == 0 ? words[w % words.Length] : sb + " " + words[w % words.Length];
                    if (next.Length > b.Columns) break;
                    sb.Clear().Append(next);
                    w++;
                }
                text.Append(sb).Append("[BREAK]");
            }
            var en = dialog.English != null ? dialog.LayoutEnglish(text.ToString(), false).Select(dialog.Render).FirstOrDefault() : null;
            DialogRenderer.RenderedPage? jp = examples.TryGetValue(b.Code, out var ex) ? dialog.Render(ex.Page) : null;
            items.Add(new
            {
                Title = $"{b.Name} (${b.Code:X2}): {b.Columns} columns x {b.Lines} lines, template '{b.Template}'",
                Note = b.Note ?? "",
                English = en?.Image.ToBitmap(),
                EnglishWidth = (en?.Image.Width ?? 0) * zoom,
                EnglishHeight = (en?.Image.Height ?? 0) * zoom,
                Japanese = jp?.Image.ToBitmap(),
                JapaneseWidth = (jp?.Image.Width ?? 0) * zoom,
                JapaneseHeight = (jp?.Image.Height ?? 0) * zoom,
                JapaneseSource = jp != null ? ex.Label : "not used",
            });
        }
        List.ItemsSource = items;
    }
}
