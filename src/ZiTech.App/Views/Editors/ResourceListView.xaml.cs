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
        foreach (var entry in vm.AddMenu()) menu.Items.Add(Build(entry));
        menu.IsOpen = true;
    }

    private static MenuItem Build(AddMenuEntry entry)
    {
        var item = new MenuItem { Header = entry.Header };
        if (entry.Children is { } children)
        {
            foreach (var c in children) item.Items.Add(Build(c));
            if (children.Count == 0) item.Items.Add(new MenuItem { Header = "В этом ТП ещё ничего нет", IsEnabled = false });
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
