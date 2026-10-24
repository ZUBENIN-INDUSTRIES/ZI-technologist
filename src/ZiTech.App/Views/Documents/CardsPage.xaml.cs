using System.Windows;
using System.Windows.Controls;

namespace ZiTech.App.Views.Documents;

/// <summary>Подвкладка «Карты»: список карт, параметры комплекта и выбранной карты.</summary>
public partial class CardsPage : UserControl
{
    public CardsPage()
    {
        InitializeComponent();
        // Списки выбора заполняются один раз; значения привязаны по индексу.
        KindBox.ItemsSource = CardDetailsViewModel.DocumentKinds;
        DimBox.ItemsSource = CardDetailsViewModel.DimensionPrintNames;
        DocBox.ItemsSource = CardDetailsViewModel.DocColumnNames;
        ToolBox.ItemsSource = CardDetailsViewModel.ToolingPrintNames;
    }

    private CardsViewModel Vm => (CardsViewModel)DataContext;

    private void OnAdd(object sender, RoutedEventArgs e) => Vm.AddFromDialog();
    private void OnUp(object sender, RoutedEventArgs e) => Vm.MoveSelected(-1);
    private void OnDown(object sender, RoutedEventArgs e) => Vm.MoveSelected(1);
    private void OnRemove(object sender, RoutedEventArgs e) => Vm.RemoveSelected();
    private void OnGenerate(object sender, RoutedEventArgs e) => Vm.Generate?.Invoke();
}
