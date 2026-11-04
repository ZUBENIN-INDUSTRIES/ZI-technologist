using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Wpf.Ui.Controls;
using ZiTech.App.UI.Hints;
using ZiTech.App.Shell;
using ZiTech.Catalogs;
using ZiTech.Core.Validation;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ZiTech.App.Views.Check;

/// <summary>Нижняя панель «Проверка ТП» (история 27).</summary>
public sealed class CheckPanelProvider(INextOperationAdvisor? advisor = null, IStandardCatalog? standard = null) : IBottomPanelProvider
{
    public string Id => "check.panel";
    public string Title => CheckViewModel.BaseTitle;
    public int Order => 10;

    public FrameworkElement Create(PanelContext context)
    {
        var vm = new CheckViewModel(context.Document, context.SetTitle, advisor, standard);

        var summary = new TextBlock { Margin = new Thickness(0, 4, 0, 4) };
        summary.SetResourceReference(TextBlock.ForegroundProperty, "Zs.TextSecondary");
        summary.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(CheckViewModel.Summary)));

        var list = new ListBox
        {
            ItemsSource = vm.Items,
            BorderThickness = new Thickness(0),
            Background = System.Windows.Media.Brushes.Transparent,
            ItemTemplate = BuildTemplate(),
            ToolTip = "Двойной щелчок — перейти к объекту",
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        // Прокрутка по пикселям, а не по строкам: колесо и ползунок доходят до самого низа последнего замечания.
        ScrollViewer.SetCanContentScroll(list, false);
        list.ItemContainerStyle = IssueItemStyle();
        list.MouseDoubleClick += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject d && ItemsControl.ContainerFromElement(list, d) is ListBoxItem)
                vm.Navigate(list.SelectedItem as IssueRow);
        };
        list.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { vm.Navigate(list.SelectedItem as IssueRow); e.Handled = true; }
        };

        var root = new DockPanel { DataContext = vm };
        // Советы первыми: они действуют; ниже — сводка и список замечаний.
        var advice = BuildAdvice(vm);
        DockPanel.SetDock(advice, Dock.Top);
        root.Children.Add(advice);
        DockPanel.SetDock(summary, Dock.Top);
        root.Children.Add(summary);
        root.Children.Add(list);
        // Панель живёт, пока жив документ; при выгрузке из дерева отписываемся, при возврате — подписываемся снова.
        root.Unloaded += (_, _) => vm.Detach();
        root.Loaded += (_, _) => vm.Attach();
        return root;
    }

    /// <summary>Строка замечания компактная, как строка совета: отступы 8,4 вместо крупных отступов WPF-UI.</summary>
    private static Style IssueItemStyle()
    {
        var style = new Style(typeof(ListBoxItem), Application.Current.TryFindResource(typeof(ListBoxItem)) as Style);
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 3, 8, 3)));
        style.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0)));
        style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 0.0));
        return style;
    }

    /// <summary>Высота строки совета — по компактным кнопкам; две строки советов помещаются в панель по умолчанию.</summary>
    internal const double AdviceRowHeight = 28;

    private static void Compact(FrameworkElementFactory button)
    {
        button.SetValue(FrameworkElement.MinHeightProperty, 0.0);
        button.SetValue(FrameworkElement.HeightProperty, 26.0);
        button.SetValue(Control.PaddingProperty, new Thickness(10, 0, 10, 0));
        button.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
    }

    /// <summary>Группа «Советы»: лампочка, текст, «Добавить» и «Не советовать»; скрыта, пока советов нет.</summary>
    private static FrameworkElement BuildAdvice(CheckViewModel vm)
    {
        var title = new TextBlock { FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 2) };
        title.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(CheckViewModel.AdviceTitle)));
        title.SetResourceReference(TextBlock.ForegroundProperty, "Zs.Text");

        var template = new DataTemplate(typeof(AdviceRow));
        var row = new FrameworkElementFactory(typeof(DockPanel));
        row.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 1, 0, 1));
        row.SetValue(FrameworkElement.HeightProperty, AdviceRowHeight);

        var icon = new FrameworkElementFactory(typeof(SymbolIcon));
        icon.SetValue(SymbolIcon.SymbolProperty, SymbolRegular.Lightbulb24);
        icon.SetValue(SymbolIcon.FontSizeProperty, 14.0);
        icon.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 0));
        icon.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        icon.SetResourceReference(Control.ForegroundProperty, "Zs.Accent");
        icon.SetValue(DockPanel.DockProperty, Dock.Left);
        row.AppendChild(icon);

        var dismiss = new FrameworkElementFactory(typeof(System.Windows.Controls.Button));
        dismiss.SetValue(ContentControl.ContentProperty, "Не советовать");
        dismiss.SetValue(FrameworkElement.NameProperty, "DismissAdvice");
        dismiss.SetValue(Hint.KeyProperty, "check.advice.dismiss");
        dismiss.SetValue(FrameworkElement.MarginProperty, new Thickness(6, 0, 0, 0));
        Compact(dismiss);
        dismiss.SetValue(DockPanel.DockProperty, Dock.Right);
        row.AppendChild(dismiss);

        var add = new FrameworkElementFactory(typeof(System.Windows.Controls.Button));
        add.SetValue(ContentControl.ContentProperty, "Добавить");
        add.SetValue(FrameworkElement.NameProperty, "AddAdvice");
        add.SetValue(Hint.KeyProperty, "check.advice.add");
        add.SetValue(DockPanel.DockProperty, Dock.Right);
        Compact(add);
        row.AppendChild(add);

        var text = new FrameworkElementFactory(typeof(TextBlock));
        text.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        text.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        text.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(AdviceRow.Message)));
        text.SetBinding(FrameworkElement.ToolTipProperty, new System.Windows.Data.Binding(nameof(AdviceRow.Message)));
        row.AppendChild(text);
        template.VisualTree = row;

        var items = new ItemsControl { ItemsSource = vm.Advice, ItemTemplate = template };
        items.AddHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, new RoutedEventHandler((_, e) =>
        {
            if (e.OriginalSource is not System.Windows.Controls.Button { DataContext: AdviceRow r } b) return;
            if (b.Name == "AddAdvice") vm.AddAdvice(r);
            else vm.DismissAdvice(r);
        }));

        var scroll = new ScrollViewer { Content = items, MaxHeight = 2 * (AdviceRowHeight + 2), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var box = new StackPanel();
        box.Children.Add(title);
        box.Children.Add(scroll);
        box.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding(nameof(CheckViewModel.AdviceTitle))
        {
            Converter = new EmptyToCollapsedConverter(),
        });
        return box;
    }

    private sealed class EmptyToCollapsedConverter : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
            string.IsNullOrEmpty(value as string) ? Visibility.Collapsed : Visibility.Visible;

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
            throw new NotSupportedException();
    }

    private static DataTemplate BuildTemplate()
    {
        var template = new DataTemplate(typeof(IssueRow));
        var row = new FrameworkElementFactory(typeof(StackPanel));
        row.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        row.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 2));

        var icon = new FrameworkElementFactory(typeof(SymbolIcon));
        icon.SetValue(SymbolIcon.FontSizeProperty, 14.0);
        icon.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 0));
        icon.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        icon.SetBinding(SymbolIcon.SymbolProperty, new System.Windows.Data.Binding(nameof(IssueRow.Severity))
        {
            Converter = new SeverityConverter(),
        });
        // Цвет — ссылкой на ресурс темы (не снимком кисти): открытая панель перекрашивается при смене темы.
        icon.Name = SeverityIconName;
        icon.SetResourceReference(Control.ForegroundProperty, "Zs.Accent");
        row.AppendChild(icon);
        foreach (var (severity, key) in new[] { (IssueSeverity.Error, "Zs.Error"), (IssueSeverity.Warning, "Zs.Warning") })
        {
            var trigger = new DataTrigger { Binding = new System.Windows.Data.Binding(nameof(IssueRow.Severity)), Value = severity };
            trigger.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension(key), SeverityIconName));
            template.Triggers.Add(trigger);
        }

        var text = new FrameworkElementFactory(typeof(TextBlock));
        text.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        text.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(IssueRow.Message)));
        row.AppendChild(text);

        template.VisualTree = row;
        return template;
    }

    private const string SeverityIconName = "SeverityIcon";

    /// <summary>Важность → значок.</summary>
    private sealed class SeverityConverter : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
            (value is IssueSeverity v ? v : IssueSeverity.Info) switch
            {
                IssueSeverity.Error => SymbolRegular.ErrorCircle24,
                IssueSeverity.Warning => SymbolRegular.Warning24,
                _ => SymbolRegular.Info24,
            };

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
