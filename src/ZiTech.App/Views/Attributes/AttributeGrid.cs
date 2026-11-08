using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Wpf.Ui.Controls;
using ZiTech.App.UI.Autocomplete;
using ZiTech.App.UI.Controls;
using ZiTech.App.UI.Effects;
using ZiTech.App.UI.Hints;
using ZiTech.Catalogs;
using Button = System.Windows.Controls.Button;
using MenuItem = System.Windows.Controls.MenuItem;
using TextBlock = System.Windows.Controls.TextBlock;
using TextBox = System.Windows.Controls.TextBox;

namespace ZiTech.App.Views.Attributes;

/// <summary>
/// Карточка из разделов «подпись — поле» (или раздел-таблица), сверху поиск атрибута и «Заполнить из справочника»,
/// разделы тянутся на всю ширину вкладки; при ширине
/// ≥ <see cref="WideWidth"/> — две колонки разделов. Заполненный раздел (<see cref="AttributeGroup.IsComplete"/>) на узкой
/// карточке свёрнут в строку-сводку; клик по заголовку сворачивает и раскрывает, фокус в поле свёрнутого раздела раскрывает его.
/// Поле — стиль <c>ZsInput</c>, кнопка справочника — внутри поля справа. Значение пишется по потере фокуса или Enter;
/// Esc возвращает прежнее. Цвета — только ресурсы темы.
/// </summary>
public sealed class AttributeGrid : Control
{
    /// <summary>Ширина области разделов, с которой они встают в две колонки.</summary>
    public const double WideWidth = 1000;

    private const double LabelWidth = 200;

    private Border? _root;
    private Grid? _columns;
    private StackPanel? _col0, _col1;
    private ScrollViewer? _scroll;
    private Wpf.Ui.Controls.TextBox? _search;
    private Button? _fill;
    private IReadOnlyList<AttributeGroup> _data = [];
    private readonly List<RowView> _rows = [];
    private readonly List<CardView> _cards = [];
    private readonly Dictionary<string, bool> _folded = [];
    private bool _wide;
    private bool _refreshing;
    private bool _canFill;
    private string _pendingSearch = "";

    public AttributeGrid()
    {
        Focusable = false;
        var root = new FrameworkElementFactory(typeof(Border), "PART_Root");
        Template = new ControlTemplate(typeof(AttributeGrid)) { VisualTree = root };
    }

    public static readonly DependencyProperty IsReadOnlyProperty =
        DependencyProperty.Register(nameof(IsReadOnly), typeof(bool), typeof(AttributeGrid),
            new PropertyMetadata(false, (d, _) => ((AttributeGrid)d).Refresh()));

    public bool IsReadOnly { get => (bool)GetValue(IsReadOnlyProperty); set => SetValue(IsReadOnlyProperty, value); }

    /// <summary>Нужно показать окно справочника для строки (кнопка строки или F2).</summary>
    public event EventHandler<AttributeRow>? CatalogRequested;

    /// <summary>Нажата «Заполнить из справочника».</summary>
    public event EventHandler? FillRequested;

    /// <summary>Строка принята моделью (или отвергнута и возвращена) — владелец может перечитать остальное.</summary>
    public event EventHandler<AttributeRow>? RowCommitted;

    public IReadOnlyList<AttributeGroup> Groups => _data;

    /// <summary>Документ и объект вкладки — для автодополнения полей (строка ресурса берёт свой объект из <see cref="AttributeRow.Target"/>).</summary>
    public ZiTech.App.ViewModels.DocumentViewModel? Document { get; init; }
    public object? Target { get; init; }

    /// <summary>Показывать ли кнопку «Заполнить из справочника».</summary>
    public bool CanFill
    {
        get => _canFill;
        set { _canFill = value; if (_fill is not null) _fill.Visibility = value ? Visibility.Visible : Visibility.Collapsed; }
    }

    public string SearchText
    {
        get => _search?.Text ?? _pendingSearch;
        set { _pendingSearch = value; if (_search is not null) _search.Text = value; else ApplyFilter(); }
    }

    /// <summary>Кнопка «Заполнить из справочника» (после применения шаблона).</summary>
    public Button? FillButton => _fill;

    /// <summary>Кнопка справочника строки с этим ключом (первая).</summary>
    public Button? CatalogButton(string key) => _rows.FirstOrDefault(r => r.Row.Key == key && r.Pick is not null)?.Pick;

    /// <summary>Поле ввода строки с этим ключом (первое); у строки-списка — null (см. <see cref="Choice"/>).</summary>
    public TextBox? Editor(string key) => _rows.FirstOrDefault(r => r.Row.Key == key && r.Box is not null)?.Box;

