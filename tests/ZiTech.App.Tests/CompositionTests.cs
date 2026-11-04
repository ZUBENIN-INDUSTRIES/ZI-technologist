using System.IO;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Catalogs;
using ZiTech.App.Views.Editors;
using ZiTech.Catalogs;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Tests;

/// <summary>Состав DI как в App.ConfigureServices: навигатор, затем расчёты (заменяет operation.info).</summary>
[Collection(WpfCollection.Name)]
public sealed class CompositionTests(WpfApp wpf) : IDisposable
{
    private readonly DocumentViewModel _doc = new(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
    public void Dispose() => _doc.Dispose();

    [Fact]
    public void Attributes_with_navigator_and_calc_see_catalog_picker_and_resources_tab()
    {
        var op = new Operation { Name = "Токарная" };
        op.Equipment.Add(new Equipment { Name = "ст" });
        op.Tooling.Add(new Tooling { Kind = ToolingKind.CuttingTool, Name = "рез" });
        _doc.Execute(ProcessOps.AddOperation(op));

        var services = new ServiceCollection();
        services.AddSingleton<IShell>(new FakeShellStub());
        services.AddSingleton<ICatalogPicker>(new FakeCatalogPicker(null));
        services.AddAttributes();
        ZiTech.App.Views.Navigator.NavigatorModule.AddNavigator(services);
        services.AddCalcUi();
        using var sp = services.BuildServiceProvider();
        var tabs = ProviderSet.EditorTabs(sp.GetServices<IEditorTabProvider>(), op);
        Assert.Equal("attributes", tabs[0].Id);
        Assert.DoesNotContain(tabs, t => t.Id == "operation.resources");      // вкладки «Ресурсы» нет — всё в карточке операции

        wpf.Run(() =>
        {
            var view = (ZiTech.App.Views.Attributes.AttributeGrid)tabs[0].Create(new EditorContext(_doc, op, new FakeShellStub()));
            var host = new System.Windows.Window { Content = view, Width = 900, Height = 700 };
            host.Show();
            try
            {
                host.UpdateLayout();
                Assert.NotNull(view.CatalogButton("operation.name"));          // кнопка справочника видна
                Assert.Equal("ст", view.Editor("equipment.name")!.Text);       // ресурсы операции — в её атрибутах
                Assert.Equal("рез", view.Editor("tooling.name")!.Text);
            }
            finally { host.Close(); (view.DataContext as IDisposable)?.Dispose(); }
        });
    }

    [Fact]
    public void Settings_path_puts_catalogs_db_next_to_settings_file()
    {
        var dir = Path.Combine(Path.GetTempPath(), "zitech-cat-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var services = new ServiceCollection();
            App.ConfigureServices(services, Path.Combine(dir, "settings.json"));
            using (var sp = services.BuildServiceProvider())
                sp.GetRequiredService<ICatalogStore>().Groups(CatalogKind.Equipment);   // только чтение: база создаётся пустой
            Assert.True(File.Exists(Path.Combine(dir, "catalogs.db")));
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    [Fact]
    public void Full_composition_ribbon_has_all_tabs_with_calc_help_and_preview_buttons()
    {
        var dir = Path.Combine(Path.GetTempPath(), "zitech-comp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            IReadOnlyList<RibbonTabModel> ribbon = [];
            IReadOnlyList<RibbonItem> keys = [];
            wpf.Run(() =>
            {
                var services = new ServiceCollection();
                App.ConfigureServices(services, Path.Combine(dir, "settings.json"));
                using var sp = services.BuildServiceProvider();
                ribbon = RibbonModel.Build(sp.GetServices<IRibbonContributor>());
                keys = RibbonModel.KeyOnly(sp.GetServices<IRibbonContributor>());
            });
            Assert.Equal(RibbonTabs.Order, ribbon.Select(t => t.Name));

            RibbonItem Item(string tab, string id) =>
                ribbon.Single(t => t.Name == tab).Groups.SelectMany(g => g.Items).Single(i => i.Id == id);
            Item(RibbonTabs.Process, "calc.blank");
            Item(RibbonTabs.Process, "process.recalcAll");
            Item(RibbonTabs.Service, "help.about");
            // «Предпросмотр» не повторяет вкладку «Предпросмотр карт»: на ленте нет, F5 — только клавиша
            Assert.DoesNotContain(ribbon.SelectMany(t => t.Groups).SelectMany(g => g.Items), i => i.Id == "documents.preview");
            Assert.Equal(System.Windows.Input.Key.F5, keys.Single(i => i.Id == "documents.preview").Gesture?.Key);
            Assert.DoesNotContain(ribbon.SelectMany(t => t.Groups).SelectMany(g => g.Items), i => i.Label.Contains("Timeline"));
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    [Fact]
    public void Full_composition_has_window_parts_of_mockup()
    {
        var dir = Path.Combine(Path.GetTempPath(), "zitech-parts-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            wpf.Run(() =>
            {
                var services = new ServiceCollection();
                App.ConfigureServices(services, Path.Combine(dir, "settings.json"));
                using var sp = services.BuildServiceProvider();
                var bottom = ProviderSet.Resolve(sp.GetServices<IBottomPanelProvider>(), p => p.Id, p => p.Order).Select(p => p.Id);
                Assert.Equal(["check.panel", "messages", "kompas.link"], bottom);
                var tabs = sp.GetServices<IEditorTabProvider>().Select(p => p.Id).ToList();
                Assert.Contains("technology.text", tabs);
                Assert.Contains("documents.preview.tab", tabs);
                Assert.Equal(["context.operation", "context.step", "context.resource", "context.material"],
                    RibbonModel.ContextTabs(sp.GetServices<IRibbonContextContributor>()).Select(t => t.Id));
                // «Операция» без кнопок не строится
                Assert.Equal(3, RibbonModel.BuildContext(sp.GetServices<IRibbonContributor>(), RibbonModel.ContextTabs(sp.GetServices<IRibbonContextContributor>())).Count);
                Assert.Equal(5, sp.GetServices<ISidebarItemProvider>().Select(p => p.Id).Distinct().Count());
                Assert.NotNull(sp.GetService<IGlobalSearch>());
            });
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    [Fact]
    public void Home_has_no_timeline_import_button_even_with_tdoc_importer()
    {
        var dir = Path.Combine(Path.GetTempPath(), "zitech-home-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            wpf.Run(() =>
            {
                var settings = AppSettings.Load(Path.Combine(dir, "settings.json"));
                var recent = new RecentFiles(settings);
                using var autosave = new AutosaveService(Path.Combine(dir, "Recovery"));
                var shell = new MainViewModel(settings, recent, autosave, [new FakeImporter()], new ConfirmDialogs(), Path.Combine(dir, "Locks"));
                var home = new ZiTech.App.Views.Home.HomeView(shell, recent, [new FakeImporter()]);
                var host = new System.Windows.Window { Content = home, Width = 900, Height = 600 };
                host.Show();
                try
                {
                    host.UpdateLayout();
                    var labels = Descendants(home).OfType<System.Windows.Controls.ContentControl>().Select(c => c.Content as string ?? "")
                        .Concat(Descendants(home).OfType<System.Windows.Controls.TextBlock>().Select(t => t.Text)).ToList();
                    Assert.DoesNotContain("Открыть", labels);   // «Создать/Открыть» — только в панели быстрого доступа (история 13a)
                    Assert.Contains("Последние технологические процессы", labels);
                    Assert.DoesNotContain(labels, l => l.Contains("Timeline", StringComparison.OrdinalIgnoreCase));
                }
                finally { host.Close(); }
            });
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    private static IEnumerable<System.Windows.DependencyObject> Descendants(System.Windows.DependencyObject root)
    {
        yield return root;
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var d in Descendants(System.Windows.Media.VisualTreeHelper.GetChild(root, i))) yield return d;
    }
}
