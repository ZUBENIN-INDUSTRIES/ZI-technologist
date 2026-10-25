using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.App.UI.Effects;
using ZiTech.App.ViewModels;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;
using Button = System.Windows.Controls.Button;
using MenuItem = System.Windows.Controls.MenuItem;
using TextBlock = System.Windows.Controls.TextBlock;
using TreeView = System.Windows.Controls.TreeView;
using TreeViewItem = System.Windows.Controls.TreeViewItem;

namespace ZiTech.App.Views.Navigator;

/// <summary>Навигатор ТП модуля «Навигатор»: заменяет встроенное простое дерево.</summary>
public sealed class ProcessNavigatorProvider(NodeClipboard clipboard) : INavigatorProvider
{
    public FrameworkElement Create(DocumentViewModel document, IShell shell) => new ProcessNavigator(document, shell.Dialogs, clipboard);
}

/// <summary>Элемент дерева: помнит ключ, объект и вид, подпись обновляется на месте.</summary>
internal sealed class NavTreeItem : TreeViewItem
{
    private readonly TextBlock _label = new() { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly SymbolIcon _icon = new() { FontSize = 16, Margin = new Thickness(0, 0, 8, 0) };

    public NavTreeItem(NavItem item)
    {
        Key = item.Key;
        // Неявный стиль WPF-UI задан для TreeViewItem, а не для наследника — подключить явно.
        SetResourceReference(StyleProperty, typeof(TreeViewItem));
        var header = new StackPanel { Orientation = Orientation.Horizontal };
        header.Children.Add(_icon);
        header.Children.Add(_label);
        Header = header;
        IsExpanded = item.ExpandedByDefault;
        Update(item);
    }

    public string Key { get; }
    public object? Target { get; private set; }
    public NavItemKind Kind { get; private set; }

    public void Update(NavItem item)
    {
        Target = item.Target;
        Kind = item.Kind;
        if (!Equals(_label.Text, item.Label)) _label.Text = item.Label;
        ToolTip = item.Label.Length > 40 ? item.Label : null;
        var (symbol, brushKey) = Icon(item.Kind);
        _icon.Symbol = symbol;
        _icon.SetResourceReference(SymbolIcon.ForegroundProperty, brushKey);
        _label.FontWeight = item.Kind is NavItemKind.Root or NavItemKind.Group ? FontWeights.SemiBold : FontWeights.Normal;
    }

    /// <summary>Иконка по типу узла и ключ ресурса её цвета (<c>Zs.*</c>, меняется с темой).</summary>
    public static (SymbolRegular Symbol, string BrushKey) Icon(NavItemKind kind) => kind switch
    {
        NavItemKind.Root => (SymbolRegular.DocumentBulletList24, "Zs.Text"),
        NavItemKind.Instruction => (SymbolRegular.BookInformation24, "Zs.Warning"),
        NavItemKind.Operation => (SymbolRegular.Wrench24, "Zs.Error"),
        NavItemKind.Step => (SymbolRegular.TextBulletListLtr24, "Zs.Accent"),
        NavItemKind.Comment => (SymbolRegular.Comment24, "Zs.TextSecondary"),
        NavItemKind.Resources => (SymbolRegular.Toolbox24, "Zs.TextSecondary"),
        NavItemKind.Equipment => (SymbolRegular.BuildingFactory24, "Zs.Success"),
        NavItemKind.Worker => (SymbolRegular.Person24, "Zs.Success"),
        NavItemKind.Tooling => (SymbolRegular.Ruler24, "Zs.Success"),
        _ => (SymbolRegular.Folder24, "Zs.TextSecondary"),
    };
}

/// <summary>
/// Навигатор ТП: переключатель вида («Структура / По оборудованию / По инструменту»), панель кнопок по типу узла,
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
    private readonly ComboBox _mode = new();
    private readonly Dictionary<string, NavTreeItem> _items = new(StringComparer.Ordinal);
    private readonly Button _addButton, _upButton, _downButton, _deleteButton;
    private bool _rebuildPending, _syncing;
    private Point _dragStart;
    private NavTreeItem? _dragItem;