    /// <summary>Выпадающий список строки с этим ключом (первый): строка с <see cref="AttributeRow.Choices"/> или значок вида в таблице.</summary>
    public ComboBox? Choice(string key) => _rows.FirstOrDefault(r => r.Row.Key == key && r.Combo is not null)?.Combo;

    /// <summary>Расшифровка выбранного пункта для подсказки закрытого списка («РИ — Режущий инструмент»); не выбран — null.</summary>
    public static string? ChoiceToolTip(ComboBox combo) =>
        combo.SelectedItem is ComboBoxItem { Content: string label, ToolTip: string title } ? $"{label} — {title}" : null;

    /// <summary>Текстовые поля ввода по порядку строк.</summary>
    public IReadOnlyList<TextBox> Editors => _rows.Select(r => r.Box).OfType<TextBox>().ToList();

    /// <summary>Колонок разделов сейчас: 2 при ширине ≥ <see cref="WideWidth"/>, иначе 1.</summary>
    public int ColumnCount => _wide ? 2 : 1;

    /// <summary>Раздел свёрнут в строку-сводку.</summary>
    public bool IsCollapsed(AttributeGroup group) => CardOf(group) is { } c && c.Collapsed;

    /// <summary>Свернуть или раскрыть раздел (как клик по заголовку).</summary>
    public void Toggle(AttributeGroup group)
    {
        if (CardOf(group) is { } c) SetCollapsed(c, !c.Collapsed, remember: true);
    }

