using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Wpf.Ui.Controls;
using ZiTech.App.UI.Autocomplete;
using ZiTech.App.UI.Effects;
using ZiTech.App.UI.Hints;
using ZiTech.Catalogs;
using Button = System.Windows.Controls.Button;
using TextBox = System.Windows.Controls.TextBox;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ZiTech.App.Views.Attributes;

/// <summary>
/// Группы-таблицы «название | значение | кнопка справочника (F2)», сверху поиск атрибута и кнопка
/// «Заполнить из справочника». Значение пишется по потере фокуса или Enter; Esc возвращает прежнее.
/// Цвета — только ресурсы темы.
/// </summary>
public sealed class AttributeGrid : Control
{
    private Border? _root;
    private StackPanel? _groups;
    private Wpf.Ui.Controls.TextBox? _search;
    private Button? _fill;
    private IReadOnlyList<AttributeGroup> _data = [];
    private readonly List<RowView> _rows = [];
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

    /// <summary>Поле ввода строки с этим ключом (первое).</summary>
    public TextBox? Editor(string key) => _rows.FirstOrDefault(r => r.Row.Key == key)?.Box;

    /// <summary>Поля ввода по порядку строк.</summary>
    public IReadOnlyList<TextBox> Editors => _rows.Select(r => r.Box).ToList();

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
        if (_groups is not null) Rebuild();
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
                if (!r.Box.IsKeyboardFocused && r.Box.Text != value) r.Box.Text = value;
                r.Box.IsReadOnly = IsReadOnly || r.Row.Set is null;
            }
        }
        finally { _refreshing = was; }
    }

    private FrameworkElement BuildFrame()
    {
        var dock = new DockPanel { LastChildFill = true };

        var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 12), MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left };
        DockPanel.SetDock(bar, Dock.Top);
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
        DockPanel.SetDock(_fill, Dock.Right);
        bar.Children.Add(_fill);

        _search = new Wpf.Ui.Controls.TextBox { PlaceholderText = "Найти атрибут", Text = _pendingSearch, MinHeight = 30 };
        Hint.SetKey(_search, "attributes.search");
        AutomationProperties.SetName(_search, "Найти атрибут");
        _search.TextChanged += (_, _) => ApplyFilter();
        bar.Children.Add(_search);
        dock.Children.Add(bar);

        _groups = new StackPanel();
        dock.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _groups });
        return dock;
    }

    private void Rebuild()
    {
        if (_groups is null) return;
        _groups.Children.Clear();
        _rows.Clear();
        foreach (var group in _data)
        {
            var body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            var views = new List<RowView>();
            foreach (var row in group.Rows)
            {
                body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var view = BuildRow(row, views.Count);
                foreach (var cell in view.Cells)
                {
                    Grid.SetRow(cell, views.Count);
                    body.Children.Add(cell);
                }
                views.Add(view);
            }
            var header = new TextBlock { Text = "▾ " + group.Title, FontWeight = FontWeights.SemiBold, Padding = new Thickness(12, 8, 12, 8) }
                .Themed(TextBlock.ForegroundProperty, "Zs.Text");
            var headerBox = new Border { Child = header, BorderThickness = new Thickness(0, 0, 0, 1) }
                .Themed(Border.BackgroundProperty, "Zs.Raised").Themed(Border.BorderBrushProperty, "Zs.Border");
            var stack = new StackPanel();
            stack.Children.Add(headerBox);
            stack.Children.Add(body);
            var card = new Border
            {
                Child = stack,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(0, 0, 0, 12),
                MaxWidth = 760,
                MinWidth = 480,
                HorizontalAlignment = HorizontalAlignment.Left,
                Tag = views,
                ClipToBounds = true,
            }.Themed(Border.BackgroundProperty, "Zs.Panel").Themed(Border.BorderBrushProperty, "Zs.Border");
            _groups.Children.Add(card);
            _rows.AddRange(views);
        }
        Refresh();
        ApplyFilter();
    }

    private RowView BuildRow(AttributeRow row, int index)
    {
        var top = new Thickness(0, index == 0 ? 0 : 1, 0, 0);
        var label = row.Unit is { Length: > 0 } u ? $"{row.Label}, {u}" : row.Label;
        var text = new TextBlock { Text = label, Padding = new Thickness(12, 6, 12, 6), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }
            .Themed(TextBlock.ForegroundProperty, "Zs.TextSecondary");
        var labelCell = new Border { Child = text, BorderThickness = top }.Themed(Border.BorderBrushProperty, "Zs.Border");
        Grid.SetColumn(labelCell, 0);

        var multiline = row.Key.EndsWith(".note", StringComparison.Ordinal);
        var box = new TextBox
        {
            BorderThickness = new Thickness(index == 0 ? 0 : 0, index == 0 ? 0 : 1, 0, 0),
            Background = Brushes.Transparent,
            Padding = new Thickness(10, 6, 10, 6),
            VerticalContentAlignment = multiline ? VerticalAlignment.Top : VerticalAlignment.Center,
            AcceptsReturn = multiline,
            TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
            MinHeight = 32,
        }.Themed(Control.BorderBrushProperty, "Zs.Border").Themed(Control.ForegroundProperty, "Zs.Text");
        Hint.SetKey(box, row.Key);
        Autocomplete.SetScope(box, new AutocompleteScope(Document, row.Target ?? Target));
        Autocomplete.SetField(box, row.Key);
        AutomationProperties.SetName(box, row.Label);
        Grid.SetColumn(box, 1);

        Button? pick = null;
        if (row.HasCatalog)
        {
            pick = new Button
            {
                Content = new SymbolIcon { Symbol = SymbolRegular.BookDatabase24, FontSize = 16 },
                Padding = new Thickness(0),
                Background = Brushes.Transparent,
                BorderThickness = top,
                Focusable = false,
                VerticalAlignment = VerticalAlignment.Stretch,
                HorizontalAlignment = HorizontalAlignment.Stretch,
            }.Themed(Control.ForegroundProperty, "Zs.Accent").Themed(Control.BorderBrushProperty, "Zs.Border");
            Hint.SetKey(pick, "attributes.catalog");
            AutomationProperties.SetName(pick, "Выбрать из справочника (F2): " + row.Label);
            Grid.SetColumn(pick, 2);
        }

        var view = new RowView(row, labelCell, box, pick);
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

    private void Commit(RowView view)
    {
        if (_refreshing || view.Row.Set is null || IsReadOnly) return;
        if (view.Box.Text != (view.Row.Get() ?? ""))
        {
            _refreshing = true;
            try { view.Row.Set(view.Box.Text); }
            finally { _refreshing = false; }
        }
        // Принятое значение могло измениться (обрезка, номер), отвергнутое — вернуться на место.
        view.Box.Text = view.Row.Get() ?? "";
        Refresh();
        RowCommitted?.Invoke(this, view.Row);
    }

    private void ApplyFilter()
    {
        if (_groups is null) return;
        var query = CatalogText.Normalize(_search?.Text ?? _pendingSearch);
        foreach (Border card in _groups.Children)
        {
            var any = false;
            foreach (var v in (List<RowView>)card.Tag)
            {
                var match = query.Length == 0
                    || CatalogText.Normalize(v.Row.Label).Contains(query, StringComparison.Ordinal)
                    || CatalogText.Normalize(v.Row.Key).Contains(query, StringComparison.Ordinal);
                foreach (var cell in v.Cells) cell.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
                any |= match;
            }
            card.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private sealed class RowView(AttributeRow row, FrameworkElement label, TextBox box, Button? pick)
    {
        public AttributeRow Row { get; } = row;
        public TextBox Box { get; } = box;
        public Button? Pick { get; } = pick;
        public IEnumerable<FrameworkElement> Cells => pick is null ? [label, box] : [label, box, pick];
    }
}
