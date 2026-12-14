using System.Collections.ObjectModel;

namespace AkazukinChaChaExplorer.ViewModels;

/// <summary>A node of the tree on the left.  Selecting it shows the page from CreatePage.</summary>
public sealed class NavNode : Observable
{
    private bool isExpanded;
    private bool isSelected;

    public string Header { get; }
    public string? ToolTip { get; init; }
    public ObservableCollection<NavNode> Children { get; } = new();
    public Func<object>? CreatePage { get; init; }

    public bool IsExpanded { get => isExpanded; set => Set(ref isExpanded, value); }
    public bool IsSelected { get => isSelected; set => Set(ref isSelected, value); }

    public NavNode(string header, Func<object>? createPage = null)
    {
        Header = header;
        CreatePage = createPage;
    }

    public NavNode Add(NavNode child)
    {
        Children.Add(child);
        return child;
    }
}