    private CardView? CardOf(AttributeGroup group) => _cards.FirstOrDefault(c => ReferenceEquals(c.Group, group)) ?? _cards.FirstOrDefault(c => c.Group == group);

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _root = GetTemplateChild("PART_Root") as Border;
        if (_root is null) return;
        _root.Child = BuildFrame();
        Rebuild();
    }

    /// <summary>Заменить содержимое (структура атрибутов изменилась).</summary>
    public void SetGroups(IReadOnlyList<AttributeGroup> groups)
    {
        _data = groups;
        if (_col0 is not null) Rebuild();
    }

    /// <summary>
    /// Те же разделы с новыми сводками и признаком заполненности (структура не менялась): обновить заголовки,
    /// не трогая поля.
    /// </summary>
    public void UpdateGroups(IReadOnlyList<AttributeGroup> groups)
    {
        if (groups.Count != _data.Count) { SetGroups(groups); return; }
        _data = groups;
        for (var i = 0; i < _cards.Count && i < groups.Count; i++)
        {
            _cards[i].Group = groups[i];
            UpdateRequired(_cards[i], groups[i]);
            UpdateHeader(_cards[i]);
        }
    }

    /// <summary>Обновить «обязательно» построенных полей по новым строкам раздела (строки с одним ключом — по порядку).</summary>
    private static void UpdateRequired(CardView card, AttributeGroup group)
    {
        var fresh = new Dictionary<string, Queue<AttributeRow>>();
        foreach (var r in group.Rows)
        {
            if (!fresh.TryGetValue(r.Key, out var q)) fresh[r.Key] = q = new Queue<AttributeRow>();
            q.Enqueue(r);
        }
        foreach (var view in card.Rows)
        {
            if (!fresh.TryGetValue(view.Row.Key, out var q) || q.Count == 0) continue;
            var row = q.Dequeue();
            view.Row = row;
            Required.SetIsRequired(view.Input, row.Required);
        }
    }

    /// <summary>Перечитать значения из модели, не трогая поле, где идёт ввод.</summary>
    public void Refresh()
    {
        var was = _refreshing;
        _refreshing = true;
        try
        {
            foreach (var r in _rows)
            {
                var value = r.Row.Get() ?? "";
                if (r.Combo is { } combo)
                {
                    var item = combo.Items.OfType<ComboBoxItem>().FirstOrDefault(i => i.Tag as string == value);
                    if (!ReferenceEquals(combo.SelectedItem, item)) combo.SelectedItem = item;
                    combo.IsEnabled = !IsReadOnly && r.Row.Set is not null;
                    UpdateChoiceTip(combo);
                    continue;
                }
                var box = r.Box!;
                if (!box.IsKeyboardFocused && box.Text != value) box.Text = value;
                box.IsReadOnly = IsReadOnly || r.Row.Set is null;
            }
        }
        finally { _refreshing = was; }
    }

    // ── Каркас ──

    private FrameworkElement BuildFrame()
    {
        var dock = new DockPanel { LastChildFill = true };

        var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 12), LastChildFill = false };
        DockPanel.SetDock(bar, Dock.Top);
        _search = new Wpf.Ui.Controls.TextBox { PlaceholderText = "Найти атрибут", Text = _pendingSearch, Width = 280 };
        Hint.SetKey(_search, "attributes.search");
        AutomationProperties.SetName(_search, "Найти атрибут");
        _search.TextChanged += (_, _) => ApplyFilter();
        bar.Children.Add(_search);
        _fill = new Button
        {
            Content = "Заполнить из справочника",
            Margin = new Thickness(8, 0, 0, 0),
            Padding = new Thickness(12, 5, 12, 5),
            Visibility = _canFill ? Visibility.Visible : Visibility.Collapsed,
        };
        Hint.SetKey(_fill, "attributes.fill");
        AutomationProperties.SetName(_fill, "Заполнить из справочника");
        _fill.Click += (_, _) => { if (!IsReadOnly) FillRequested?.Invoke(this, EventArgs.Empty); };
        bar.Children.Add(_fill);
        dock.Children.Add(bar);

        _col0 = new StackPanel();
        _col1 = new StackPanel();
        // Справа — место под полосу прокрутки (она поверх содержимого и не должна закрывать рамку раздела).
        _columns = new Grid { Margin = new Thickness(0, 0, 12, 0) };
        _columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0) });
        _columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0) });
        Grid.SetColumn(_col1, 2);
        _columns.Children.Add(_col0);
        _columns.Children.Add(_col1);
        _scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _columns, Focusable = false };
        _scroll.SizeChanged += (_, _) => UpdateMode();
        dock.Children.Add(_scroll);
        return dock;
    }

    private void Rebuild()
    {
        if (_col0 is null || _col1 is null) return;
        // Поле, где стоял курсор: после пересборки (ресурс создан из заготовки) курсор вернётся в то же поле.
        var focused = _rows.FirstOrDefault(r => r.Input.IsKeyboardFocusWithin);
        (int Card, string Key)? focusKey = focused is null ? null : (_cards.FindIndex(c => c.Rows.Contains(focused)), focused.Row.Key);

        _col0.Children.Clear();
        _col1.Children.Clear();
        _rows.Clear();
        _cards.Clear();
        foreach (var group in _data)
        {
            var card = BuildCard(group);
            _cards.Add(card);
            _rows.AddRange(card.Rows);
        }
        _wide = (_scroll?.ActualWidth ?? 0) >= WideWidth;
        Arrange();
        Refresh();
        ApplyFilter();

        if (focusKey is { } f && f.Card >= 0 && f.Card < _cards.Count && _cards[f.Card].Rows.FirstOrDefault(r => r.Row.Key == f.Key) is { } again)
            Dispatcher.BeginInvoke(() =>
            {
                if (!again.Input.IsLoaded) return;
                again.Input.Focus();
                if (again.Box is { } box) box.CaretIndex = box.Text.Length;
            }, System.Windows.Threading.DispatcherPriority.Input);
    }

    private void UpdateMode()
    {
        var wide = (_scroll?.ActualWidth ?? 0) >= WideWidth;
        if (wide == _wide) return;
        _wide = wide;
        Arrange();
    }

    /// <summary>Разложить разделы по колонкам (по очереди в более короткую) и выставить свёрнутость по умолчанию.</summary>
    private void Arrange()
    {
        if (_col0 is null || _col1 is null || _columns is null) return;
        _col0.Children.Clear();
        _col1.Children.Clear();
        _columns.ColumnDefinitions[1].Width = new GridLength(_wide ? 16 : 0);
        _columns.ColumnDefinitions[2].Width = _wide ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        _col1.Visibility = _wide ? Visibility.Visible : Visibility.Collapsed;
        double h0 = 0, h1 = 0;
        foreach (var c in _cards)
        {
            var weight = 2 + c.Group.Rows.Count;
            if (!_wide || h0 <= h1) { _col0.Children.Add(c.Card); h0 += weight; }
            else { _col1.Children.Add(c.Card); h1 += weight; }
            SetCollapsed(c, _folded.TryGetValue(FoldKey(c.Group), out var f) ? f : c.Group.IsComplete && !_wide, remember: false);
        }
    }

    private static string FoldKey(AttributeGroup g) => g.Key + "|" + g.Title;

    private void SetCollapsed(CardView c, bool collapsed, bool remember)
    {
        if (remember) _folded[FoldKey(c.Group)] = collapsed;
        if (collapsed && c.Body.IsKeyboardFocusWithin) c.Header.Focus();
        c.Collapsed = collapsed;
        var shown = !collapsed || SearchActive;
        if (shown) c.Body.ClearValue(MaxHeightProperty);
        else c.Body.MaxHeight = 0;
        c.HeaderBox.BorderThickness = new Thickness(0, 0, 0, shown ? 1 : 0);
        SetRadius(c.Header, HeaderRadius(shown));
        c.Chevron.RenderTransform = new RotateTransform(shown ? 90 : 0);
        UpdateHeader(c);
    }

    private void UpdateHeader(CardView c)
    {
        c.Status.Visibility = c.Group.IsComplete ? Visibility.Visible : Visibility.Collapsed;
        c.Summary.Text = c.Collapsed && !SearchActive ? c.Group.Summary ?? "" : "";
        AutomationProperties.SetName(c.Header, c.Group.Title + (c.Collapsed ? " — свёрнут" : ""));
    }

    private bool SearchActive => CatalogText.Normalize(_search?.Text ?? _pendingSearch).Length > 0;

    // ── Раздел ──

    private CardView BuildCard(AttributeGroup group)
    {
        CardView? self = null;
        var chevron = new SymbolIcon { Symbol = SymbolRegular.ChevronRight16, FontSize = 14, RenderTransformOrigin = new Point(0.5, 0.5), Margin = new Thickness(0, 0, 8, 0) }
            .Themed(Control.ForegroundProperty, "Zs.Muted");
        var status = new SymbolIcon { Symbol = SymbolRegular.CheckmarkCircle16, FontSize = 16, Margin = new Thickness(0, 0, 8, 0) }
            .Themed(Control.ForegroundProperty, "Zs.Success");
        var title = new TextBlock { Text = group.Title, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center }
            .Themed(TextBlock.ForegroundProperty, "Zs.Text");
        var summary = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) }
            .Themed(TextBlock.ForegroundProperty, "Zs.Muted");
        var line = new DockPanel { LastChildFill = true };
        foreach (var e in new FrameworkElement[] { chevron, status, title })
        {
            e.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(e, Dock.Left);
            line.Children.Add(e);
        }
        line.Children.Add(summary);

        var header = FlatButton(line, "Zs.RaisedHover", HeaderRadius(shown: true));
        // Подсветка — на всю строку заголовка: неявный стиль кнопки WPF-UI прижимает её влево по ширине текста.
        header.HorizontalAlignment = HorizontalAlignment.Stretch;
        header.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        header.Padding = new Thickness(12, 0, 12, 0);
        header.MinHeight = 40;
        Hint.SetKey(header, "attributes.section");
        // Раздел ресурса (оснастка перехода): двойной щелчок по заголовку открывает карточку ресурса, одиночный — сворачивает.
        header.MouseDoubleClick += (_, e) =>
        {
            if (self?.Group.Resource is not { } resource || Document is not { } doc) return;
            e.Handled = true;
            ResourceNavigator.OpenCard(doc, resource, this);
        };
        var headerBox = new Border { Child = header }.Themed(Border.BorderBrushProperty, "Zs.Border");

        var views = new List<RowView>();
        var content = new StackPanel { Margin = new Thickness(16, 12, 16, 16) };
        content.Children.Add(group.Table is { } table ? BuildTable(table, views) : BuildRows(group.Rows, views));
        if (group.Actions.Count > 0)
        {
            var actions = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            // Меню кнопки — из текущих данных раздела («Из ТП» меняется без пересборки карточки).
            foreach (var a in group.Actions)
                actions.Children.Add(ActionButton(a, () => self?.Group.Actions.FirstOrDefault(x => x.Key == a.Key) ?? a));
            content.Children.Add(actions);
        }
        var body = new Border { Child = content, ClipToBounds = true };

        var stack = new StackPanel();
        stack.Children.Add(headerBox);
        stack.Children.Add(body);
        // Раздел — карточка ZsPanel на фоне редактора: отделена фоном, без контура; радиус — Zs.RadiusCard.
        var card = new Border { Child = stack, Margin = new Thickness(0, 0, 0, 12) };
        card.SetResourceReference(StyleProperty, "ZsPanel");
        AutomationProperties.SetName(card, group.Title);

        var view = self = new CardView(group, card, header, headerBox, body, chevron, status, summary, views);
        header.Click += (_, _) => SetCollapsed(view, !view.Collapsed, remember: true);
        // Курсор пришёл в поле свёрнутого раздела (Tab, маршрут «Дальше») — раскрыть раздел.
        body.PreviewGotKeyboardFocus += (_, _) => { if (view.Collapsed) SetCollapsed(view, false, remember: true); };
        return view;
    }

    private FrameworkElement BuildRows(IReadOnlyList<AttributeRow> rows, List<RowView> views)
    {
        var grid = new Grid();
        // Подпись — до 200, на узком разделе уступает полю (2 : 3); поле забирает остальное.
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star), MaxWidth = LabelWidth, MinWidth = 96 });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var gap = new Thickness(0, i == 0 ? 0 : 8, 0, 0);
            var text = new TextBlock
            {
                Text = row.Label,
                ToolTip = row.Label,
                Margin = new Thickness(0, gap.Top, 12, 0),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            }.Themed(TextBlock.ForegroundProperty, "Zs.TextSecondary");
            Grid.SetRow(text, i);
            grid.Children.Add(text);

            var view = BuildField(row, compact: false);
            view.Field.Margin = gap;
            Grid.SetRow(view.Field, i);
            Grid.SetColumn(view.Field, 1);
            grid.Children.Add(view.Field);
            var cells = new List<FrameworkElement> { text, view.Field, view.Input };
            if (row.Unit is { Length: > 0 } u)
            {
                var unit = new TextBlock { Text = u, Margin = new Thickness(8, gap.Top, 0, 0), VerticalAlignment = VerticalAlignment.Center, MinWidth = 36 }
                    .Themed(TextBlock.ForegroundProperty, "Zs.Muted");
                Grid.SetRow(unit, i);
                Grid.SetColumn(unit, 2);
                grid.Children.Add(unit);
                cells.Add(unit);
            }
            view.Cells = cells;
            views.Add(view);
        }
        return grid;
    }

    /// <summary>Раздел-таблица: заголовки колонок — подписи ячеек первой строки; у строки — значок вида и «✕».</summary>
    private FrameworkElement BuildTable(IReadOnlyList<AttributeTableRow> table, List<RowView> views)
    {
        var grid = new Grid();
        var columns = table.Count == 0 ? 0 : table.Max(r => r.Cells.Count);
        // Значок вида: выпадающий список сокращений (с «СОЖ» и стрелкой) или, без списка, только код.
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(table.Any(r => r.Kind is not null) ? 84 : 44) });
        for (var c = 0; c < columns; c++)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = c == 0 ? new GridLength(2, GridUnitType.Star) : c == columns - 1 ? new GridLength(72) : new GridLength(1, GridUnitType.Star), MinWidth = c == 0 ? 120 : 0 });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });

        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var head = new Border { MinHeight = 28 }.Themed(Border.BackgroundProperty, "Zs.Raised");
        Grid.SetColumnSpan(head, columns + 2);
        grid.Children.Add(head);
        if (table.FirstOrDefault() is { } first)
            for (var c = 0; c < first.Cells.Count; c++)
            {
                var h = new TextBlock { Text = first.Cells[c].Label, Margin = new Thickness(8, 6, 8, 6), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }
                    .Themed(TextBlock.ForegroundProperty, "Zs.Muted");
                Grid.SetColumn(h, c + 1);
                grid.Children.Add(h);
            }

        for (var r = 0; r < table.Count; r++)
        {
            var line = table[r];
            var index = r + 1;
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var sep = new Border { BorderThickness = new Thickness(0, 1, 0, 0), IsHitTestVisible = false }.Themed(Border.BorderBrushProperty, "Zs.Border");
            Grid.SetRow(sep, index);
            Grid.SetColumnSpan(sep, columns + 2);
            grid.Children.Add(sep);

            var lineCells = new List<FrameworkElement> { sep };
            var lineViews = new List<RowView>();
            FrameworkElement kind;
            if (line.Kind is { } kindRow)
            {
                var kindView = BuildField(kindRow, compact: true);
                kindView.Field.Margin = new Thickness(4, 6, 0, 6);
                kind = kindView.Field;
                lineCells.Add(kindView.Input);
                lineViews.Add(kindView);
            }
            else
            {
                kind = new TextBlock { Text = line.KindGlyph, ToolTip = line.KindTitle, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold }
                    .Themed(TextBlock.ForegroundProperty, "Zs.TextSecondary");
                AutomationProperties.SetName(kind, line.KindTitle);
            }
            Grid.SetRow(kind, index);
            grid.Children.Add(kind);
            lineCells.Add(kind);
            for (var c = 0; c < line.Cells.Count; c++)
            {
                var view = BuildField(line.Cells[c], compact: true);
                view.Field.Margin = new Thickness(c == 0 ? 0 : 4, 6, 0, 6);
                Grid.SetRow(view.Field, index);
                Grid.SetColumn(view.Field, c + 1);
                grid.Children.Add(view.Field);
                lineCells.Add(view.Field);
                lineCells.Add(view.Input);
                lineViews.Add(view);
                // Двойной щелчок по строке — карточка этого оснащения (у заготовки открывать нечего).
                if (line.Resource is { } resource)
                    view.Input.MouseDoubleClick += (_, e) =>
                    {
                        if (Document is not { } doc) return;
                        e.Handled = true;
                        Commit(view);
                        ResourceNavigator.OpenCard(doc, resource, this);
                    };
            }
            if (line.Remove is { } remove)
            {
                var del = FlatButton(new SymbolIcon { Symbol = SymbolRegular.Dismiss16, FontSize = 14 }, "Zs.RaisedHover", new CornerRadius(6));
                del.Width = 28;
                del.Height = 28;
                del.Command = remove.Command;
                del.Themed(Control.ForegroundProperty, "Zs.TextSecondary");
                Hint.SetKey(del, remove.Key);
                AutomationProperties.SetName(del, remove.Label);
                del.ToolTip = remove.Label;
                Grid.SetRow(del, index);
                Grid.SetColumn(del, columns + 1);
                grid.Children.Add(del);
                lineCells.Add(del);
            }
            // Строка таблицы скрывается поиском целиком: все её поля делят одни ячейки.
            foreach (var v in lineViews)
            {
                v.Cells = lineCells;
                v.Line = lineViews;
                views.Add(v);
            }
        }
        return new Border { Child = grid, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), ClipToBounds = true }
            .Themed(Border.BorderBrushProperty, "Zs.Border");
    }

    /// <summary>Поле строки: TextBox стиля <c>ZsInput</c> и, если у строки есть справочник, кнопка 24×24 внутри поля справа.</summary>
    private RowView BuildField(AttributeRow row, bool compact)
    {
        if (row.Choices is { } choices) return BuildChoice(row, choices, compact);
        var multiline = row.Key.EndsWith(".note", StringComparison.Ordinal);
        var box = new TextBox
        {
            AcceptsReturn = multiline,
            TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
            MinWidth = 0,
        };
        if (multiline) box.MinHeight = 64;
        // Отступы стиля ZsInput (10,6) здесь ещё не применены (стиль приходит при загрузке) — берём их явно,
        // иначе поле с кнопкой справочника получало левый отступ 0 и текст прилипал к рамке.
        var pad = compact ? new Thickness(8, 4, 8, 4) : new Thickness(10, 6, 10, 6);
        if (compact) box.MinHeight = 28;
        if (row.HasCatalog) pad.Right = 34;
        if (compact || row.HasCatalog) box.Padding = pad;
        Required.SetIsRequired(box, row.Required);
        Hint.SetKey(box, row.Key);
        Autocomplete.SetScope(box, new AutocompleteScope(Document, row.Target ?? Target));
        Autocomplete.SetField(box, row.Key);
        AutomationProperties.SetName(box, row.Label);

        var field = new Grid();
        field.Children.Add(box);
        Button? pick = null;
        if (row.HasCatalog)
        {
            pick = FlatButton(new SymbolIcon { Symbol = SymbolRegular.BookDatabase24, FontSize = 16 }, "Zs.AccentSelection", new CornerRadius(6));
            pick.Width = 24;
            pick.Height = 24;
            pick.Focusable = false;
            pick.HorizontalAlignment = HorizontalAlignment.Right;
            pick.VerticalAlignment = VerticalAlignment.Center;
            pick.Margin = new Thickness(0, 0, 4, 0);
            pick.Themed(Control.ForegroundProperty, "Zs.Accent");
            Hint.SetKey(pick, "attributes.catalog");
            AutomationProperties.SetName(pick, "Выбрать из справочника (F2): " + row.Label);
            field.Children.Add(pick);
        }

        var view = new RowView(row, field, box, pick);
        box.LostKeyboardFocus += (_, _) => Commit(view);
        // Выбор из списка подсказок: связанные поля уже записаны моделью — перечитать, иначе зафиксировать значение.
        box.AddHandler(Autocomplete.AcceptedEvent, new RoutedEventHandler((_, e) =>
        {
            if (e is Autocomplete.AcceptedEventArgs { Applied: true }) { Refresh(); RowCommitted?.Invoke(this, row); }
            else Commit(view);
        }));
        // F2 в поле: справочник открывает сетка (окно выбора с командой «Заполнить»), у строки без справочника — само поле.
        box.AddHandler(Autocomplete.CatalogRequestedEvent, new RoutedEventHandler((_, e) =>
        {
            if (!row.HasCatalog) return;
            if (!IsReadOnly) { Commit(view); CatalogRequested?.Invoke(this, row); }
            e.Handled = true;
        }));
        box.PreviewKeyDown += (_, e) =>
        {
            switch (e.Key)
            {
                case Key.Enter when !multiline || Keyboard.Modifiers == ModifierKeys.Control:
                    Commit(view); e.Handled = true; break;
                case Key.Escape:
                    box.Text = row.Get() ?? ""; box.SelectAll(); e.Handled = true; break;
            }
        };
        if (pick is not null)
            pick.Click += (_, _) => { if (!IsReadOnly) { Commit(view); CatalogRequested?.Invoke(this, row); } };
        return view;
    }

    /// <summary>
    /// Строка-список: <c>ComboBox</c> в цветах поля и с <c>Hint.Key</c> строки; у пункта подсказка — расшифровка,
    /// у закрытого списка — расшифровка выбранного над текстом подсказки поля. Выбор пишется сразу, одной правкой.
    /// </summary>
    private RowView BuildChoice(AttributeRow row, IReadOnlyList<AttributeChoice> choices, bool compact)
    {
        // Вид — стиль ZsChoice (Effects.xaml); в плотной таблице — только высота и отступы.
        var combo = new ComboBox();
        combo.SetResourceReference(StyleProperty, "ZsChoice");
        if (compact)
        {
            combo.MinHeight = 28;
            combo.Padding = new Thickness(8, 2, 4, 2);
        }
        foreach (var c in choices)
        {
            var item = new ComboBoxItem { Content = c.Label, Tag = c.Value, ToolTip = c.ToolTip };
            ToolTipService.SetInitialShowDelay(item, Hint.DelayMs);
            combo.Items.Add(item);
        }
        AutomationProperties.SetName(combo, row.Label);
        Hint.SetKey(combo, row.Key);
        // Обработчик подсказки пересобирает её при открытии; этот идёт после и дописывает расшифровку выбранного.
        combo.ToolTipOpening += (_, _) => UpdateChoiceTip(combo);

        var field = new Grid();
        field.Children.Add(combo);
        var view = new RowView(row, field, combo, null);
        combo.SelectionChanged += (_, _) => CommitChoice(view);
        return view;
    }

    /// <summary>Подсказка закрытого списка: первой строкой «РИ — Режущий инструмент», ниже — текст подсказки поля.</summary>
    private static void UpdateChoiceTip(ComboBox combo)
    {
        if (combo.ToolTip is not ToolTip tip || ChoiceToolTip(combo) is not { } title) return;
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap }.Themed(TextBlock.ForegroundProperty, "Zs.Text"));
        if (Hint.Describe(combo) is { Body.Length: > 0 } hint)
            panel.Children.Add(new TextBlock { Text = hint.Body, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap }.Themed(TextBlock.ForegroundProperty, "Zs.TextSecondary"));
        tip.Content = panel;
    }

    private void CommitChoice(RowView view)
    {
        if (_refreshing || IsReadOnly || view.Row.Set is null || view.Combo?.SelectedItem is not ComboBoxItem { Tag: string value }) return;
        if (value != (view.Row.Get() ?? ""))
        {
            _refreshing = true;
            try { view.Row.Set(value); }
            finally { _refreshing = false; }
        }
        Refresh();
        RowCommitted?.Invoke(this, view.Row);
    }

    // ── Кнопки ──

    /// <summary>Плоская кнопка: прозрачная, при наведении — подложка <paramref name="hover"/>; не «пилюля».</summary>
    private static Button FlatButton(object content, string hover, CornerRadius radius)
    {
        var bd = new FrameworkElementFactory(typeof(Border), "Bd");
        bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        bd.SetBinding(Border.CornerRadiusProperty, new Binding { Path = new PropertyPath(RadiusProperty), RelativeSource = RelativeSource.TemplatedParent });
        bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(PaddingProperty));
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, new TemplateBindingExtension(HorizontalContentAlignmentProperty));
        cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        bd.AppendChild(cp);
        var template = new ControlTemplate(typeof(Button)) { VisualTree = bd };
        template.Triggers.Add(new Trigger { Property = IsMouseOverProperty, Value = true, Setters = { new Setter(Border.BackgroundProperty, new DynamicResourceExtension(hover), "Bd") } });
        template.Triggers.Add(new Trigger { Property = IsKeyboardFocusedProperty, Value = true, Setters = { new Setter(Border.BackgroundProperty, new DynamicResourceExtension(hover), "Bd") } });
        template.Triggers.Add(new Trigger { Property = IsEnabledProperty, Value = false, Setters = { new Setter(OpacityProperty, 0.45) } });
        var button = new Button
        {
            Template = template,
            Content = content,
            Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            FocusVisualStyle = null,
            Cursor = Cursors.Hand,
        };
        SetRadius(button, radius);
        return button;
    }

    /// <summary>Скругление подложки плоской кнопки (заголовок раздела меняет его при сворачивании).</summary>
    private static readonly DependencyProperty RadiusProperty =
        DependencyProperty.RegisterAttached("Radius", typeof(CornerRadius), typeof(AttributeGrid), new PropertyMetadata(new CornerRadius()));

    private static void SetRadius(DependencyObject d, CornerRadius value) => d.SetValue(RadiusProperty, value);

    /// <summary>
    /// Подложка заголовка раздела совпадает с карточкой: раскрытый — верхние углы карточки (ниже линия и поля),
    /// свёрнутый — заголовок и есть вся карточка, все четыре угла.
    /// </summary>
    private static CornerRadius HeaderRadius(bool shown) =>
        shown ? new CornerRadius(Theme.RadiusCard.TopLeft, Theme.RadiusCard.TopRight, 0, 0) : Theme.RadiusCard;

    /// <summary>Кнопка раздела «+ ещё станок»; с меню — «+ Добавить ▾».</summary>
    private Button ActionButton(GroupAction action, Func<GroupAction> current)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal };
        var removing = action.Key.EndsWith(".remove", StringComparison.Ordinal);
        line.Children.Add(new SymbolIcon { Symbol = removing ? SymbolRegular.Dismiss16 : SymbolRegular.Add16, FontSize = 14, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
        line.Children.Add(new TextBlock { Text = action.Label, VerticalAlignment = VerticalAlignment.Center });
        if (action.Menu is not null)
            line.Children.Add(new SymbolIcon { Symbol = SymbolRegular.ChevronDown16, FontSize = 12, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        var b = FlatButton(line, "Zs.AccentSelection", new CornerRadius(14));
        b.Padding = new Thickness(10, 0, 12, 0);
        b.Height = 28;
        b.Margin = new Thickness(0, 0, 8, 0);
        b.Themed(Control.ForegroundProperty, removing ? "Zs.TextSecondary" : "Zs.Accent");
        Hint.SetKey(b, action.Key);
        AutomationProperties.SetName(b, action.Label);
        if (action.Menu is not null)
        {
            b.Click += (_, _) =>
            {
                if (IsReadOnly || current().Menu is not { } menu) return;
                var cm = new ContextMenu { PlacementTarget = b, Placement = PlacementMode.Bottom };
                foreach (var item in menu) cm.Items.Add(MenuItemOf(item));
                b.ContextMenu = cm;
                cm.IsOpen = true;
            };
        }
        else b.Command = action.Command;
        return b;
    }

    internal static MenuItem MenuItemOf(GroupAction a)
    {
        var item = new MenuItem { Header = a.Label };
        Hint.SetKey(item, a.Key);
        if (a.Menu is { } children)
        {
            if (children.Count == 0) item.Items.Add(new MenuItem { Header = "В ТП пока нечего взять", IsEnabled = false });
            foreach (var c in children) item.Items.Add(MenuItemOf(c));
        }
        else item.Command = a.Command;
        return item;
    }

    // ── Ввод ──

    private void Commit(RowView view)
    {
        if (_refreshing || view.Row.Set is null || IsReadOnly || view.Box is not { } box) return;
        if (box.Text != (view.Row.Get() ?? ""))
        {
            _refreshing = true;
            try { view.Row.Set(box.Text); }
            finally { _refreshing = false; }
        }
        // Принятое значение могло измениться (обрезка, номер), отвергнутое — вернуться на место.
        box.Text = view.Row.Get() ?? "";
        Refresh();
        RowCommitted?.Invoke(this, view.Row);
    }

    private void ApplyFilter()
    {
        if (_col0 is null) return;
        var query = CatalogText.Normalize(_search?.Text ?? _pendingSearch);
        bool Match(RowView v) => query.Length == 0
            || CatalogText.Normalize(v.Row.Label).Contains(query, StringComparison.Ordinal)
            || CatalogText.Normalize(v.Row.Key).Contains(query, StringComparison.Ordinal);
        foreach (var card in _cards)
        {
            var any = false;
            foreach (var v in card.Rows)
            {
                var match = v.Line is { } line ? line.Any(Match) : Match(v);
                foreach (var cell in v.Cells) cell.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
                any |= match;
            }
            card.Card.Visibility = any || (query.Length == 0 && card.Rows.Count == 0) ? Visibility.Visible : Visibility.Collapsed;
            // Поиск показывает найденное и в свёрнутых разделах.
            SetCollapsed(card, card.Collapsed, remember: false);
        }
    }

    private sealed class RowView(AttributeRow row, FrameworkElement field, Control input, Button? pick)
    {
        public AttributeRow Row { get; set; } = row;
        public FrameworkElement Field { get; } = field;
        /// <summary>Поле строки: <see cref="TextBox"/> или <see cref="ComboBox"/> (строка с вариантами).</summary>
        public Control Input { get; } = input;
        public TextBox? Box => Input as TextBox;
        public ComboBox? Combo => Input as ComboBox;
        public Button? Pick { get; } = pick;
        /// <summary>Что прятать поиском (подпись, поле, единица; у строки таблицы — вся строка).</summary>
        public IReadOnlyList<FrameworkElement> Cells { get; set; } = [];
        /// <summary>Поля той же строки таблицы; null — обычная строка.</summary>
        public IReadOnlyList<RowView>? Line { get; set; }
    }

    private sealed class CardView(AttributeGroup group, Border card, Button header, Border headerBox, Border body,
        FrameworkElement chevron, FrameworkElement status, TextBlock summary, List<RowView> rows)
    {
        public AttributeGroup Group { get; set; } = group;
        public Border Card { get; } = card;
        public Button Header { get; } = header;
        public Border HeaderBox { get; } = headerBox;
        public Border Body { get; } = body;
        public FrameworkElement Chevron { get; } = chevron;
        public FrameworkElement Status { get; } = status;
        public TextBlock Summary { get; } = summary;
        public List<RowView> Rows { get; } = rows;
        public bool Collapsed { get; set; }
    }
}
