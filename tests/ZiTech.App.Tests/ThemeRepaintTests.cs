using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.App.UI.Effects;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Check;
using ZiTech.App.Views.Documents;
using ZiTech.Core.Model;
using ZiTech.Core.Validation;
using ZiTech.Documents;
using ZiTech.Storage;

namespace ZiTech.App.Tests;

/// <summary>Цвета, которые рисует код (значки проверки, подсветка предпросмотра), перекрашиваются при смене темы (R01.1).</summary>
[Collection(WpfCollection.Name)]
public sealed class ThemeRepaintTests(WpfApp wpf) : IDisposable
{
    public void Dispose() => wpf.Run(() => Theme.Apply(Application.Current, UiTheme.Dark));

    private static IEnumerable<DependencyObject> Descendants(DependencyObject d)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var c = VisualTreeHelper.GetChild(d, i);
            yield return c;
            foreach (var x in Descendants(c)) yield return x;
        }
    }

    private static Color? ColorOf(Brush? b) => (b as SolidColorBrush)?.Color;

    [Fact]
    public void Open_check_panel_error_icon_takes_error_brush_of_new_theme()
    {
        wpf.Run(() =>
        {
            Theme.Apply(Application.Current, UiTheme.Dark);
            using var doc = new DocumentViewModel(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
            var root = new CheckPanelProvider().Create(new PanelContext(doc, null!, _ => { }));
            var window = new Window { Content = root, Width = 700, Height = 400, Left = -20000, ShowActivated = false };
            window.Show();
            try
            {
                var list = Descendants(root).OfType<ListBox>().First(l => l.ItemsSource is ObservableCollection<IssueRow>);
                ((ObservableCollection<IssueRow>)list.ItemsSource).Insert(0, new IssueRow(new Issue(IssueSeverity.Error, "Ошибка", null)));
                window.UpdateLayout();
                SymbolIcon Icon() => Descendants(list).OfType<SymbolIcon>().First(i => i.Symbol == SymbolRegular.ErrorCircle24);
                Assert.Equal(Palette.Dark.Error, ColorOf(Icon().Foreground));

                Theme.Apply(Application.Current, UiTheme.Light);
                window.UpdateLayout();
                Assert.Equal(Palette.Light.Error, ColorOf(Icon().Foreground));
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void Preview_highlight_is_redrawn_in_accent_of_new_theme()
    {
        wpf.Run(() =>
        {
            Theme.Apply(Application.Current, UiTheme.Dark);
            var id = Guid.NewGuid();
            var page = new ZiTech.Documents.Page(60, 30, [new PText(2, 2, 12, 8, "А01", 10, HAlign.Center, true, 1.0)], "test", null)
            {
                Rows = [new RowInfo(1, "А", "", id)],
            };
            var visual = new PageVisual { Page = page, HighlightIds = new HashSet<Guid> { id } };
            // Своё оформление окна: смена темы не перестраивает шаблон окна, перерисовать лист должен сам PageVisual.
            var window = new Window { Style = new Style(typeof(Window)), Content = visual, Width = 400, Height = 300, Left = -20000, ShowActivated = false };
            window.Show();
            try
            {
                window.UpdateLayout();
                Color? Highlight() => Drawings(VisualTreeHelper.GetDrawing(visual)).OfType<GeometryDrawing>()
                    .Select(g => ColorOf(g.Brush)).FirstOrDefault(c => c is { A: 0x55 });
                var dark = Palette.Dark.Accent;
                Assert.Equal(Color.FromArgb(0x55, dark.R, dark.G, dark.B), Highlight());

                Theme.Apply(Application.Current, UiTheme.Light);
                window.UpdateLayout();
                var light = Palette.Light.Accent;
                Assert.Equal(Color.FromArgb(0x55, light.R, light.G, light.B), Highlight());
            }
            finally { window.Close(); }
        });
    }

    private static IEnumerable<Drawing> Drawings(Drawing? d)
    {
        if (d is null) yield break;
        yield return d;
        if (d is DrawingGroup g)
            foreach (var c in g.Children)
                foreach (var x in Drawings(c)) yield return x;
    }
}
