using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.Core.Validation;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ZiTech.App.Views.Check;

/// <summary>Нижняя панель «Проверка ТП» (история 27).</summary>
public sealed class CheckPanelProvider : IBottomPanelProvider
{
    public string Id => "check.panel";
    public string Title => CheckViewModel.BaseTitle;
    public int Order => 10;

    public FrameworkElement Create(PanelContext context)
    {
        var vm = new CheckViewModel(context.Document, context.SetTitle);

        var summary = new TextBlock { Margin = new Thickness(0, 0, 0, 6) };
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
        DockPanel.SetDock(summary, Dock.Top);
        root.Children.Add(summary);
        root.Children.Add(list);
        // Панель живёт, пока жив документ; при выгрузке из дерева отписываемся, при возврате — подписываемся снова.
        root.Unloaded += (_, _) => vm.Detach();
        root.Loaded += (_, _) => vm.Attach();
        return root;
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
            Converter = new SeverityConverter(asSymbol: true),
        });
        icon.SetBinding(Control.ForegroundProperty, new System.Windows.Data.Binding(nameof(IssueRow.Severity))
        {
            Converter = new SeverityConverter(asSymbol: false),
        });
        row.AppendChild(icon);

        var text = new FrameworkElementFactory(typeof(TextBlock));
        text.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        text.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(IssueRow.Message)));
        row.AppendChild(text);

        template.VisualTree = row;
        return template;
    }

    /// <summary>Важность → значок или цвет из ресурсов темы.</summary>
    private sealed class SeverityConverter(bool asSymbol) : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            var s = value is IssueSeverity v ? v : IssueSeverity.Info;
            if (asSymbol)
                return s switch
                {
                    IssueSeverity.Error => SymbolRegular.ErrorCircle24,
                    IssueSeverity.Warning => SymbolRegular.Warning24,
                    _ => SymbolRegular.Info24,
                };
            var key = s switch { IssueSeverity.Error => "Zs.Error", IssueSeverity.Warning => "Zs.Warning", _ => "Zs.Accent" };
            return Application.Current?.TryFindResource(key) ?? System.Windows.Media.Brushes.Gray;
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
