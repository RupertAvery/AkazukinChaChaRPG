using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AkazukinChaChaExplorer.Core;

namespace AkazukinChaChaExplorer.Views;

/// <summary>Ctrl+G: type a label or address, pick from the labels that match, and go there.</summary>
public partial class GoToWindow : Window
{
    public sealed record Suggestion(string Label, string Where, string Snippet);

    private readonly ScriptDatabase db;
    private bool picking;

    /// <summary>The string and offset to go to, set when the dialog returns true.</summary>
    public (ScriptString String, int Offset)? Result { get; private set; }

    public GoToWindow(ScriptDatabase db, string? initial)
    {
        InitializeComponent();
        this.db = db;
        LabelBox.Text = initial ?? "@";
        LabelBox.SelectAll();
        if (initial == null) LabelBox.CaretIndex = LabelBox.Text.Length;
    }

    private void LabelBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        Message.Text = "";
        if (picking) return;
        var q = LabelBox.Text.Trim().TrimStart('@', '$');
        if (q.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) q = q[2..];
        if (q.Length == 0 || !Regex.IsMatch(q, "^[0-9A-Fa-f]+$"))
        {
            Suggestions.ItemsSource = null;
            return;
        }
        Suggestions.ItemsSource = db.Labels
            .Where(kv => kv.Key.Contains(q, StringComparison.OrdinalIgnoreCase))
            .OrderBy(kv => kv.Key[1..].StartsWith(q, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(kv => kv.Value.Offset)
            .Take(300)
            .Select(kv => new Suggestion(kv.Key,
                kv.Value.Offset == kv.Value.Owner.Offset ? $"{kv.Value.Owner.Block}" : $"{kv.Value.Owner.Block}, inside {kv.Value.Owner.Label}",
                Preview(kv.Value.Owner)))
            .ToList();
    }

    private static string Preview(ScriptString s)
    {
        var t = Regex.Replace(s.FlatText, @"\[[^\]]*\]", "");
        return t.Length > 30 ? t[..30] + "…" : t;
    }

    private void LabelBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Arrow keys move through the suggestions without leaving the text box.
        if (Suggestions.Items.Count == 0) return;
        if (e.Key == Key.Down || e.Key == Key.Up)
        {
            int i = Suggestions.SelectedIndex + (e.Key == Key.Down ? 1 : -1);
            Suggestions.SelectedIndex = Math.Clamp(i, 0, Suggestions.Items.Count - 1);
            Suggestions.ScrollIntoView(Suggestions.SelectedItem);
            e.Handled = true;
        }
    }

    private void Suggestions_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Suggestions.SelectedItem is not Suggestion s) return;
        picking = true;
        LabelBox.Text = s.Label;
        LabelBox.CaretIndex = LabelBox.Text.Length;
        picking = false;
    }

    private void Suggestions_MouseDoubleClick(object sender, MouseButtonEventArgs e) => Go_Click(sender, e);

    private void Go_Click(object sender, RoutedEventArgs e)
    {
        var r = db.Resolve(LabelBox.Text);
        if (r == null)
        {
            Message.Text = $"'{LabelBox.Text.Trim()}' is not a label or an address inside a script block.";
            LabelBox.Focus();
            LabelBox.SelectAll();
            return;
        }
        Result = r;
        DialogResult = true;
    }
}
