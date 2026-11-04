using System.IO;
using System.Windows;
using System.Windows.Controls;
using ZiTech.App.Shell;
using ZiTech.App.UI.Controls;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Document;
using ZiTech.App.Views.Documents;
using ZiTech.App.Views.Technology;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Documents;
using ZiTech.Storage;

namespace ZiTech.App.Tests.Screens;

/// <summary>Ровные экраны (T06): текст технологии без исключённых из МК операций, один предпросмотр, вкладки перехода, колонки.</summary>
[Collection(WpfCollection.Name)]
public sealed class ScreensTests(WpfApp wpf) : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-screens-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private static TechProcess TwoOperations(out Operation first, out Operation second)
    {
        var p = TechProcess.CreateNew();
        first = new Operation { Number = "010", Name = "Токарная", Children = { new Step { Number = "1", Text = new RichText("Точить поверхность") } } };
        second = new Operation { Number = "020", Name = "Фрезерная", Children = { new Step { Number = "1", Text = new RichText("Фрезеровать паз") } } };
        p.Children.Add(first);
        p.Children.Add(second);
        return p;
    }

    [Fact]
    public void Technology_text_skips_operations_excluded_from_route_card()
    {
        var p = TwoOperations(out var first, out var second);
        var all = TechnologyText.Build(p, p);
        Assert.Contains(all, l => l.Text.Contains("Фрезерная"));

        p.Cards.Cards.First(c => c.FormId == FormIds.RouteCard).ExcludedOperations.Add(second.Id);

        var lines = TechnologyText.Build(p, p);
        Assert.Contains(lines, l => l.Text.Contains("Токарная"));
        Assert.DoesNotContain(lines, l => l.Text.Contains("Фрезерная") || l.Text.Contains("Фрезеровать"));
        Assert.Empty(TechnologyText.Build(p, second));          // выбранная исключённая операция — пусто, а не чужой текст
    }

    [Fact]
    public void Hidden_right_panel_builds_no_second_preview()
    {
        wpf.Run(() =>
        {
            Directory.CreateDirectory(_dir);
            var settings = AppSettings.Load(Path.Combine(_dir, "settings.json"));
            using var autosave = new AutosaveService(Path.Combine(_dir, "Recovery"));
            var shell = new MainViewModel(settings, new RecentFiles(settings), autosave, [], new ConfirmDialogs(), Path.Combine(_dir, "Locks"));
            shell.RightPanelVisible = false;
            var doc = shell.NewDocument();
            var hub = new PreviewHub();
            var parts = new DocumentViewParts(new StubNavigator(), [new PreviewTabProvider(settings, hub)], [],
                [new PreviewPanelProvider(settings, hub)]);

            using var view = new DocumentView(doc, shell, parts);
            var host = new Window { Content = view, Width = 1200, Height = 700 };
            host.Show();
            try
            {
                host.UpdateLayout();
                Assert.Equal(1, hub.CountFor(doc));             // вкладка есть, скрытая панель — нет

                shell.RightPanelVisible = true;
                host.UpdateLayout();
                Assert.Equal(2, hub.CountFor(doc));             // панель строится при первом показе
            }
            finally { host.Close(); }
            doc.Dispose();
        });
    }

    [Fact]
    public void Step_tabs_lead_with_text_tooling_modes_norm_sketches()
    {
        var tabs = new[] { "attributes", "step.text", "step.tooling", "step.modes", "step.params", "source.data", "norm", "step.sketches", "technology.text" }
            .Select(id => (IEditorTabProvider)new FakeTab(id)).ToList();

        var ordered = DocumentView.OrderFor(new Step(), tabs).Select(t => t.Id).ToList();
        Assert.Equal(["step.text", "step.tooling", "step.modes", "norm", "step.sketches"], ordered.Take(5));
        Assert.Equal(tabs.Count, ordered.Count);

        Assert.Equal(tabs.Select(t => t.Id), DocumentView.OrderFor(new Operation(), tabs).Select(t => t.Id));   // у других объектов — как были
    }

    [Fact]
    public void Tab_strip_with_visible_limit_moves_the_rest_to_more()
    {
        wpf.Run(() =>
        {
            var tabs = new TabControl { Style = (Style)Application.Current.FindResource("ZsPanelTabs"), Width = 1200, Height = 200 };
            PanelTabStrip.SetVisibleLimit(tabs, 5);
            for (var i = 0; i < 8; i++) tabs.Items.Add(new TabItem { Header = "Вкладка " + i, Content = new TextBlock() });
            tabs.SelectedIndex = 0;
            var host = new Window { Content = tabs, Width = 1300, Height = 300 };
            host.Show();
            try
            {
                host.UpdateLayout();
                var visible = tabs.Items.Cast<TabItem>().Count(t => !PanelTabStrip.GetIsOverflow(t));
                Assert.Equal(5, visible);
            }
            finally { host.Close(); }
        });
    }

    [Fact]
    public void Columns_panel_is_one_column_when_narrow_and_two_when_wide()
    {
        wpf.Run(() =>
        {
            var panel = new ColumnsPanel { MinColumnWidth = 400, Gap = 16, Balanced = true };
            for (var i = 0; i < 4; i++) panel.Children.Add(new Border { Height = 30 });

            panel.Measure(new Size(700, double.PositiveInfinity));
            panel.Arrange(new Rect(0, 0, 700, panel.DesiredSize.Height));
            Assert.Equal(1, panel.Columns);
            Assert.Equal(120, panel.DesiredSize.Height);

            panel.Measure(new Size(900, double.PositiveInfinity));
            panel.Arrange(new Rect(0, 0, 900, panel.DesiredSize.Height));
            Assert.Equal(2, panel.Columns);
            Assert.Equal(60, panel.DesiredSize.Height);
            var width = ((FrameworkElement)panel.Children[0]).ActualWidth;
            Assert.Equal((900 - 16) / 2.0, width);
        });
    }

    private sealed class StubNavigator : INavigatorProvider
    {
        public FrameworkElement Create(DocumentViewModel document, IShell shell) => new Border();
    }

    private sealed class FakeTab(string id) : IEditorTabProvider
    {
        public string Id => id;
        public string Title => id;
        public int Order => 0;
        public bool AppliesTo(object target) => true;
        public FrameworkElement Create(EditorContext context) => new Border();
    }
}
