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

/// <summary>One line of the references list under the original: a tag in this string that names a label (out),
/// or a tag elsewhere that names this string or one of its inner labels (in).</summary>
public sealed class ReferenceItem
{
    public required string Arrow { get; init; }
    /// <summary>The label to show as the link: the target for an outgoing tag, the string holding the tag for an incoming one.</summary>
    public required string Label { get; init; }
    public required string Tag { get; init; }
    public string Snippet { get; init; } = "";
    public string ToolTip { get; init; } = "";
    public ScriptString? GoString { get; init; }
    public int GoOffset { get; init; }
    /// <summary>Text to select in the target's original (the tag, for an incoming reference).</summary>
    public string? Highlight { get; init; }
    /// <summary>A pointer from outside the script: the link opens its pointer table or type page.</summary>
    public TextPointer? Pointer { get; init; }
    public bool IsLink => GoString != null || Pointer != null;
}
