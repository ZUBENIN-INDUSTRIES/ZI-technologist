using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.App.UI.Ribbon;
using Button = System.Windows.Controls.Button;

namespace ZiTech.App.Tests.Shell;

/// <summary>
/// Лента на узком окне (1152×720, минимум 960): кнопки ужимаются в малые, а не прячутся за полосой прокрутки,
/// которая перечёркивала подписи групп и обрезала «Пересчитать всё».
/// </summary>
[Collection(WpfCollection.Name)]
public sealed class RibbonFitTests(WpfApp wpf) : IDisposable
{
    private readonly string _dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "zitech-rfit-" + Guid.NewGuid().ToString("N"))).FullName;
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    private static IEnumerable<DependencyObject> Walk(DependencyObject root)
    {
        yield return root;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var d in Walk(VisualTreeHelper.GetChild(root, i))) yield return d;
    }

    /// <summary>Кнопка видна целиком внутри ленты; значок 24 — крупная.</summary>
    private static (bool Inside, bool Large) Place(RibbonBar bar, string name)
    {
        var b = Walk(bar).OfType<Button>().Single(x => x.IsVisible && AutomationProperties.GetName(x) == name);
        var r = b.TransformToAncestor(bar).TransformBounds(new Rect(0, 0, b.ActualWidth, b.ActualHeight));
        var large = Walk(b).OfType<SymbolIcon>().Any(i => i.FontSize >= 24);
        return (r.Left >= 0 && r.Right <= bar.ActualWidth + 0.5 && r.Bottom <= bar.ActualHeight + 0.5, large);
    }

    [Theory]
    [InlineData(1440, true)]
    [InlineData(1152, false)]
    [InlineData(960, false)]
    public void Process_tab_fits_without_scrolling_by_shrinking_buttons(double width, bool large)
    {
        wpf.Run(() =>
        {
            var services = new ServiceCollection();
            App.ConfigureServices(services, Path.Combine(_dir, "settings.json"));
            using var sp = services.BuildServiceProvider();
            var contributors = sp.GetServices<IRibbonContributor>().ToList();
            var contexts = RibbonModel.ContextTabs(sp.GetServices<IRibbonContextContributor>());
            var bar = new RibbonBar(RibbonModel.Build(contributors, contexts), RibbonModel.BuildContext(contributors, contexts));
            var host = new Window { Content = bar, Width = width, Height = 300, Left = -20000, ShowActivated = false };
            host.Show();
            try
            {
                bar.Select(RibbonTabs.Process);
                host.UpdateLayout();
                Assert.DoesNotContain(Walk(bar).OfType<ScrollViewer>(), s => s.ComputedHorizontalScrollBarVisibility == Visibility.Visible);
                foreach (var name in new[] { "Операция", "Комментарий", "Перенумеровать", "Найти", "Заготовка", "Пересчитать всё" })
                {
                    var (inside, _) = Place(bar, name);
                    Assert.True(inside, $"{width}: «{name}» за краем ленты");
                }
                Assert.Equal(large, Place(bar, "Пересчитать всё").Large);
                if (width >= 1440) Assert.True(Place(bar, "Операция").Large);
            }
            finally { host.Close(); }
        });
    }
}
