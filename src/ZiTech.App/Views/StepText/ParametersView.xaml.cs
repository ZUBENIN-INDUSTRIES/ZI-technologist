using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace ZiTech.App.Views.StepText;

/// <summary>Таблица «Параметры». Ctrl+Del — удалить выбранный объект, Enter/двойной щелчок по значению — правка.</summary>
public partial class ParametersView : UserControl, IDisposable
{
    public ParametersView(ParametersViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        List.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Delete && Keyboard.Modifiers == ModifierKeys.Control && vm.Selected is { } r)
            {
                e.Handled = true;
                vm.RemoveCommand.Execute(r);
            }
        };
        List.MouseDoubleClick += (_, e) =>
        {
            if (e.OriginalSource is TextBlock { DataContext: ParamRow row }) vm.EditCommand.Execute(row);
        };
    }

    public ParametersViewModel ViewModel => (ParametersViewModel)DataContext;

    public void Dispose() => ViewModel.Dispose();
}

/// <summary>!bool.</summary>
public sealed class Not : IValueConverter
{
    public static readonly Not Instance = new();
    public object Convert(object value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
}
