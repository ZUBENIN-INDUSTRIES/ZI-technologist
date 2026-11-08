using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Wpf.Ui.Controls;
using ZiTech.App.UI.Hints;
using ZiTech.App.Shell;
using ZiTech.App.UI.Effects;
using ZiTech.App.ViewModels;
using ZiTech.Catalogs;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;
using ZiTech.Core.Validation;
using Button = System.Windows.Controls.Button;
using MenuItem = System.Windows.Controls.MenuItem;
using TextBlock = System.Windows.Controls.TextBlock;
using TreeView = System.Windows.Controls.TreeView;
using TreeViewItem = System.Windows.Controls.TreeViewItem;

namespace ZiTech.App.Views.Navigator;

/// <summary>Навигатор ТП модуля «Навигатор»: заменяет встроенное простое дерево.</summary>
public sealed class ProcessNavigatorProvider(NodeClipboard clipboard, INextOperationAdvisor? advisor = null, IStandardCatalog? standard = null) : INavigatorProvider
{
    public FrameworkElement Create(DocumentViewModel document, IShell shell) => new ProcessNavigator(document, shell.Dialogs, clipboard, advisor, standard);
}

/// <summary>
/// Элемент дерева по макету: полоска «добавлено» (3 px), иконка по типу, номер жирным, подпись, значок готовности справа.
/// Помнит ключ, объект и вид; подпись обновляется на месте.
/// </summary>
internal sealed class NavTreeItem : TreeViewItem
{
    private readonly System.Windows.Shapes.Rectangle _bar = new() { Width = 3, Margin = new Thickness(0, 1, 6, 1) };
    private readonly TextBlock _number = new() { VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 6, 0) };
    private readonly TextBlock _label = new() { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly SymbolIcon _icon = new() { FontSize = 16, Margin = new Thickness(0, 0, 6, 0) };
    private readonly SymbolIcon _status = new() { FontSize = 14, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };

    /// <summary>Ширина вертикальной полосы прокрутки дерева с зазором.</summary>
    internal const double ScrollBarRoom = 14;

    public NavTreeItem(NavItem item)
    {
        Key = item.Key;
        // Неявный стиль WPF-UI задан для TreeViewItem, а не для наследника — подключить явно.
        SetResourceReference(StyleProperty, typeof(TreeViewItem));
        // Справа — место под полосу прокрутки WPF-UI (она лежит поверх содержимого): значок готовности не уходит под неё.
        var header = new DockPanel { LastChildFill = true, MinHeight = 22, Margin = new Thickness(0, 0, ScrollBarRoom, 0) };
        DockPanel.SetDock(_bar, Dock.Left);
        DockPanel.SetDock(_icon, Dock.Left);
        DockPanel.SetDock(_number, Dock.Left);
        DockPanel.SetDock(_status, Dock.Right);
        header.Children.Add(_bar);
        header.Children.Add(_icon);
        header.Children.Add(_number);
        header.Children.Add(_status);
        header.Children.Add(_label);
        _bar.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Zs.Success");
        Header = header;
        IsExpanded = item.ExpandedByDefault;
        Update(item);
    }

    public string Key { get; }
    public object? Target { get; private set; }
    public NavItemKind Kind { get; private set; }
    public NodeStatus Status { get; private set; }
    public bool IsNew { get; private set; }

    /// <summary>Подпись без номера (номер — отдельным жирным полем).</summary>
    public string LabelText => _label.Text;

    public void Update(NavItem item)
    {
        Target = item.Target;
        Kind = item.Kind;
        Status = item.Status;
        IsNew = item.IsNew;
        var (number, text) = Split(item);
        if (!Equals(_label.Text, text)) _label.Text = text;
        _number.Text = number;
        _number.Visibility = number.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        ToolTip = item.Label.Length > 40 ? item.Label : null;
        var (symbol, brushKey) = Icon(item.Kind);
        _icon.Symbol = symbol;
        _icon.SetResourceReference(SymbolIcon.ForegroundProperty, brushKey);
        _label.FontWeight = item.Kind is NavItemKind.Root or NavItemKind.Group ? FontWeights.SemiBold : FontWeights.Normal;
        _label.SetResourceReference(TextBlock.ForegroundProperty, item.Kind is NavItemKind.Equipment or NavItemKind.Worker or NavItemKind.Tooling or NavItemKind.Material
            ? "Zs.TextSecondary" : "Zs.Text");
        _bar.Opacity = item.IsNew ? 1 : 0;
        if (item.IsNew) _bar.ToolTip = "Добавлено в этом сеансе";

        var (statusSymbol, statusKey, statusText) = StatusIcon(item.Status);
        _status.Visibility = item.Status == NodeStatus.None ? Visibility.Collapsed : Visibility.Visible;
        _status.Symbol = statusSymbol;
        _status.SetResourceReference(SymbolIcon.ForegroundProperty, statusKey);
        _status.ToolTip = statusText;
        System.Windows.Automation.AutomationProperties.SetName(this, item.Label);
    }

    /// <summary>Номер операции («005») или перехода («1.») отдельно от подписи.</summary>
    private static (string Number, string Text) Split(NavItem item)
    {
        var label = item.Label;
        switch (item.Target)
        {
            case Operation op when op.Number.Trim() is { Length: > 0 } n && label.StartsWith(n + " ", StringComparison.Ordinal):
                return (n, label[(n.Length + 1)..]);
            case Step st when st.Number.Trim() is { Length: > 0 } n && label.StartsWith(n + ". ", StringComparison.Ordinal):
                return (n + ".", label[(n.Length + 2)..]);
            default:
                return ("", label);
        }
    }

    /// <summary>Значок готовности: символ, ключ цвета, подпись.</summary>
    public static (SymbolRegular Symbol, string BrushKey, string Text) StatusIcon(NodeStatus s) => s switch
    {
        NodeStatus.Ok => (SymbolRegular.Checkmark16, "Zs.Success", "Готово: замечаний проверки нет"),
        NodeStatus.Incomplete => (SymbolRegular.Warning16, "Zs.Warning", "Неполно: есть предупреждения проверки ТП"),
        NodeStatus.Error => (SymbolRegular.ErrorCircle16, "Zs.Error", "Ошибка: см. «Проверка ТП»"),
        _ => (SymbolRegular.Circle16, "Zs.Muted", ""),
    };

    /// <summary>Иконка по типу узла и ключ ресурса её цвета (<c>Zs.*</c>, меняется с темой).</summary>
    public static (SymbolRegular Symbol, string BrushKey) Icon(NavItemKind kind) => kind switch
    {
        NavItemKind.Root => (SymbolRegular.DocumentBulletList24, "Zs.TextSecondary"),
        NavItemKind.Instruction => (SymbolRegular.BookInformation24, "Zs.Warning"),
        NavItemKind.Operation => (SymbolRegular.Wrench24, "Zs.Accent"),
        NavItemKind.Step => (SymbolRegular.TextBulletListLtr24, "Zs.TextSecondary"),
        NavItemKind.Comment => (SymbolRegular.Comment24, "Zs.Muted"),
        NavItemKind.Resources => (SymbolRegular.Toolbox24, "Zs.Muted"),
        NavItemKind.Equipment => (SymbolRegular.BuildingFactory24, "Zs.Muted"),
        NavItemKind.Worker => (SymbolRegular.Person24, "Zs.Muted"),
        NavItemKind.Tooling => (SymbolRegular.Ruler24, "Zs.Muted"),
        NavItemKind.SourceData => (SymbolRegular.DocumentData24, "Zs.TextSecondary"),
        NavItemKind.Material => (SymbolRegular.Cube24, "Zs.Muted"),
        _ => (SymbolRegular.Folder24, "Zs.TextSecondary"),
    };
}

