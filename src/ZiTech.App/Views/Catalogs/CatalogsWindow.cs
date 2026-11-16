using System.Windows;
using System.Windows.Controls;
using Wpf.Ui.Controls;
using ZiTech.App.UI.Effects;

namespace ZiTech.App.Views.Catalogs;

/// <summary>Окно «Справочники» (кнопка «Сервис → Справочники»): тот же <see cref="CatalogsView"/>, что был вкладкой.</summary>
public sealed class CatalogsWindow : FluentWindow
{
    public CatalogsWindow(CatalogsViewModel vm)
    {
        Model = vm;
        Title = "Справочники";
        Width = 1180;
        Height = 720;
        MinWidth = 760;
        MinHeight = 420;
        ExtendsContentIntoTitleBar = true;
        WindowBackdropType = WindowBackdropType.None;
        WindowCornerPreference = WindowCornerPreference.Round;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = true;
        this.Themed(BackgroundProperty, "Zs.Window").Themed(ForegroundProperty, "Zs.Text");
        if (TryFindResource("Zs.Font") is System.Windows.Media.FontFamily font) FontFamily = font;
        SetResourceReference(FontSizeProperty, "ControlContentThemeFontSize");

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var title = new System.Windows.Controls.TextBlock
        {
            Text = "Справочники", Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold,
        };
        grid.Children.Add(new TitleBar { Height = 36, Header = title });
        var view = new CatalogsView(vm);
        Grid.SetRow(view, 1);
        grid.Children.Add(view);
        Content = grid;
    }

    /// <summary>Модель окна (раздел выбирается снаружи — «Шаблоны перехода»).</summary>
    public CatalogsViewModel Model { get; }
}
