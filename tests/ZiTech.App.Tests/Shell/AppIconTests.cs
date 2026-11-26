using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.ViewModels;

namespace ZiTech.App.Tests.Shell;

/// <summary>Иконка программы: ресурс в сборке, значок окна и логотип в заголовке берутся из одного .ico.</summary>
[Collection(WpfCollection.Name)]
public sealed class AppIconTests(WpfApp wpf) : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-icon-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        yield return root;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var d in Descendants(VisualTreeHelper.GetChild(root, i))) yield return d;
    }

    [Fact]
    public void Icon_is_a_resource_of_the_app_assembly()
    {
        wpf.Run(() =>
        {
            var info = Application.GetResourceStream(new Uri("pack://application:,,,/ZI-technologist;component/ZI-technologist.ico"));
            Assert.NotNull(info);
            using var s = info.Stream;
            Assert.True(s.Length > 1000);
        });
    }

    [Fact]
    public void Main_window_has_icon_and_title_bar_logo_uses_it()
    {
        Directory.CreateDirectory(_dir);
        wpf.Run(() =>
        {
            var services = new ServiceCollection();
            App.ConfigureServices(services, Path.Combine(_dir, "settings.json"));
            using var sp = services.BuildServiceProvider();
            var window = sp.GetRequiredService<MainWindow>();
            window.Left = -20000;
            window.ShowActivated = false;
            window.Show();
            try
            {
                window.UpdateLayout();
                Assert.NotNull(window.Icon);
                var logo = Descendants(window).OfType<Image>()
                    .FirstOrDefault(i => AutomationProperties.GetName(i) == "ZI-technologist");
                Assert.NotNull(logo);
                Assert.Equal(16, logo.Width);
                Assert.Equal(16, logo.Height);
                Assert.NotNull(logo.Source);
            }
            finally { window.Close(); }
        });
    }
}
