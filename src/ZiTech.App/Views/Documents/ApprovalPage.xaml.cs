using System.Windows;
using System.Windows.Controls;

namespace ZiTech.App.Views.Documents;

/// <summary>Подвкладка «Лист согласования».</summary>
public partial class ApprovalPage : UserControl
{
    public ApprovalPage()
    {
        InitializeComponent();
        ModeBox.ItemsSource = new[] { "Как в ТП", "Своя" };
    }

    private ApprovalViewModel Vm => (ApprovalViewModel)DataContext;
    private static SignatureRowViewModel? Row(object sender) => (sender as FrameworkElement)?.DataContext as SignatureRowViewModel;

    private void OnToday(object sender, RoutedEventArgs e)
    {
        if (Row(sender) is { } r) r.Date = DateTime.Today;
    }

    private void OnClear(object sender, RoutedEventArgs e)
    {
        if (Row(sender) is { } r) r.Date = null;
    }

    private void OnRemove(object sender, RoutedEventArgs e)
    {
        if (Row(sender) is { } r) Vm.Remove(r);
    }

    private void OnAddRole(object sender, RoutedEventArgs e) => Vm.AddRole();
}