/// <summary>
/// Навигатор ТП: панель кнопок по типу узла,
/// дерево с иконками, контекстным меню, клавишами (Ins, Ctrl+Del, Ctrl+C/X/V, Ctrl+↑/↓, цифровая «*») и
/// перетаскиванием (Ctrl — копия). После правки дерево обновляется на месте: раскрытие и прокрутка сохраняются.
/// Выбор узла пишет в <see cref="DocumentViewModel.SelectedObject"/>.
/// </summary>
public sealed class ProcessNavigator : Grid, IDisposable
{
    private const string DragFormat = "ZiTech.NodeId";
    private readonly DocumentViewModel _doc;
    private readonly IDialogService _dialogs;
    private readonly NodeClipboard _clipboard;
    private readonly TreeView _tree = new();
    private readonly HashSet<string> _expandedGroups = new(StringComparer.Ordinal);
    private readonly FrameworkElement _empty;
    private readonly Grid _treeHost = new();
    private readonly Dictionary<string, NavTreeItem> _items = new(StringComparer.Ordinal);
    private readonly Button _addButton, _upButton, _downButton, _deleteButton;
    private bool _rebuildPending, _syncing;
    private Point _dragStart;
    private NavTreeItem? _dragItem;

    public ProcessNavigator(DocumentViewModel doc, IDialogService dialogs, NodeClipboard clipboard,
        INextOperationAdvisor? advisor = null, IStandardCatalog? standard = null)
    {
        _advisor = advisor;
        _standard = standard;
        _doc = doc;
        _dialogs = dialogs;
        _clipboard = clipboard;

        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // ── Заголовок «Дерево ТП» ──
        var head = new DockPanel { Height = 36, Margin = new Thickness(0, 0, 0, 0) };
        var title = new TextBlock { Text = "Дерево ТП", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) };
        head.Children.Add(title);
        Children.Add(head);

