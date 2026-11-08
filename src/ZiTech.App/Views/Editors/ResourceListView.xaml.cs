using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace ZiTech.App.Views.Editors;

/// <summary>Список карточек ресурсов (DataContext — <see cref="ResourceListViewModel"/>).</summary>
public partial class ResourceListView : UserControl
{
    public ResourceListView() => InitializeComponent();

    private void OnAddClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ResourceListViewModel vm) return;
        var menu = new ContextMenu { PlacementTarget = AddButton, Placement = PlacementMode.Bottom };
        foreach (var item in AddMenuItems(vm)) menu.Items.Add(item);
        menu.IsOpen = true;
    }

    /// <summary>Пункты меню «Добавить ▾» списка (с подменю «Объекты из ТП ▸»).</summary>
    internal static IEnumerable<MenuItem> AddMenuItems(ResourceListViewModel vm) => vm.AddMenu().Select(Build);

    /// <summary>Двойной щелчок по карточке — её «Карточка» с курсором в первом поле; одиночный только выделяет.</summary>
    private void OnCardDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is not ListBoxItem { DataContext: CardViewModel card } || DataContext is not ResourceListViewModel vm) return;
        e.Handled = true;
        ZiTech.App.Views.Attributes.ResourceNavigator.OpenCard(vm.Document, card.Model, this);
    }

    private static MenuItem Build(AddMenuEntry entry)
    {
        var item = new MenuItem { Header = entry.Header };
        ZiTech.App.UI.Hints.Hint.SetKey(item, entry.Key);
        if (entry.Children is { } children)
        {
            foreach (var c in children) item.Items.Add(Build(c));
            if (children.Count == 0)
            {
                var none = new MenuItem { Header = "В этом ТП ещё ничего нет", IsEnabled = false };
                ZiTech.App.UI.Hints.Hint.SetKey(none, "resources.add.process.none");
                item.Items.Add(none);
            }
        }
        else if (entry.Run is { } run) item.Click += (_, _) => run();
        return item;
    }
}

/// <summary>true → Visible, false → Collapsed.</summary>
public sealed class BoolToVisible : IValueConverter
{
    public static readonly BoolToVisible Instance = new();
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is true ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>0 → Visible, иначе Collapsed (подсказка у пустого списка).</summary>
public sealed class ZeroToVisible : IValueConverter
{
    public static readonly ZeroToVisible Instance = new();
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is 0 ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Логическое «не».</summary>
public sealed class InvertBool : IValueConverter
{
    public static readonly InvertBool Instance = new();
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;
}

/// <summary>Строка ресурса в списке: значок, вид и краткое название (DataContext — <see cref="CardViewModel"/>).</summary>
public sealed class ResourceRow : ContentControl
{
    public static readonly DependencyProperty SymbolProperty = DependencyProperty.Register(
        nameof(Symbol), typeof(Wpf.Ui.Controls.SymbolRegular), typeof(ResourceRow), new PropertyMetadata(Wpf.Ui.Controls.SymbolRegular.Empty, (d, _) => ((ResourceRow)d).Build()));

    public Wpf.Ui.Controls.SymbolRegular Symbol { get => (Wpf.Ui.Controls.SymbolRegular)GetValue(SymbolProperty); set => SetValue(SymbolProperty, value); }

    public ResourceRow() => Build();

    private void Build()
    {
        var icon = new Wpf.Ui.Controls.SymbolIcon { Symbol = Symbol, FontSize = 24, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        icon.SetResourceReference(Control.ForegroundProperty, "Zs.Success");
        var caption = new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
        caption.SetResourceReference(TextBlock.ForegroundProperty, "Zs.TextSecondary");
        caption.SetBinding(TextBlock.TextProperty, new Binding(nameof(CardViewModel.Caption)));
        var title = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        title.SetBinding(TextBlock.TextProperty, new Binding(nameof(CardViewModel.Title)));
        var texts = new StackPanel();
        texts.Children.Add(caption);
        texts.Children.Add(title);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(icon);
        row.Children.Add(texts);
        Content = row;
    }
}
