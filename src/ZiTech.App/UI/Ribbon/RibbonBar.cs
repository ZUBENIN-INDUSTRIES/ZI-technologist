using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.App.UI.Effects;
using ZiTech.App.UI.Hints;
using Button = System.Windows.Controls.Button;
using MenuItem = System.Windows.Controls.MenuItem;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ZiTech.App.UI.Ribbon;

/// <summary>
/// Лента по макету: строка вкладок («Файл» выделена акцентом первой, контекстные — справа, подсвечены) и панель групп
/// выбранной вкладки высотой 92 px (крупные кнопки: иконка 24 + подпись 12, подпись группы снизу).
/// Строится из <see cref="RibbonModel.Build"/> и <see cref="RibbonModel.BuildContext"/>; своих кнопок не знает.
/// Контекстные вкладки показываются по <see cref="SetContext"/> (выбранный объект документа).
/// </summary>
public sealed class RibbonBar : Grid
{
    public const double BodyHeight = 92;

    private readonly StackPanel _tabs = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 8, 0) };
    private readonly ContentControl _trailing = new() { Focusable = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 2, 8, 2) };
    private readonly ContentControl _body = new() { Focusable = false };
    private readonly List<Page> _pages = [];
    private Page? _lastRegular;

    private sealed record Page(RadioButton Header, FrameworkElement Content, string Title, RibbonContextTab? Context);

    public RibbonBar(IReadOnlyList<RibbonTabModel> tabs, IReadOnlyList<RibbonContextTabModel>? contextTabs = null)
    {
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        // Строка вкладок: вкладки слева, справа — поле поиска по справочникам (Ctrl+K), см. TrailingContent.
        var tabRow = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_trailing, Dock.Right);
        tabRow.Children.Add(_trailing);
        tabRow.Children.Add(_tabs);
        Children.Add(tabRow);
        var bodyBorder = new Border
        {
            Padding = new Thickness(8, 4, 8, 2),
            BorderThickness = new Thickness(0, 1, 0, 1),
            Height = BodyHeight,
            Child = _body,
        };
        bodyBorder.SetResourceReference(Border.BackgroundProperty, "Zs.Panel");
        bodyBorder.SetResourceReference(Border.BorderBrushProperty, "Zs.Border");
        SetRow(bodyBorder, 1);
        Children.Add(bodyBorder);

        foreach (var tab in tabs) AddPage(tab.Name, tab.Groups, null);
        foreach (var ctx in contextTabs ?? []) AddPage(ctx.Tab.Title, ctx.Groups, ctx.Tab);
        var first = _pages.FirstOrDefault(p => p.Context is null && p.Title != RibbonTabs.File) ?? _pages.FirstOrDefault();
        if (first is not null) first.Header.IsChecked = true;
        SetContext(null);
    }

    /// <summary>Содержимое справа в строке вкладок (поле «Поиск по справочникам» Ctrl+K).</summary>
    public object? TrailingContent
    {
        get => _trailing.Content;
        set => _trailing.Content = value;
    }

    /// <summary>Заголовки видимых вкладок по порядку.</summary>
    public IReadOnlyList<string> VisibleTabs => _pages.Where(p => p.Header.Visibility == Visibility.Visible).Select(p => p.Title).ToList();

    /// <summary>Заголовок выбранной вкладки.</summary>
    public string? SelectedTab => _pages.FirstOrDefault(p => p.Header.IsChecked == true)?.Title;

    /// <summary>Показать вкладку по имени (например <see cref="RibbonTabs.Process"/>).</summary>
    public void Select(string tabName)
    {
        foreach (var p in _pages)
            if (p.Title == tabName && p.Header.Visibility == Visibility.Visible) p.Header.IsChecked = true;
    }

    /// <summary>
    /// Выбранный объект документа сменился: показать подходящие контекстные вкладки (подсвечены), не уводя с текущей.
    /// Переход делается только когда выбранная контекстная вкладка исчезла: на ближайшую видимую контекстную,
    /// иначе на последнюю обычную.
    /// </summary>
    public void SetContext(object? selected)
    {
        Page? vanished = null;
        foreach (var p in _pages.Where(p => p.Context is not null))
        {
            var applies = selected is not null && p.Context!.AppliesTo(selected);
            p.Header.Visibility = applies ? Visibility.Visible : Visibility.Collapsed;
            if (!applies && p.Header.IsChecked == true) vanished = p;
        }
        if (vanished is null) return;
        vanished.Header.IsChecked = false;
        var at = _pages.IndexOf(vanished);
        var neighbour = _pages
            .Select((p, i) => (Page: p, Distance: Math.Abs(i - at)))
            .Where(x => x.Page.Context is not null && x.Page.Header.Visibility == Visibility.Visible)
            .OrderBy(x => x.Distance)
            .Select(x => x.Page)
            .FirstOrDefault();
        var target = neighbour ?? _lastRegular ?? _pages.FirstOrDefault(x => x.Context is null);
        target?.Header.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
    }

    private static readonly Dictionary<string, string> TabHintKeys = new()
    {
        [RibbonTabs.File] = "ribbon.tab.file", [RibbonTabs.Process] = "ribbon.tab.process",
        [RibbonTabs.Kompas] = "ribbon.tab.kompas", [RibbonTabs.Service] = "ribbon.tab.service",
    };

    private void AddPage(string title, IReadOnlyList<RibbonGroupModel> groups, RibbonContextTab? context)
    {
        var header = new RadioButton
        {
            GroupName = "RibbonTabs" + GetHashCode(),
            Style = (Style)Application.Current.FindResource("ZsRibbonTab"),
            Content = HeaderContent(title, context),
            Tag = title,
        };
        AutomationProperties.SetName(header, title);
        Hint.SetKey(header, context is not null ? "ribbon.tab.context" : TabHintKeys.GetValueOrDefault(title, "ribbon.tab"));
        var page = new Page(header, BuildPage(groups), title, context);
        header.Checked += (_, _) =>
        {
            _body.Content = page.Content;
            if (page.Context is null) _lastRegular = page;
        };
        _tabs.Children.Add(header);
        _pages.Add(page);
    }

    private static object HeaderContent(string title, RibbonContextTab? context)
    {
        if (title != RibbonTabs.File && context is null) return title;
        // «Файл» — акцентная плашка; контекстная вкладка — подложка ChipBg и текст акцентом (макет).
        var text = new TextBlock { Text = title, FontWeight = FontWeights.SemiBold };
        text.SetResourceReference(TextBlock.ForegroundProperty, context is null ? "Zs.OnAccent" : "Zs.Accent");
        var b = new Border { CornerRadius = new CornerRadius(6, 6, 0, 0), Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(-10, -4, -10, -4), Child = text };
        b.SetResourceReference(Border.BackgroundProperty, context is null ? "Zs.Accent" : "Zs.ChipBg");
        return b;
    }

    private static FrameworkElement BuildPage(IReadOnlyList<RibbonGroupModel> groupsModel)
    {
        var groups = new GroupsPanel();
        for (var i = 0; i < groupsModel.Count; i++)
        {
            if (i > 0)
            {
                var divider = new Border { Width = 1, Margin = new Thickness(6, 2, 6, 2) };
                divider.SetResourceReference(Border.BackgroundProperty, "Zs.Border");
                groups.Children.Add(divider);
            }
            groups.Children.Add(new GroupView(groupsModel[i]));
        }
        return groups;
    }

    /// <summary>
    /// Группы вкладки в ряд без прокрутки. Не помещаются — группы ужимаются справа налево: крупные кнопки становятся малыми
    /// (столбцами по три), затем малые теряют подписи (подпись остаётся в подсказке и имени автоматизации), затем группа
    /// сворачивается в одну кнопку «имя группы ▾», которая открывает её кнопки и поля всплывающей панелью.
    /// Группа ужимается, только если от этого становится уже; подписи групп всегда на месте.
    /// </summary>
    internal sealed class GroupsPanel : Panel
    {
        public GroupsPanel() => ClipToBounds = true;

        protected override Size MeasureOverride(Size available)
        {
            var groups = InternalChildren.OfType<GroupView>().ToList();
            var levels = groups.Select(_ => 0).ToArray();
            if (!double.IsInfinity(available.Width))
            {
                var fixedWidth = 0.0;
                foreach (UIElement c in InternalChildren)
                {
                    if (c is GroupView) continue;
                    c.Measure(new Size(double.PositiveInfinity, available.Height));
                    fixedWidth += c.DesiredSize.Width;
                }
                double Total() => fixedWidth + groups.Select((g, i) => g.WidthAt(levels[i])).Sum();
                for (var level = 1; level <= GroupView.MaxLevel && Total() > available.Width; level++)
                    for (var i = groups.Count - 1; i >= 0 && Total() > available.Width; i--)
                        if (!(level == 2 && groups[i].HasFields)   // поле без подписи непонятно — такая группа сразу сворачивается
                            && groups[i].WidthAt(level) < groups[i].WidthAt(levels[i])) levels[i] = level;   // «Буфер» в малых шире — не трогаем
            }
            for (var i = 0; i < groups.Count; i++) groups[i].Level = levels[i];

            double width = 0, height = 0;
            foreach (UIElement c in InternalChildren)
            {
                c.Measure(new Size(double.PositiveInfinity, available.Height));
                width += c.DesiredSize.Width;
                height = Math.Max(height, c.DesiredSize.Height);
            }
            return new Size(double.IsInfinity(available.Width) ? width : Math.Min(width, available.Width), height);
        }

        protected override Size ArrangeOverride(Size final)
        {
            var x = 0.0;
            foreach (UIElement c in InternalChildren)
            {
                c.Arrange(new Rect(x, 0, c.DesiredSize.Width, final.Height));
                x += c.DesiredSize.Width;
            }
            return final;
        }
    }

    /// <summary>
    /// Группа ленты: кнопки и подпись снизу. <see cref="Level"/>: 0 — как задано, 1 — все малые, 2 — малые без подписей,
    /// 3 — свёрнута в кнопку «имя ▾» (подпись группы тогда не нужна).
    /// </summary>
    internal sealed class GroupView : DockPanel
    {
        public const int MaxLevel = 3;
        private readonly RibbonGroupModel _model;
        private readonly double[] _widths = [-1, -1, -1, -1];
        private readonly TextBlock _label;
        private FrameworkElement _items;
        private int _level;

        public GroupView(RibbonGroupModel model)
        {
            _model = model;
            Margin = new Thickness(2, 0, 2, 0);
            var label = _label = new TextBlock { Text = model.Name, Style = (Style)Application.Current.FindResource("ZsRibbonGroupLabel") };
            label.SetResourceReference(TextBlock.ForegroundProperty, "Zs.Muted");
            SetDock(label, Dock.Bottom);
            Children.Add(label);
            _items = BuildItems(model, 0);
            Children.Add(_items);
        }

        /// <summary>В группе есть поля (<see cref="RibbonItem.Field"/>): подписи у них не прячутся (уровень 2 пропускается).</summary>
        public bool HasFields => _model.Items.Any(i => i.Field is not null);

        public int Level
        {
            get => _level;
            set
            {
                if (_level == value) return;
                _level = value;
                Children.Remove(_items);
                _items = value == MaxLevel ? BuildCollapsed(_model) : BuildItems(_model, value);
                _label.Visibility = value == MaxLevel ? Visibility.Collapsed : Visibility.Visible;
                Children.Add(_items);
            }
        }

        /// <summary>Ширина группы на уровне сжатия (считается один раз: подписи ленты — постоянного размера 12).</summary>
        public double WidthAt(int level)
        {
            if (_widths[level] >= 0) return _widths[level];
            var current = Level;
            Level = level;
            Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            _widths[level] = DesiredSize.Width + Margin.Left + Margin.Right;
            Level = current;
            return _widths[level];
        }
    }

    /// <summary>
    /// Свёрнутая группа: крупная кнопка (значок первой кнопки, «имя ▾»); нажатие открывает всплывающую панель с группой
    /// в полном виде. AutomationId — <c>group.</c> + имя группы.
    /// </summary>
    private static FrameworkElement BuildCollapsed(RibbonGroupModel g)
    {
        var icon = new SymbolIcon { Symbol = g.Items[0].Icon, FontSize = 24, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 4) };
        icon.SetResourceReference(SymbolIcon.ForegroundProperty, "Zs.Accent");
        var text = new TextBlock { Text = g.Name + " ▾", FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center };
        var content = new StackPanel();
        content.Children.Add(icon);
        content.Children.Add(text);
        var button = new Button
        {
            Content = content,
            Style = (Style)Application.Current.FindResource("ZsRibbonButton"),
            MinHeight = 60, MinWidth = 64, Padding = new Thickness(8, 4, 8, 4), VerticalAlignment = VerticalAlignment.Top,
        };
        Hint.SetKey(button, "ribbon.group");
        AutomationProperties.SetName(button, g.Name);
        AutomationProperties.SetAutomationId(button, "group." + g.Name);
        var surface = new Border
        {
            Padding = new Thickness(8, 4, 8, 4), BorderThickness = new Thickness(1),
            CornerRadius = (CornerRadius)Application.Current.FindResource("Zs.RadiusControl"),
            Child = BuildItems(g, 0),
        };
        surface.SetResourceReference(Border.BackgroundProperty, "Zs.Panel");
        surface.SetResourceReference(Border.BorderBrushProperty, "Zs.Border");
        var popup = new Popup
        {
            Child = surface, PlacementTarget = button, Placement = PlacementMode.Bottom, StaysOpen = false,
            AllowsTransparency = true, PopupAnimation = PopupAnimation.Fade,
        };
        button.Click += (_, _) => popup.IsOpen = !popup.IsOpen;
        var host = new Grid();
        host.Children.Add(button);
        host.Children.Add(popup);
        return host;
    }

    private static FrameworkElement BuildItems(RibbonGroupModel g, int level)
    {
        var items = new StackPanel { Orientation = Orientation.Horizontal };
        StackPanel? smallColumn = null;
        foreach (var item in g.Items)
        {
            if (item.Large && level == 0 && item.Field is null)
            {
                smallColumn = null;
                items.Children.Add(BuildButton(item, large: true));
                continue;
            }
            if (smallColumn is null || smallColumn.Children.Count == 3)
            {
                smallColumn = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
                Grid.SetIsSharedSizeScope(smallColumn, true);   // подписи полей столбца — одной ширины, поля встают ровно
                items.Children.Add(smallColumn);
            }
            smallColumn.Children.Add(BuildButton(item, large: false, showText: level < 2));
        }
        return items;
    }

    private static FrameworkElement BuildButton(RibbonItem item, bool large, bool showText = true)
    {
        if (item.IsToggle) return BuildToggle(item);
        if (item.Field is not null) return BuildField(item, showText);
        var style = (Style)Application.Current.FindResource("ZsRibbonButton");
        var icon = new SymbolIcon { Symbol = item.Icon, FontSize = large ? 24 : 16 };
        icon.SetResourceReference(SymbolIcon.ForegroundProperty, "Zs.Accent");
        var text = new TextBlock
        {
            Text = item.Label,
            FontSize = 12,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.NoWrap,
        };
        if (item.MenuOnly) text.Text = item.Label + " ▾";
        object content;
        if (large)
        {
            var sp = new StackPanel();
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            icon.Margin = new Thickness(0, 2, 0, 4);
            text.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(icon);
            sp.Children.Add(text);
            content = sp;
        }
        else
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            icon.Margin = new Thickness(0, 0, showText ? 6 : 0, 0);
            sp.Children.Add(icon);
            if (showText) sp.Children.Add(text);
            content = sp;
        }

        var button = new Button
        {
            Content = content,
            Command = item.MenuOnly ? null : item.Command,
            Style = style,
            MinHeight = large ? 60 : 20,
            Padding = large ? new Thickness(8, 4, 8, 4) : new Thickness(6, 1, showText ? 8 : 6, 1),
            MinWidth = large ? 64 : 0,
            VerticalAlignment = large ? VerticalAlignment.Top : VerticalAlignment.Center,
            HorizontalContentAlignment = large ? HorizontalAlignment.Center : HorizontalAlignment.Left,
        };
        Hint.SetKey(button, item.HintKey);
        Hint.SetShortcut(button, item.GestureText);
        AutomationProperties.SetName(button, item.Label);
        if (!large) button.HorizontalAlignment = HorizontalAlignment.Left;
        if (item.MenuOnly)
        {
            // Вся кнопка — меню («Символы ▾»): пункты со своими клавишами
            button.Click += (_, _) => OpenMenu(button, item);
            return button;
        }
        if (item.MenuItems is not { Count: > 0 } && item.DynamicMenu is null) return button;

        // Кнопка с меню «▾»: основное действие + стрелка со списком
        var arrow = new Button
        {
            Content = new SymbolIcon { Symbol = SymbolRegular.ChevronDown12, FontSize = 12 },
            Style = style,
            MinWidth = 0,
            Padding = new Thickness(2, 4, 2, 4),
            VerticalAlignment = large ? VerticalAlignment.Top : VerticalAlignment.Center,
        };
        Hint.SetKey(arrow, "ribbon.more");
        AutomationProperties.SetName(arrow, item.Label + ": ещё");
        arrow.Click += (_, _) => OpenMenu(arrow, item);
        var split = new StackPanel { Orientation = Orientation.Horizontal };
        split.Children.Add(button);
        split.Children.Add(arrow);
        return split;
    }

    /// <summary>Меню «▾» кнопки; собирается при открытии: «Добавить операцию» начинается с советов по текущей операции.</summary>
    private static void OpenMenu(FrameworkElement target, RibbonItem item)
    {
        var menu = new ContextMenu { PlacementTarget = target, Placement = PlacementMode.Bottom };
        foreach (var m in item.DynamicMenu?.Invoke() ?? item.MenuItems ?? [])
        {
            var entry = new MenuItem
            {
                Header = m.Label,
                Command = m.Command,
                InputGestureText = m.GestureText ?? "",
                Icon = new SymbolIcon { Symbol = m.Icon, FontSize = 16 },
            };
            Hint.SetKey(entry, m.HintKey);
            Hint.SetShortcut(entry, m.GestureText);
            menu.Items.Add(entry);
        }
        menu.IsOpen = true;
    }

    /// <summary>
    /// Тумблер (Сервис → Вид): мелкая кнопка «переключатель + подпись». Состояние берётся из <see cref="RibbonItem.IsChecked"/>
    /// после нажатия и при каждой перепроверке команд (её вызывает и смена панели кнопкой строки состояния).
    /// </summary>
    private static FrameworkElement BuildToggle(RibbonItem item)
    {
        var track = new Border { Width = 28, Height = 16, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 8, 0) };
        var knob = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 2, 0) };
        track.Child = knob;
        var text = new TextBlock { Text = item.Label, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        content.Children.Add(track);
        content.Children.Add(text);
        var button = new Button
        {
            Content = content,
            Command = item.Command,
            Style = (Style)Application.Current.FindResource("ZsRibbonButton"),
            MinHeight = 20,
            Padding = new Thickness(6, 1, 8, 1),
            HorizontalAlignment = HorizontalAlignment.Left,
            HorizontalContentAlignment = HorizontalAlignment.Left,
        };
        Hint.SetKey(button, item.HintKey);
        AutomationProperties.SetName(button, item.Label);
        AutomationProperties.SetAutomationId(button, item.Id);

        void Sync()
        {
            var on = item.IsChecked?.Invoke() == true;
            knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            track.SetResourceReference(Border.BackgroundProperty, on ? "Zs.Accent" : "Zs.Input");
            track.SetResourceReference(Border.BorderBrushProperty, on ? "Zs.Accent" : "Zs.Border");
            knob.SetResourceReference(Border.BackgroundProperty, on ? "Zs.OnAccent" : "Zs.Muted");
            AutomationProperties.SetItemStatus(button, on ? "Включено" : "Выключено");
        }
        EventHandler requery = (_, _) => Sync();
        button.Tag = requery;   // RequerySuggested держит обработчик слабо — храним его на кнопке
        System.Windows.Input.CommandManager.RequerySuggested += requery;
        button.Click += (_, _) => Sync();
        Sync();
        return button;
    }

    /// <summary>
    /// Поле (<see cref="RibbonItem.Field"/>): значок 16, подпись (на уровне сжатия 2 — только в подсказке), поле ввода или список
    /// высотой со строку малых кнопок. AutomationId поля — <see cref="RibbonItem.Id"/>.
    /// </summary>
    private static FrameworkElement BuildField(RibbonItem item, bool showText)
    {
        var f = item.Field!;
        var row = new Grid { Margin = new Thickness(6, 1, 4, 1), HorizontalAlignment = HorizontalAlignment.Left };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, SharedSizeGroup = "FieldLabel" });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var head = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var icon = new SymbolIcon { Symbol = item.Icon, FontSize = 16, Margin = new Thickness(0, 0, 6, 0) };
        icon.SetResourceReference(SymbolIcon.ForegroundProperty, "Zs.Accent");
        head.Children.Add(icon);
        var label = new TextBlock { Text = item.Label, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
        label.SetResourceReference(TextBlock.ForegroundProperty, "Zs.Text");
        if (showText) head.Children.Add(label);
        Hint.SetKey(head, item.HintKey);
        row.Children.Add(head);

        System.Windows.Controls.Control editor;
        Action sync;
        Action commit;
        if (f.Options is null)
        {
            var box = new System.Windows.Controls.TextBox
            {
                Width = f.Width, Height = 22, MinHeight = 0, MinWidth = 0, Padding = new Thickness(4, 0, 4, 0), FontSize = 12,
            };
            editor = box;
            sync = () => { if (!box.IsKeyboardFocusWithin) box.Text = f.Get(); };
            commit = () => { if (box.Text != f.Get()) f.Set(box.Text); box.Text = f.Get(); };
            box.LostKeyboardFocus += (_, _) => commit();
        }
        else
        {
            var options = f.Options();
            var combo = new System.Windows.Controls.ComboBox
            {
                Style = (Style)Application.Current.FindResource("ZsChoice"),
                IsEditable = f.IsEditable, ItemsSource = options,
                Width = f.Width, Height = 22, MinHeight = 0, Padding = new Thickness(6, 0, 2, 0), FontSize = 12,
            };
            editor = combo;
            var syncing = false;
            sync = () =>
            {
                if (combo.IsKeyboardFocusWithin && f.IsEditable) return;
                syncing = true;
                var v = f.Get();
                if (f.IsEditable) combo.Text = v;
                else combo.SelectedItem = options.FirstOrDefault(o => o == v);
                syncing = false;
            };
            commit = () =>
            {
                var v = f.IsEditable ? combo.Text : combo.SelectedItem as string;
                if (v is not null && v != f.Get()) f.Set(v);
                syncing = true;
                if (f.IsEditable) combo.Text = f.Get();
                syncing = false;
            };
            combo.SelectionChanged += (_, _) =>
            {
                if (syncing || combo.SelectedItem is not string chosen) return;
                if (f.IsEditable) combo.Text = chosen;
                commit();
            };
            combo.LostKeyboardFocus += (_, e) => { if (!combo.IsKeyboardFocusWithin) commit(); };
        }
        editor.VerticalAlignment = VerticalAlignment.Center;
        editor.VerticalContentAlignment = VerticalAlignment.Center;
        editor.KeyDown += (_, e) =>
        {
            if (e.Key != System.Windows.Input.Key.Enter) return;
            commit();
            e.Handled = true;
        };
        Hint.SetKey(editor, item.HintKey);
        AutomationProperties.SetName(editor, item.Label);
        AutomationProperties.SetAutomationId(editor, item.Id);
        Grid.SetColumn(editor, 1);
        row.Children.Add(editor);

        void Requery()
        {
            row.IsEnabled = item.Command.CanExecute(null);
            sync();
        }
        EventHandler requery = (_, _) => Requery();
        row.Tag = requery;   // RequerySuggested держит обработчик слабо — храним его на поле
        System.Windows.Input.CommandManager.RequerySuggested += requery;
        Requery();
        return row;
    }

    /// <summary>
    /// Панель быстрого доступа (заголовок окна, как у Inventor): иконки 16 без подписей; черта между кнопками,
    /// чей <see cref="RibbonItem.QuickAccess"/> отличается больше чем на 1. AutomationId — <c>qat.Id</c>.
    /// </summary>
    public static Panel BuildQuickAccess(IReadOnlyList<RibbonItem> items)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(panel, true);
        AutomationProperties.SetName(panel, "Панель быстрого доступа");
        int? previous = null;
        foreach (var item in items)
        {
            if (previous is { } p && item.QuickAccess - p > 1)
            {
                var line = new Border { Width = 1, Height = 16, Margin = new Thickness(4, 0, 4, 0) };
                line.SetResourceReference(Border.BackgroundProperty, "Zs.Border");
                panel.Children.Add(line);
            }
            previous = item.QuickAccess;
            var button = new Button
            {
                Content = new SymbolIcon { Symbol = item.Icon, FontSize = 16 },
                Command = item.Command,
                Style = (Style)Application.Current.FindResource("ZsIconButton"),
                Width = 28,
                Height = 26,
                Margin = new Thickness(1, 0, 1, 0),
            };
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(button, true);
            Hint.SetKey(button, item.HintKey);
            Hint.SetShortcut(button, item.GestureText);
            AutomationProperties.SetName(button, item.Label);
            AutomationProperties.SetAutomationId(button, "qat." + item.Id);
            panel.Children.Add(button);
        }
        return panel;
    }
}
