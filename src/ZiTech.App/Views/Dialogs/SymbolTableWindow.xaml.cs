using System.Windows;
using System.Windows.Input;
using Wpf.Ui.Controls;

namespace ZiTech.App.Views.Dialogs;

/// <summary>
/// Таблица символов (кнопка Ω): щелчок — выбрать, двойной щелчок или «Выбрать» — вставить. Без «Закрыть после выбора»
/// окно остаётся открытым и вставляет каждый выбранный символ через <see cref="Chosen"/>.
/// </summary>
public partial class SymbolTableWindow : FluentWindow
{
    private readonly SymbolTableViewModel _vm;

    public SymbolTableWindow(SymbolTableViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
    }

    /// <summary>Символ выбран (вставить в текст).</summary>
    public event Action<string>? Chosen;

    /// <summary>Последний выбранный символ (после закрытия с «Выбрать»).</summary>
    public string? Result { get; private set; }

    private void OnCell(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: string s }) _vm.Selected = s;
    }

    private void OnCellDouble(object sender, MouseButtonEventArgs e)
    {
        OnCell(sender, e);
        Choose();
    }

    private void OnChoose(object sender, RoutedEventArgs e) => Choose();

    private void Choose()
    {
        Result = _vm.Selected;
        Chosen?.Invoke(_vm.Selected);
        if (_vm.CloseAfterSelect) DialogResult = true;
    }
}
