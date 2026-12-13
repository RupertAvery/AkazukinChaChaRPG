using System.Windows.Media;
using AkazukinChaChaExplorer.Core;

namespace AkazukinChaChaExplorer.ViewModels;

/// <summary>One string in the bank's list.</summary>
public sealed class ScriptRow : Observable
{
    private readonly TranslationProject project;

    public ScriptString String { get; }
    public string Label => String.Label;
    public string Offset => "$" + Hex.X6(String.Offset);
    public int Length => String.Length;
    public int RefCount => String.Refs.Count;
    public string Original { get; }
    public string Translation => Flatten(project.GetText(Label));
    public string Status => project.IsTranslated(Label) ? "✓" : "";

    public ScriptRow(ScriptString s, TranslationProject project)
    {
        String = s;
        this.project = project;
        Original = Flatten(s.TemplateText);
    }

    private static string Flatten(string text)
    {
        var t = text.Replace("\r", "").Replace("\n", " ");
        return t.Length > 160 ? t[..160] + "…" : t;
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(Translation));
        OnPropertyChanged(nameof(Status));
    }
}

/// <summary>One balloon in the preview pane.</summary>
public sealed class PreviewPage
{
    public required string Caption { get; init; }
    public required ImageSource Image { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
    public string Problems { get; init; } = "";
    public bool HasProblems => Problems.Length > 0;
}
