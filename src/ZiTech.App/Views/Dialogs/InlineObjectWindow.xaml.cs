using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Wpf.Ui.Controls;
using ZiTech.Core.Text;
using Button = System.Windows.Controls.Button;
using MenuItem = System.Windows.Controls.MenuItem;
using TextBox = System.Windows.Controls.TextBox;

namespace ZiTech.App.Views.Dialogs;

/// <summary>Окно диалога объекта текста: поля по типу <see cref="InlineDialogViewModel"/>, предпросмотр, ОК/Отмена.</summary>
public partial class InlineObjectWindow : FluentWindow
{
    private readonly InlineDialogViewModel _vm;

    public InlineObjectWindow(InlineDialogViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Loaded += (_, _) =>
        {
            foreach (var box in Descendants<TextBox>(this))
                if (Equals(box.Tag, "symbols")) SymbolMenu.Attach(box);
            // Фокус — в первое поле ввода.
            var first = Descendants<TextBox>(Fields).FirstOrDefault(b => b.IsEnabled && b.IsVisible);
            if (first is not null) { first.Focus(); first.SelectAll(); }
        };
    }

    /// <summary>Результат после ОК.</summary>
    public InlineObject? Result { get; private set; }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        // Поле с фокусом — зафиксировать.
        if (Keyboard.FocusedElement is TextBox tb) tb.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        Result = _vm.Build(out _);
        if (Result is null) return;
        DialogResult = true;
    }

    /// <summary>«Стандартные значения ▾» диалога «Размер»: ряд Ra5…Ra40 → декада → значение.</summary>
    private void OnStandardValues(object sender, RoutedEventArgs e)
    {
        if (_vm is not DimensionDialogViewModel dim || sender is not Button b) return;
        var menu = new ContextMenu { PlacementTarget = b, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (var series in DimensionDialogViewModel.SeriesNames)
        {
            var sItem = new MenuItem { Header = "Ряд " + series };
            foreach (var (decade, values) in DimensionDialogViewModel.SeriesByDecade(series))
            {
                var dItem = new MenuItem { Header = decade };
                foreach (var v in values)
                {
                    var value = v;
                    var item = new MenuItem { Header = InlineObject.Num(v) };
                    item.Click += (_, _) => dim.PickStandard(value);
                    dItem.Items.Add(item);
                }
                sItem.Items.Add(dItem);
            }
            menu.Items.Add(sItem);
        }
        menu.IsOpen = true;
    }

    internal static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T t) yield return t;
            foreach (var d in Descendants<T>(child)) yield return d;
        }
    }
}

/// <summary>bool ↔ !bool для пар переключателей.</summary>
public sealed class InvertBool : IValueConverter
{
    public static readonly InvertBool Instance = new();
    public object Convert(object value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
}

/// <summary>Контекстное меню поля с частыми знаками для размеров (⌀ ⌒ × R ± ° …) и командами буфера.</summary>
public static class SymbolMenu
{
    /// <summary>Частые знаки (кнопка Ω ▾).</summary>
    public static IReadOnlyList<string> Frequent { get; } = ["⌀", "±", "°", "×", "R", "⌒", "≤", "≥", "~", "∠", "□"];

    public static void Attach(TextBox box)
    {
        var menu = new ContextMenu();
        foreach (var s in Frequent)
        {
            var sym = s;
            var item = new MenuItem { Header = sym };
            item.Click += (_, _) =>
            {
                var at = box.CaretIndex;
                box.SelectedText = sym;
                box.CaretIndex = at + sym.Length;
                box.SelectionLength = 0;
            };
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        menu.Items.Add(new MenuItem { Header = "Вырезать", Command = ApplicationCommands.Cut, CommandTarget = box });
        menu.Items.Add(new MenuItem { Header = "Копировать", Command = ApplicationCommands.Copy, CommandTarget = box });
        menu.Items.Add(new MenuItem { Header = "Вставить", Command = ApplicationCommands.Paste, CommandTarget = box });
        box.ContextMenu = menu;
        box.ToolTip = "Правая кнопка — знаки ⌀ ± ° × R …";
    }
}
