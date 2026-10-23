using System.Windows;
using Wpf.Ui.Controls;

namespace ZiTech.App.Views.Catalogs;

/// <summary>Запрос одной строки (название группы).</summary>
public partial class PromptWindow : FluentWindow
{
    private string? _result;

    private PromptWindow() => InitializeComponent();

    /// <summary>Показать окно; null — отмена.</summary>
    public static string? Ask(Window? owner, string title, string label, string initial)
    {
        var w = new PromptWindow { Title = title };
        w.TitleText.Text = title;
        w.LabelText.Text = label;
        w.Input.Text = initial;
        if (owner is { IsVisible: true }) w.Owner = owner;
        else w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        w.Loaded += (_, _) => { w.Input.Focus(); w.Input.SelectAll(); };
        w.ShowDialog();
        return w._result;
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        _result = Input.Text;
        Close();
    }
}
