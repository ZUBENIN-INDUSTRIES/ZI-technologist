using System.Windows;
using System.Windows.Controls;
using Wpf.Ui.Controls;
using ZiTech.App.UI.Effects;

namespace ZiTech.App.UI.Dialogs;

/// <summary>Окно сообщения/вопроса в стиле программы с русскими кнопками (системный MessageBox подписывает кнопки языком ОС).</summary>
public partial class MessageDialog : FluentWindow
{
    private int _result = -1;

    private MessageDialog() => InitializeComponent();

    /// <summary>
    /// Показать окно; возвращает индекс нажатой кнопки или <paramref name="cancelIndex"/> при закрытии крестиком/Esc.
    /// Кнопка 0 — основная (акцентная, Enter).
    /// </summary>
    public static int Show(Window? owner, string title, string text, SymbolRegular icon, IReadOnlyList<string> buttons, int cancelIndex)
    {
        var d = new MessageDialog { Title = title };
        d.TitleText.Text = title;
        d.BodyText.Text = text;
        d.KindIcon.Symbol = icon;
        d.KindIcon.SetResourceReference(ForegroundProperty, icon switch
        {
            SymbolRegular.ErrorCircle24 => "Zs.Error",
            SymbolRegular.Warning24 => "Zs.Warning",
            _ => "Zs.Accent",
        });
        for (var i = 0; i < buttons.Count; i++)
        {
            var index = i;
            var b = new System.Windows.Controls.Button
            {
                Content = buttons[i],
                MinWidth = 96,
                Height = 34,
                Margin = new Thickness(8, 0, 0, 0),
                IsDefault = i == 0,
                IsCancel = i == cancelIndex,
            };
            if (i == 0) b.Style = (Style)d.FindResource("ZsPrimaryButton");
            b.Click += (_, _) => { d._result = index; d.Close(); };
            d.Buttons.Children.Add(b);
        }
        if (owner is { IsVisible: true }) d.Owner = owner;
        else d.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        d.ShowDialog();
        return d._result < 0 ? cancelIndex : d._result;
    }
}
