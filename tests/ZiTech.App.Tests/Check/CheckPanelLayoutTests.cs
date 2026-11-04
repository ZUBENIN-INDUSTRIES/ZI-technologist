using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Check;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Tests.Check;

/// <summary>Нижняя панель «Проверка ТП»: прокрутка списка замечаний доходит до конца — последняя строка видна целиком.</summary>
[Collection(WpfCollection.Name)]
public sealed class CheckPanelLayoutTests(WpfApp wpf) : IDisposable
{
    private readonly string _dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "zitech-check-" + Guid.NewGuid().ToString("N"))).FullName;
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    private static IEnumerable<DependencyObject> Walk(DependencyObject root)
    {
        yield return root;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var d in Walk(VisualTreeHelper.GetChild(root, i))) yield return d;
    }

    [Theory]
    [InlineData(150)]
    [InlineData(187)]
    [InlineData(230)]
    public void Last_issue_is_fully_visible_after_scrolling_to_the_end(double height)
    {
        wpf.Run(() =>
        {
            using var doc = new DocumentViewModel(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
            var root = new CheckPanelProvider().Create(new PanelContext(doc, null!, _ => { }));
            var window = new Window { Content = root, Width = 700, Height = height, Left = -20000, ShowActivated = false };
            window.Show();
            try
            {
                window.UpdateLayout();
                var list = Walk(root).OfType<ListBox>().Single();
                Assert.True(list.Items.Count >= 3, "новый ТП должен давать несколько замечаний");
                var scroll = Walk(list).OfType<ScrollViewer>().First();
                scroll.ScrollToEnd();
                window.UpdateLayout();
                var last = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(list.Items.Count - 1);
                Assert.NotNull(last);
                var bottom = last.TransformToAncestor(scroll).TransformBounds(new Rect(0, 0, last.ActualWidth, last.ActualHeight)).Bottom;
                Assert.True(bottom <= scroll.ActualHeight + 0.5, $"последняя строка до {bottom:0.#}, видно {scroll.ActualHeight:0.#}");
                // Однострочное замечание — строка высотой с совет (28), а не 47 px: в панель по умолчанию помещается больше строк.
                Assert.True(last.ActualHeight <= CheckPanelProvider.AdviceRowHeight + 4, $"строка замечания {last.ActualHeight:0.#} px");
            }
            finally { window.Close(); }
        });
    }

    /// <summary>В окне 1152×720 и 1440×900: список замечаний не уходит под подсказочный маршрут — прокрутка до конца показывает последнюю строку.</summary>
    [Theory]
    [InlineData(1152, 720)]
    [InlineData(1440, 900)]
    public void In_main_window_last_issue_is_visible_after_scrolling_to_the_end(double width, double height)
    {
        wpf.Run(() =>
        {
            var services = new ServiceCollection();
            App.ConfigureServices(services, Path.Combine(_dir, "settings.json"));
            using var sp = services.BuildServiceProvider();
            var window = sp.GetRequiredService<MainWindow>();
            window.Left = -20000;
            window.ShowActivated = false;
            window.Width = width;
            window.Height = height;
            window.Show();
            try
            {
                var vm = sp.GetRequiredService<MainViewModel>();
                vm.NewDocument();
                ListBox? Find() => Walk(window).OfType<ListBox>().FirstOrDefault(l => l.ToolTip is string t && t.StartsWith("Двойной щелчок", StringComparison.Ordinal));
                WpfApp.PumpUntil(() => Find() is { Items.Count: > 2 }, TimeSpan.FromSeconds(5));
                window.UpdateLayout();
                var list = Find()!;
                var scroll = Walk(list).OfType<ScrollViewer>().First();
                scroll.ScrollToEnd();
                window.UpdateLayout();
                var last = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(list.Items.Count - 1);
                var host = window.ContentHost;
                var bottom = last.TransformToAncestor(host).TransformBounds(new Rect(0, 0, last.ActualWidth, last.ActualHeight)).Bottom;
                Assert.True(bottom <= host.ActualHeight + 0.5, $"последняя строка до {bottom:0.#}, область документа {host.ActualHeight:0.#}");
                var viewBottom = scroll.TransformToAncestor(host).TransformBounds(new Rect(0, 0, scroll.ActualWidth, scroll.ActualHeight)).Bottom;
                Assert.True(viewBottom <= host.ActualHeight + 0.5, $"список до {viewBottom:0.#}, область документа {host.ActualHeight:0.#}");
            }
            finally { window.Close(); }
        });
    }
}
