using System.Windows;
using System.Windows.Input;
using Wpf.Ui.Controls;
using ZiTech.Documents;

namespace ZiTech.App.Views.Documents;

/// <summary>Диалог «Добавить шаблон в комплект»: список шаблонов карт, ОК / Отмена.</summary>
public partial class TemplatePickerWindow : FluentWindow
{
    private string? _result;

    private TemplatePickerWindow()
    {
        InitializeComponent();
        List.ItemsSource = FormCatalog.All;
        List.SelectedIndex = 0;
    }

    /// <summary>Показать окно; null — отмена.</summary>
    public static string? Pick(Window? owner)
    {
        var w = new TemplatePickerWindow();
        if (owner is { IsVisible: true }) w.Owner = owner;
        else w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        w.ShowDialog();
        return w._result;
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        if (List.SelectedItem is not ICardForm form) return;
        _result = form.FormId;
        Close();
    }

    private void OnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (List.SelectedItem is not null) OnOk(sender, e);
    }
}
