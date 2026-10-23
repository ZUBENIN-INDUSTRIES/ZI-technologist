using System.Windows;
using System.Windows.Controls;

namespace ZiTech.App.Views.Catalogs;

/// <summary>Окно «Справочники» (служебная вкладка). Вся логика — в <see cref="CatalogsViewModel"/>.</summary>
public partial class CatalogsView : UserControl
{
    public CatalogsView(CatalogsViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
    }

    private void OnTreeSelected(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        // TreeView.SelectedItem не привязывается — переносим выбор в модель вручную.
        if (DataContext is CatalogsViewModel vm && e.NewValue is GroupNode node && !ReferenceEquals(vm.SelectedGroup, node))
            vm.SelectedGroup = node;
    }
}
