using System.Windows;
using System.Windows.Controls;
using Wpf.Ui.Controls;
using ZiTech.App.UI.Effects;
using ZiTech.App.ViewModels;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using TextBlock = System.Windows.Controls.TextBlock;
using TreeView = System.Windows.Controls.TreeView;
using TreeViewItem = System.Windows.Controls.TreeViewItem;

namespace ZiTech.App.Shell.BuiltIn;

/// <summary>Встроенный простой навигатор (дерево корня и узлов). Модуль навигатора заменяет его своим <see cref="INavigatorProvider"/>.</summary>
public sealed class SimpleNavigatorProvider : INavigatorProvider
{
    public FrameworkElement Create(DocumentViewModel document, IShell shell) => new SimpleNavigator(document);
}

/// <summary>Дерево ТП: перестраивается после каждой правки, выбор пишет в <see cref="DocumentViewModel.SelectedObject"/>.</summary>
public sealed class SimpleNavigator : TreeView, IDisposable
{
    private readonly DocumentViewModel _doc;
    private bool _rebuilding;

    public SimpleNavigator(DocumentViewModel doc)
    {
        _doc = doc;
        SetResourceReference(BackgroundProperty, "Zs.Panel");
        BorderThickness = new Thickness(0);
        _doc.Changed += OnChanged;
        SelectedItemChanged += (_, e) =>
        {
            if (!_rebuilding && e.NewValue is TreeViewItem { Tag: { } tag }) _doc.SelectedObject = tag;
        };
        Rebuild();
    }

    private void OnChanged(object? sender, EventArgs e) => Rebuild();

    private void Rebuild()
    {
        _rebuilding = true;
        try
        {
            Items.Clear();
            var root = Item(_doc.Title, SymbolRegular.DocumentBulletList24, _doc.Process);
            foreach (var n in _doc.Process.Children) root.Items.Add(NodeItem(n));
            root.IsExpanded = true;
            Items.Add(root);
            Select(root);
        }
        finally { _rebuilding = false; }
    }

    private void Select(TreeViewItem item)
    {
        if (ReferenceEquals(item.Tag, _doc.SelectedObject)) { item.IsSelected = true; return; }
        foreach (TreeViewItem child in item.Items) Select(child);
    }

    private TreeViewItem NodeItem(ProcessNode n)
    {
        var item = n switch
        {
            Operation op => Item($"{op.Number} {op.Name}".Trim() is { Length: > 0 } s ? s : "Операция", SymbolRegular.Wrench24, n),
            Step st => Item($"{st.Number}. {Short(st.Text)}", SymbolRegular.TextBulletListLtr24, n),
            Comment c => Item($"Комментарий: {Short(c.Text)}", SymbolRegular.Comment24, n),
            TechInstruction ti => Item($"ТИ: {Short(ti.Text)}", SymbolRegular.BookInformation24, n),
            _ => Item(n.GetType().Name, SymbolRegular.Circle24, n),
        };
        foreach (var c in n.GetChildren()) item.Items.Add(NodeItem(c));
        item.IsExpanded = true;
        return item;
    }

    private static string Short(RichText t)
    {
        var s = t.ToPlain().ReplaceLineEndings(" ");
        return s.Length > 60 ? s[..60] + "…" : s;
    }

    private static TreeViewItem Item(string text, SymbolRegular icon, object tag)
    {
        var header = new StackPanel { Orientation = Orientation.Horizontal };
        var symbol = new SymbolIcon { Symbol = icon, FontSize = 16, Margin = new Thickness(0, 0, 8, 0) };
        symbol.SetResourceReference(SymbolIcon.ForegroundProperty, "Zs.TextSecondary");
        header.Children.Add(symbol);
        header.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        return new TreeViewItem { Header = header, Tag = tag };
    }

    public void Dispose() => _doc.Changed -= OnChanged;
}