    public ProcessNavigator(DocumentViewModel doc, IDialogService dialogs, NodeClipboard clipboard)
    {
        _doc = doc;
        _dialogs = dialogs;
        _clipboard = clipboard;

        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        // ── Вид ──
        foreach (var title in new[] { "Структура", "По оборудованию", "По инструменту" }) _mode.Items.Add(title);
        _mode.SelectedIndex = 0;
        _mode.Margin = new Thickness(2, 0, 2, 6);
        _mode.ToolTip = "Вид навигатора";
        _mode.SelectionChanged += (_, _) => RebuildNow();
        Children.Add(_mode);

        // ── Панель кнопок ──
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        SetRow(bar, 1);
        _addButton = ToolButton(SymbolRegular.Add24, "Добавить ▾ (Ins — операция/переход по месту)", OpenAddMenu);
        _upButton = ToolButton(SymbolRegular.ArrowUp24, "Переместить выше (Ctrl+↑)", () => Actions.Move(-1));
        _downButton = ToolButton(SymbolRegular.ArrowDown24, "Переместить ниже (Ctrl+↓)", () => Actions.Move(+1));
        _deleteButton = ToolButton(SymbolRegular.Delete24, "Удалить (Ctrl+Del)", () => Actions.Delete());
        var expand = ToolButton(SymbolRegular.ChevronDoubleDown20, "Развернуть всё (цифровая «*» — поддерево)", () => SetExpanded(_tree.Items, true));
        var collapse = ToolButton(SymbolRegular.ChevronDoubleUp20, "Свернуть всё", () => SetExpanded(_tree.Items, false));
        foreach (var b in new[] { _addButton, _upButton, _downButton, _deleteButton, expand, collapse }) bar.Children.Add(b);
        Children.Add(bar);

        // ── Дерево ──
        _tree.SetResourceReference(Control.BackgroundProperty, "Zs.Panel");
        _tree.BorderThickness = new Thickness(0);
        _tree.AllowDrop = true;
        SetRow(_tree, 2);
        Children.Add(_tree);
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

    private ProcessActions Actions => new(_doc, _dialogs, _clipboard);

    private NavigatorMode Mode => (NavigatorMode)Math.Max(0, _mode.SelectedIndex);

    private static Button ToolButton(SymbolRegular icon, string tip, Action click)
    {
        var b = new Button
        {
            Style = (Style)Application.Current.FindResource("ZsIconButton"),
            Content = new SymbolIcon { Symbol = icon, FontSize = 16 },
            ToolTip = tip,
            Width = 28,
            Height = 28,
            Margin = new Thickness(0, 0, 2, 0),
        };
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
            var model = NavigatorTree.Build(_doc.Process, _doc.Title, Mode);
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
            SyncSelection();
            UpdateButtons();
        }
        finally { _syncing = false; }
    }

    private NavTreeItem Materialize(NavItem item, HashSet<string> used, List<(ItemsControl, List<NavTreeItem>)> desired)
    {
        used.Add(item.Key);
        if (_items.TryGetValue(item.Key, out var tvi)) tvi.Update(item);
        else _items[item.Key] = tvi = new NavTreeItem(item);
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
        var item = _items.Values.FirstOrDefault(i => ReferenceEquals(i.Target, target) && i.Kind is not (NavItemKind.Resources or NavItemKind.Equipment or NavItemKind.Worker or NavItemKind.Tooling));
        if (item is null) return;
        for (var p = item.Parent as NavTreeItem; p is not null; p = p.Parent as NavTreeItem) p.IsExpanded = true;
        item.IsSelected = true;
        item.BringIntoView();
    }

    private void OnTreeSelectionChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (_syncing) return;
        if (e.NewValue is NavTreeItem { Target: { } target }) _doc.SelectedObject = target;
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
        _upButton.IsEnabled = a.CanMove(-1);
        _downButton.IsEnabled = a.CanMove(+1);
        _deleteButton.IsEnabled = a.CanDelete;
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

    /// <summary>Пункты «Добавить» по типу выбранного узла (как в Timeline §3.3).</summary>
    private IEnumerable<MenuItem> AddItems()
    {
        var a = Actions;
        IEnumerable<(NodeKind, string)> kinds = a.Selected switch
        {
            null => [(NodeKind.Operation, "Операцию"), (NodeKind.Instruction, "Технологическую инструкцию"), (NodeKind.Comment, "Комментарий")],
            Operation => [(NodeKind.Operation, "Операцию"), (NodeKind.Step, "Переход"), (NodeKind.Comment, "Комментарий")],
            Step => [(NodeKind.Step, "Переход"), (NodeKind.Comment, "Комментарий")],
            _ => [(NodeKind.Operation, "Операцию"), (NodeKind.Comment, "Комментарий")],
        };
        foreach (var (kind, title) in kinds)
            yield return Item(title, IconOf(kind), null, a.CanAdd(kind), () => Actions.Add(kind));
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
        if (_tree.SelectedItem is NavTreeItem { Kind: NavItemKind.Group })
        {
            e.Handled = true;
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
        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var a = Actions;
        bool Run(Action act) { act(); return true; }
        e.Handled = e.Key switch
        {
            Key.Insert when !ctrl => Run(a.AddByContext),
            Key.Delete => Run(a.Delete),
            Key.C when ctrl => Run(a.Copy),
            Key.X when ctrl => Run(a.Cut),
            Key.V when ctrl => Run(a.Paste),
            Key.Up when ctrl => Run(() => a.Move(-1)),
            Key.Down when ctrl => Run(() => a.Move(+1)),
            Key.Multiply when _tree.SelectedItem is TreeViewItem t => Run(() => { t.IsExpanded = true; SetExpanded(t.Items, true); }),
            _ => false,
        };
        if (e.Handled) _tree.Focus();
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
        if (e.LeftButton != MouseButtonState.Pressed || _dragItem is not { Target: ProcessNode node } || Mode != NavigatorMode.Structure
            || _dragItem.Kind is NavItemKind.Resources or NavItemKind.Equipment or NavItemKind.Worker or NavItemKind.Tooling || _doc.IsReadOnly)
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
            ProcessNode n when target.Kind is not (NavItemKind.Resources or NavItemKind.Equipment or NavItemKind.Worker or NavItemKind.Tooling) => (id, n.Id),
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