        // ── Панель кнопок ──
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 4) };
        SetRow(bar, 1);
        _addButton = ToolButton(SymbolRegular.Add24, "tree.add", "Ins", OpenAddMenu);
        _upButton = ToolButton(SymbolRegular.ArrowUp24, "tree.up", "Ctrl+↑", () => { if (Actions.SelectedResource is not null) Actions.MoveResource(-1); else Actions.Move(-1); });
        _downButton = ToolButton(SymbolRegular.ArrowDown24, "tree.down", "Ctrl+↓", () => { if (Actions.SelectedResource is not null) Actions.MoveResource(+1); else Actions.Move(+1); });
        _deleteButton = ToolButton(SymbolRegular.Delete24, "tree.delete", "Ctrl+Del", () => { if (Actions.SelectedResource is not null) Actions.DeleteResource(); else Actions.Delete(); });
        var expand = ToolButton(SymbolRegular.ChevronDoubleDown20, "tree.expandAll", null, () => SetExpanded(_tree.Items, true));
        var collapse = ToolButton(SymbolRegular.ChevronDoubleUp20, "tree.collapseAll", null, () => SetExpanded(_tree.Items, false));
        foreach (var b in new[] { _addButton, _upButton, _downButton, _deleteButton, expand, collapse }) bar.Children.Add(b);
        Children.Add(bar);

        // ── Легенда ──
        var legend = Legend();
        SetRow(legend, 3);
        Children.Add(legend);

        // ── Дерево ──
        _tree.SetResourceReference(Control.BackgroundProperty, "Zs.Panel");
        _tree.BorderThickness = new Thickness(0);
        ScrollViewer.SetHorizontalScrollBarVisibility(_tree, ScrollBarVisibility.Disabled);
        _tree.AllowDrop = true;
        // Дерево и пустое состояние — в одной колонке: «Операций пока нет» стоит под последним узлом, а не поверх узлов.
        _treeHost.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _treeHost.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _tree.SetBinding(MaxHeightProperty, new System.Windows.Data.Binding(nameof(ActualHeight)) { Source = _treeHost });
        _treeHost.Children.Add(_tree);
        _empty = EmptyState();
        SetRow(_empty, 1);
        _treeHost.Children.Add(_empty);
        SetRow(_treeHost, 2);
        Children.Add(_treeHost);
        _tree.AddHandler(TreeViewItem.ExpandedEvent, new RoutedEventHandler((_, e) => TrackGroup(e.OriginalSource, true)));
        _tree.AddHandler(TreeViewItem.CollapsedEvent, new RoutedEventHandler((_, e) => TrackGroup(e.OriginalSource, false)));
        _tree.SelectedItemChanged += OnTreeSelectionChanged;
        _tree.PreviewMouseRightButtonDown += OnRightButtonDown;
        _tree.ContextMenuOpening += OnContextMenuOpening;
        _tree.ContextMenu = new ContextMenu();
        _tree.PreviewKeyDown += OnTreeKeyDown;
        _tree.PreviewMouseLeftButtonDown += (_, e) => { _dragStart = e.GetPosition(_tree); _dragItem = ItemAt(e.OriginalSource); };
        _tree.PreviewMouseMove += OnTreeMouseMove;
        _tree.DragOver += OnDragOver;
        _tree.Drop += OnDrop;

        _doc.Changed += OnDocChanged;
        _doc.PropertyChanged += OnDocPropertyChanged;
        RebuildNow();
    }

    private readonly INextOperationAdvisor? _advisor;
    private readonly IStandardCatalog? _standard;

    private ProcessActions Actions => new(_doc, _dialogs, _clipboard, _advisor, _standard);

    private void TrackGroup(object source, bool expanded)
    {
        if (source is not NavTreeItem { Kind: NavItemKind.Group } g) return;
        if (expanded) _expandedGroups.Add(g.Key); else _expandedGroups.Remove(g.Key);
    }

    /// <summary>Пустой ТП: «Операций пока нет» и кнопка «+ Операция» под узлами дерева.</summary>
    private FrameworkElement EmptyState()
    {
        var text = new TextBlock { Text = "Операций пока нет.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        text.SetResourceReference(TextBlock.ForegroundProperty, "Zs.TextSecondary");
        var add = new Button
        {
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    new SymbolIcon { Symbol = SymbolRegular.Add16, FontSize = 14, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center },
                    new TextBlock { Text = "Операция", VerticalAlignment = VerticalAlignment.Center },
                },
            },
            HorizontalAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(12, 4, 12, 4),
        };
        Hint.SetKey(add, "navigator.empty.addOperation");
        System.Windows.Automation.AutomationProperties.SetAutomationId(add, "navigator.empty.addOperation");
        add.Click += (_, _) => Actions.Add(NodeKind.Operation);
        return new StackPanel { Margin = new Thickness(24, 12, 8, 0), VerticalAlignment = VerticalAlignment.Top, Children = { text, add } };
    }

    /// <summary>Элементы дерева (для проверок).</summary>
    internal IEnumerable<NavTreeItem> Items() => _items.Values;

    /// <summary>Легенда под деревом: «добавлено / готово / неполно / ошибка».</summary>
    private static FrameworkElement Legend()
    {
        var panel = new WrapPanel { Margin = new Thickness(4, 6, 0, 0) };
        var bar = new System.Windows.Shapes.Rectangle { Width = 3, Height = 10, Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
        bar.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Zs.Success");
        panel.Children.Add(bar);
        panel.Children.Add(LegendText("добавлено"));
        foreach (var s in new[] { NodeStatus.Ok, NodeStatus.Incomplete, NodeStatus.Error })
        {
            var (symbol, key, _) = NavTreeItem.StatusIcon(s);
            var icon = new SymbolIcon { Symbol = symbol, FontSize = 12, Margin = new Thickness(12, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
            icon.SetResourceReference(SymbolIcon.ForegroundProperty, key);
            panel.Children.Add(icon);
            panel.Children.Add(LegendText(s switch { NodeStatus.Ok => "готово", NodeStatus.Incomplete => "неполно", _ => "ошибка" }));
        }
        return panel;
    }

    private static TextBlock LegendText(string text)
    {
        var t = new TextBlock { Text = text, FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
        t.SetResourceReference(TextBlock.ForegroundProperty, "Zs.Muted");
        return t;
    }

    private static Button ToolButton(SymbolRegular icon, string hintKey, string? shortcut, Action click)
    {
        var b = new Button
        {
            Style = (Style)Application.Current.FindResource("ZsIconButton"),
            Content = new SymbolIcon { Symbol = icon, FontSize = 16 },
            Width = 28,
            Height = 28,
            Margin = new Thickness(0, 0, 2, 0),
        };
        Hint.SetKey(b, hintKey);
        Hint.SetShortcut(b, shortcut);
        b.Click += (_, _) => click();
        return b;
    }

    // ── Построение дерева ──

    private void OnDocChanged(object? sender, EventArgs e)
    {
        // Отложить: правка часто приходит из LostFocus поля редактора в момент щелчка по дереву.
        if (_rebuildPending) return;
        _rebuildPending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, RebuildNow);
    }

    private void RebuildNow()
    {
        _rebuildPending = false;
        _syncing = true;
        try
        {
            var marks = new NavigatorMarks(NodeStatuses.From(_doc.Process, ProcessValidator.Validate(_doc.Process)), SessionMarks.For(_doc).IsNew);
            var model = NavigatorTree.Build(_doc.Process, _doc.Title, marks);
            var used = new HashSet<string>(StringComparer.Ordinal);
            var desired = new List<(ItemsControl Parent, List<NavTreeItem> Children)>();
            var root = Materialize(model, used, desired);
            desired.Insert(0, (_tree, [root]));

            // Родители, у которых состав детей изменился, очищаются, затем заполняются заново —
            // переиспользованные элементы сохраняют раскрытие.
            var changed = desired.Where(d => !SameItems(d.Parent, d.Children)).ToList();
            foreach (var (parent, _) in changed) parent.Items.Clear();
            foreach (var (parent, children) in changed)
                foreach (var c in children)
                {
                    if (c.Parent is ItemsControl old && !ReferenceEquals(old, parent)) old.Items.Remove(c);
                    parent.Items.Add(c);
                }

            foreach (var key in _items.Keys.Where(k => !used.Contains(k)).ToList()) _items.Remove(key);
            // Выбранный ресурс удалён (или отменено его добавление) — вернуться к корню.
            if (_doc.SelectedObject is Equipment or Worker or Tooling or MaterialRow
                && !_items.Values.Any(i => ReferenceEquals(i.Target, _doc.SelectedObject)))
                _doc.SelectedObject = _doc.Process;
            SyncSelection();
            UpdateButtons();
            ShowEmptyState(!_doc.Process.Operations().Any());
        }
        finally { _syncing = false; }
    }

    /// <summary>
    /// Пустой ТП: дерево по высоте узлов (не выше колонки — дальше прокрутка), под ним «Операций пока нет» и «+ Операция».
    /// Есть операции — дерево на всю высоту, пустое состояние скрыто.
    /// </summary>
    private void ShowEmptyState(bool show)
    {
        _empty.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        _treeHost.RowDefinitions[0].Height = show ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
        _treeHost.RowDefinitions[1].Height = show ? new GridLength(1, GridUnitType.Star) : GridLength.Auto;
    }

    private NavTreeItem Materialize(NavItem item, HashSet<string> used, List<(ItemsControl, List<NavTreeItem>)> desired)
    {
        used.Add(item.Key);
        if (_items.TryGetValue(item.Key, out var tvi)) tvi.Update(item);
        else
        {
            _items[item.Key] = tvi = new NavTreeItem(item);
            if (item.Kind == NavItemKind.Group && _expandedGroups.Contains(item.Key)) tvi.IsExpanded = true;
        }
        desired.Add((tvi, item.Children.Select(c => Materialize(c, used, desired)).ToList()));
        return tvi;
    }

    private static bool SameItems(ItemsControl parent, List<NavTreeItem> children)
    {
        if (parent.Items.Count != children.Count) return false;
        for (var i = 0; i < children.Count; i++)
            if (!ReferenceEquals(parent.Items[i], children[i])) return false;
        return true;
    }

    /// <summary>Выделить элемент выбранного объекта (раскрыв путь к нему).</summary>
    private void SyncSelection()
    {
        var target = _doc.SelectedObject;
        if (_tree.SelectedItem is NavTreeItem { Target: { } cur } && ReferenceEquals(cur, target)) return;
        var item = _items.Values.FirstOrDefault(i => ReferenceEquals(i.Target, target) && i.Kind is not (NavItemKind.Resources or NavItemKind.SourceData or NavItemKind.Group));
        if (item is null) return;
        for (var p = item.Parent as NavTreeItem; p is not null; p = p.Parent as NavTreeItem) p.IsExpanded = true;
        item.IsSelected = true;
        item.BringIntoView();
    }

    private void OnTreeSelectionChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (_syncing) return;
        if (e.NewValue is NavTreeItem { Target: { } target } item)
        {
            _doc.SelectedObject = target;
            if (item.Kind == NavItemKind.SourceData) ZiTech.App.Shell.EditorTabSelector.SelectInMainWindow("Исходные данные");
        }
        UpdateButtons();
    }

    private void OnDocPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(DocumentViewModel.SelectedObject) || _rebuildPending) return;
        _syncing = true;
        try { SyncSelection(); }
        finally { _syncing = false; }
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var a = Actions;
        _addButton.IsEnabled = !_doc.IsReadOnly;
        _upButton.IsEnabled = a.SelectedResource is not null ? a.CanMoveResource(-1) : a.CanMove(-1);
        _downButton.IsEnabled = a.SelectedResource is not null ? a.CanMoveResource(+1) : a.CanMove(+1);
        _deleteButton.IsEnabled = a.SelectedResource is not null ? a.CanDeleteResource : a.CanDelete;
    }

    private static void SetExpanded(ItemCollection items, bool expanded)
    {
        foreach (var o in items)
            if (o is TreeViewItem t)
            {
                if (t is NavTreeItem { Kind: NavItemKind.Root }) t.IsExpanded = true;
                else t.IsExpanded = expanded;
                SetExpanded(t.Items, expanded);
            }
    }

    // ── Меню ──

    private void OpenAddMenu()
    {
        var menu = new ContextMenu { PlacementTarget = _addButton, Placement = PlacementMode.Bottom };
        foreach (var m in AddItems()) menu.Items.Add(m);
        menu.IsOpen = true;
    }

    /// <summary>Пункты «Добавить» по типу выбранного узла (как в Timeline §3.3); меню кнопки «+» и подменю «Добавить».</summary>
    internal IEnumerable<MenuItem> AddItems()
    {
        var a = Actions;
        IEnumerable<(NodeKind, string)> kinds = a.Selected switch
        {
            null => [(NodeKind.Operation, "Операцию"), (NodeKind.Instruction, "Технологическую инструкцию"), (NodeKind.Comment, "Комментарий")],
            Operation => [(NodeKind.Operation, "Операцию"), (NodeKind.Step, "Переход"), (NodeKind.Comment, "Комментарий")],
            Step => [(NodeKind.Step, "Переход"), (NodeKind.Comment, "Комментарий")],
            _ => [(NodeKind.Operation, "Операцию"), (NodeKind.Comment, "Комментарий")],
        };
        // Операции, которые обычно идут после текущей, — первыми, с пометкой «обычно после …».
        if (a.Selected is Operation current)
            foreach (var hint in a.SuggestedAfter())
            {
                var h = hint;
                yield return Hinted(Item($"{h.Name} — обычно после «{current.Name}»", SymbolRegular.Lightbulb24, null, a.CanAdd(NodeKind.Operation), () => Actions.AddSuggested(h)),
                    "tree.add.suggested");
            }
        foreach (var (kind, title) in kinds)
            yield return Hinted(Item(title, IconOf(kind), null, a.CanAdd(kind), () => Actions.Add(kind)), AddHintKey(kind));
    }

    /// <summary>Ключ подсказки пункта «Добавить …» (меню «+» и подменю «Добавить» дерева).</summary>
    private static string AddHintKey(NodeKind k) => k switch
    {
        NodeKind.Operation => "tree.add.operation",
        NodeKind.Step => "tree.add.step",
        NodeKind.Instruction => "tree.add.instruction",
        _ => "tree.add.comment",
    };

    private static MenuItem Hinted(MenuItem item, string key)
    {
        Hint.SetKey(item, key);
        return item;
    }

    private static SymbolRegular IconOf(NodeKind k) => k switch
    {
        NodeKind.Operation => SymbolRegular.Wrench24,
        NodeKind.Step => SymbolRegular.TextBulletListLtr24,
        NodeKind.Instruction => SymbolRegular.BookInformation24,
        _ => SymbolRegular.Comment24,
    };

    private void OnRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (ItemAt(e.OriginalSource) is { } item)
        {
            item.Focus();
            item.IsSelected = true;
        }
    }

    /// <summary>Контекстное меню по типу узла (Timeline §3.4).</summary>
    private void OnContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        var menu = _tree.ContextMenu!;
        menu.Items.Clear();
        var a = Actions;
        if (_tree.SelectedItem is NavTreeItem { Kind: NavItemKind.Group or NavItemKind.SourceData })
        {
            e.Handled = true;
            return;
        }
        if (a.SelectedResource is not null)
        {
            menu.Items.Add(Item("К владельцу", SymbolRegular.ArrowCircleUpLeft24, null, true, () => Actions.SelectOwner()));
            menu.Items.Add(Item("Переместить выше", SymbolRegular.ArrowUp24, null, a.CanMoveResource(-1), () => Actions.MoveResource(-1)));
            menu.Items.Add(Item("Переместить ниже", SymbolRegular.ArrowDown24, null, a.CanMoveResource(+1), () => Actions.MoveResource(+1)));
            menu.Items.Add(new Separator());
            menu.Items.Add(Item("Удалить", SymbolRegular.Delete24, "Del", a.CanDeleteResource, () => Actions.DeleteResource()));
            return;
        }
        if (a.Selected is null or Operation or Step)
        {
            var add = new MenuItem { Header = "Добавить", Icon = new SymbolIcon { Symbol = SymbolRegular.Add24, FontSize = 16 } };
            foreach (var m in AddItems()) add.Items.Add(m);
            menu.Items.Add(add);
        }
        if (a.Selected is Operation) menu.Items.Add(Item("Вставить операцию выше", SymbolRegular.ArrowUp24, null, a.CanInsertAbove, () => Actions.InsertAbove()));
        if (a.Selected is Step) menu.Items.Add(Item("Вставить переход выше", SymbolRegular.ArrowUp24, null, a.CanInsertAbove, () => Actions.InsertAbove()));
        if (a.Selected is not null)
        {
            menu.Items.Add(Item("Переместить выше", SymbolRegular.ArrowUp24, "Ctrl+↑", a.CanMove(-1), () => Actions.Move(-1)));
            menu.Items.Add(Item("Переместить ниже", SymbolRegular.ArrowDown24, "Ctrl+↓", a.CanMove(+1), () => Actions.Move(+1)));
            menu.Items.Add(new Separator());
            menu.Items.Add(Item("Удалить", SymbolRegular.Delete24, "Ctrl+Del", a.CanDelete, () => Actions.Delete()));
            menu.Items.Add(Item("Копировать", SymbolRegular.Copy24, "Ctrl+C", a.CanCopy, () => Actions.Copy()));
            menu.Items.Add(Item("Вырезать", SymbolRegular.Cut24, "Ctrl+X", a.CanCut, () => Actions.Cut()));
        }
        menu.Items.Add(Item("Вставить", SymbolRegular.ClipboardPaste24, "Ctrl+V", a.CanPaste, () => Actions.Paste()));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Отменить", SymbolRegular.ArrowUndo24, "Ctrl+Z", !_doc.IsReadOnly && _doc.History.CanUndo, _doc.Undo));
    }

    private static MenuItem Item(string header, SymbolRegular icon, string? keys, bool enabled, Action click)
    {
        var m = new MenuItem
        {
            Header = header,
            Icon = new SymbolIcon { Symbol = icon, FontSize = 16 },
            InputGestureText = keys ?? "",
            IsEnabled = enabled,
        };
        m.Click += (_, _) => click();
        return m;
    }

    // ── Клавиши ──

    private void OnTreeKeyDown(object sender, KeyEventArgs e)
    {
        e.Handled = HandleKey(e.Key, Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
        if (e.Handled) _tree.Focus();
    }

    /// <summary>Клавиша дерева: true — обработана (в том числе погашена на узле-группе).</summary>
    internal bool HandleKey(Key key, bool ctrl)
    {
        var a = Actions;
        bool Run(Action act) { act(); return true; }
        return key switch
        {
            Key.Insert when !ctrl => Run(a.AddByContext),
            // Группа «Ресурсы» — не объект: Del, вырезать, копировать и перемещение не действуют на её операцию.
            Key.Delete when _tree.SelectedItem is NavTreeItem { Kind: NavItemKind.Group } => true,
            Key.C or Key.X or Key.Up or Key.Down when ctrl && _tree.SelectedItem is NavTreeItem { Kind: NavItemKind.Group } => true,
            Key.Delete when a.SelectedResource is not null => Run(a.DeleteResource),
            Key.Delete => Run(a.Delete),
            Key.C when ctrl => Run(a.Copy),
            Key.X when ctrl => Run(a.Cut),
            Key.V when ctrl => Run(a.Paste),
            Key.Up when ctrl => Run(() => a.Move(-1)),
            Key.Down when ctrl => Run(() => a.Move(+1)),
            Key.Multiply when _tree.SelectedItem is TreeViewItem t => Run(() => { t.IsExpanded = true; SetExpanded(t.Items, true); }),
            _ => false,
        };
    }

    // ── Перетаскивание ──

    private static NavTreeItem? ItemAt(object? source)
    {
        for (var d = source as DependencyObject; d is not null; d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
            if (d is NavTreeItem item) return item;
        return null;
    }

    private void OnTreeMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dragItem is not { Target: ProcessNode node } 
            || _dragItem.Kind is NavItemKind.Group or NavItemKind.Resources or NavItemKind.Equipment or NavItemKind.Worker or NavItemKind.Tooling or NavItemKind.Material or NavItemKind.SourceData || _doc.IsReadOnly)
            return;
        var pos = e.GetPosition(_tree);
        if (Math.Abs(pos.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(pos.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;
        _dragItem = null;
        DragDrop.DoDragDrop(_tree, new DataObject(DragFormat, node.Id.ToString()), DragDropEffects.Move | DragDropEffects.Copy);
    }

    private (Guid NodeId, Guid? TargetId)? DropInfo(DragEventArgs e)
    {
        if (e.Data.GetData(DragFormat) is not string s || !Guid.TryParse(s, out var id)) return null;
        if (ItemAt(e.OriginalSource) is not { } target) return null;
        return target.Target switch
        {
            TechProcess => (id, null),
            ProcessNode n when target.Kind is not (NavItemKind.Resources or NavItemKind.Equipment or NavItemKind.Worker or NavItemKind.Tooling or NavItemKind.Material) => (id, n.Id),
            _ => null,
        };
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        var copy = e.KeyStates.HasFlag(DragDropKeyStates.ControlKey);
        e.Effects = DropInfo(e) is { } d && Actions.CanDrop(d.NodeId, d.TargetId)
            ? (copy ? DragDropEffects.Copy : DragDropEffects.Move)
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (DropInfo(e) is { } d)
            Actions.Drop(d.NodeId, d.TargetId, e.KeyStates.HasFlag(DragDropKeyStates.ControlKey));
        e.Handled = true;
    }

    public void Dispose()
    {
        _doc.Changed -= OnDocChanged;
        _doc.PropertyChanged -= OnDocPropertyChanged;
    }
}
