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
    private readonly ContentControl _body = new() { Focusable = false };
    private readonly List<Page> _pages = [];
    private Page? _lastRegular;

    private sealed record Page(RadioButton Header, FrameworkElement Content, string Title, RibbonContextTab? Context);

    public RibbonBar(IReadOnlyList<RibbonTabModel> tabs, IReadOnlyList<RibbonContextTabModel>? contextTabs = null)
    {
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Children.Add(_tabs);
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

    /// <summary>Заголовки видимых вкладок по порядку.</summary>
    public IReadOnlyList<string> VisibleTabs => _pages.Where(p => p.Header.Visibility == Visibility.Visible).Select(p => p.Title).ToList();

    /// <summary>Заголовок выбранной вкладки.</summary>
    public string? SelectedTab => _pages.FirstOrDefault(p => p.Header.IsChecked == true)?.Title;

    /// <summary>Показать вкладку по имени (например <see cref="RibbonTabs.Home"/>).</summary>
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
        [RibbonTabs.File] = "ribbon.tab.file", [RibbonTabs.Home] = "ribbon.tab.home", [RibbonTabs.Process] = "ribbon.tab.process",
        [RibbonTabs.Insert] = "ribbon.tab.insert", [RibbonTabs.Catalogs] = "ribbon.tab.catalogs", [RibbonTabs.Calculations] = "ribbon.tab.calc",
        [RibbonTabs.Documents] = "ribbon.tab.documents", [RibbonTabs.Kompas] = "ribbon.tab.kompas", [RibbonTabs.Service] = "ribbon.tab.service",
        [RibbonTabs.Help] = "ribbon.tab.help",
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
        var groups = new StackPanel { Orientation = Orientation.Horizontal };
        for (var i = 0; i < groupsModel.Count; i++)
        {
            if (i > 0)
            {
                var divider = new Border { Width = 1, Margin = new Thickness(6, 2, 6, 2) };
                divider.SetResourceReference(Border.BackgroundProperty, "Zs.Border");
                groups.Children.Add(divider);
            }
            groups.Children.Add(BuildGroup(groupsModel[i]));
        }
        return new ScrollViewer
        {
            Content = groups,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
    }

    private static FrameworkElement BuildGroup(RibbonGroupModel g)
    {
        var panel = new DockPanel { Margin = new Thickness(2, 0, 2, 0) };
        var label = new TextBlock { Text = g.Name, Style = (Style)Application.Current.FindResource("ZsRibbonGroupLabel") };
        label.SetResourceReference(TextBlock.ForegroundProperty, "Zs.Muted");
        DockPanel.SetDock(label, Dock.Bottom);
        panel.Children.Add(label);

        var items = new StackPanel { Orientation = Orientation.Horizontal };
        StackPanel? smallColumn = null;
        foreach (var item in g.Items)
        {
            if (item.Large)
            {
                smallColumn = null;
                items.Children.Add(BuildButton(item, large: true));
                continue;
            }
            if (smallColumn is null || smallColumn.Children.Count == 3)
            {
                smallColumn = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
                items.Children.Add(smallColumn);
            }
            smallColumn.Children.Add(BuildButton(item, large: false));
        }
        panel.Children.Add(items);
        return panel;
    }

    private static FrameworkElement BuildButton(RibbonItem item, bool large)
    {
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
            icon.Margin = new Thickness(0, 0, 6, 0);
            sp.Children.Add(icon);
            sp.Children.Add(text);
            content = sp;
        }

        var button = new Button
        {
            Content = content,
            Command = item.Command,
            Style = style,
            MinHeight = large ? 60 : 20,
            Padding = large ? new Thickness(8, 4, 8, 4) : new Thickness(6, 1, 8, 1),
            MinWidth = large ? 64 : 0,
            VerticalAlignment = large ? VerticalAlignment.Top : VerticalAlignment.Center,
            HorizontalContentAlignment = large ? HorizontalAlignment.Center : HorizontalAlignment.Left,
        };
        Hint.SetKey(button, item.HintKey);
        Hint.SetShortcut(button, item.GestureText);
        AutomationProperties.SetName(button, item.Label);
        if (!large) button.HorizontalAlignment = HorizontalAlignment.Left;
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
        arrow.Click += (_, _) =>
        {
            // Меню собирается при открытии: «Добавить операцию» начинается с советов по текущей операции.
            var menu = new ContextMenu { PlacementTarget = arrow, Placement = PlacementMode.Bottom };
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
        };
        var split = new StackPanel { Orientation = Orientation.Horizontal };
        split.Children.Add(button);
        split.Children.Add(arrow);
        return split;
    }
}
