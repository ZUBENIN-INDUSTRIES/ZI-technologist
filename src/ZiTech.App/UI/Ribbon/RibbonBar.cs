using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.App.UI.Effects;
using Button = System.Windows.Controls.Button;
using MenuItem = System.Windows.Controls.MenuItem;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ZiTech.App.UI.Ribbon;

/// <summary>
/// Лента: строка вкладок и панель групп выбранной вкладки. Строится из <see cref="RibbonModel.Build"/>;
/// своих кнопок не знает — всё приходит от <see cref="IRibbonContributor"/>.
/// </summary>
public sealed class RibbonBar : Grid
{
    private readonly StackPanel _tabs = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) };
    private readonly ContentControl _body = new();
    private readonly List<(RadioButton Header, FrameworkElement Content)> _pages = [];

    public RibbonBar(IReadOnlyList<RibbonTabModel> tabs)
    {
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Children.Add(_tabs);
        var bodyBorder = new Border
        {
            CornerRadius = Theme.RadiusPanel,
            Padding = new Thickness(6, 6, 6, 4),
            Margin = new Thickness(8, 2, 8, 0),
            MinHeight = 92,
            Child = _body,
        };
        bodyBorder.SetResourceReference(Border.BackgroundProperty, "Zs.Panel");
        SetRow(bodyBorder, 1);
        Children.Add(bodyBorder);

        foreach (var tab in tabs)
        {
            var header = new RadioButton
            {
                Content = tab.Name,
                GroupName = "RibbonTabs" + GetHashCode(),
                Style = (Style)Application.Current.FindResource("ZsRibbonTab"),
            };
            var page = BuildPage(tab);
            header.Checked += (_, _) => _body.Content = page;
            _tabs.Children.Add(header);
            _pages.Add((header, page));
        }
        if (_pages.Count > 0) _pages[0].Header.IsChecked = true;
    }

    /// <summary>Показать вкладку по имени (например <see cref="RibbonTabs.Home"/>).</summary>
    public void Select(string tabName)
    {
        foreach (var (h, _) in _pages)
            if ((string)h.Content == tabName) h.IsChecked = true;
    }

    private static FrameworkElement BuildPage(RibbonTabModel tab)
    {
        var groups = new StackPanel { Orientation = Orientation.Horizontal };
        for (var i = 0; i < tab.Groups.Count; i++)
        {
            if (i > 0)
            {
                var divider = new Border { Width = 1, Margin = new Thickness(6, 4, 6, 4) };
                divider.SetResourceReference(Border.BackgroundProperty, "Zs.Border");
                groups.Children.Add(divider);
            }
            groups.Children.Add(BuildGroup(tab.Groups[i]));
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
        var panel = new DockPanel();
        var label = new TextBlock { Text = g.Name, Style = (Style)Application.Current.FindResource("ZsRibbonGroupLabel") };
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
        var text = new TextBlock { Text = item.Label, FontSize = large ? 12 : 12, TextAlignment = TextAlignment.Center };
        object content;
        if (large)
        {
            var sp = new StackPanel();
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            icon.Margin = new Thickness(0, 2, 0, 4);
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
            ToolTip = item.FullToolTip,
            Style = style,
            MinHeight = large ? 64 : 22,
            HorizontalContentAlignment = HorizontalAlignment.Left,
        };
        if (!large) button.HorizontalAlignment = HorizontalAlignment.Left;
        if (item.MenuItems is not { Count: > 0 } menuItems) return button;

        // Кнопка с меню «▾»: основное действие + стрелка со списком
        var arrow = new Button
        {
            Content = new SymbolIcon { Symbol = SymbolRegular.ChevronDown12, FontSize = 12 },
            Style = style,
            MinWidth = 0,
            Padding = new Thickness(2, 4, 2, 4),
            ToolTip = "Ещё",
        };
        var menu = new ContextMenu { PlacementTarget = arrow, Placement = PlacementMode.Bottom };
        foreach (var m in menuItems)
            menu.Items.Add(new MenuItem
            {
                Header = m.Label,
                Command = m.Command,
                InputGestureText = m.GestureText ?? "",
                ToolTip = m.ToolTip,
                Icon = new SymbolIcon { Symbol = m.Icon, FontSize = 16 },
            });
        arrow.Click += (_, _) => menu.IsOpen = true;
        var split = new StackPanel { Orientation = Orientation.Horizontal };
        split.Children.Add(button);
        split.Children.Add(arrow);
        return split;
    }
}
