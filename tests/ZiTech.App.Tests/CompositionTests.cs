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
        services.AddSingleton<ICatalogSuggest>(new ListSuggest());
        services.AddAttributes();
        ZiTech.App.Views.Navigator.NavigatorModule.AddNavigator(services);
        services.AddCalcUi();
        using var sp = services.BuildServiceProvider();
        var tabs = ProviderSet.EditorTabs(sp.GetServices<IEditorTabProvider>(), op);
        Assert.Equal(["attributes", "operation.resources"], tabs.Take(2).Select(t => t.Id));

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

            var resources = tabs[1].Create(new EditorContext(_doc, op, new FakeShellStub()));
            var vm = Assert.IsType<OperationResourcesViewModel>(resources.DataContext);
            Assert.Equal("ст", vm.EquipmentList.Cards.Single().Title);
            vm.Dispose();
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
            wpf.Run(() =>
            {
                var services = new ServiceCollection();
                App.ConfigureServices(services, Path.Combine(dir, "settings.json"));
                using var sp = services.BuildServiceProvider();
                ribbon = RibbonModel.Build(sp.GetServices<IRibbonContributor>());
            });
            Assert.Equal(RibbonTabs.Order, ribbon.Select(t => t.Name));

            RibbonItem Item(string tab, string id) =>
                ribbon.Single(t => t.Name == tab).Groups.SelectMany(g => g.Items).Single(i => i.Id == id);
            Item(RibbonTabs.Calculations, "calc.modes");
            Item(RibbonTabs.Calculations, "calc.norm");
            Item(RibbonTabs.Help, "help.about");
            var preview = Item(RibbonTabs.Documents, "documents.preview");
            Assert.Equal(System.Windows.Input.Key.F5, preview.Gesture?.Key);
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
                Assert.Equal(4, RibbonModel.BuildContext(sp.GetServices<IRibbonContributor>(), RibbonModel.ContextTabs(sp.GetServices<IRibbonContextContributor>())).Count);
                Assert.Equal(6, sp.GetServices<ISidebarItemProvider>().Select(p => p.Id).Distinct().Count());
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
                    Assert.Contains("Открыть", labels);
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

    private sealed class ListSuggest : ICatalogSuggest
    {
        public IReadOnlyList<string> Suggest(CatalogKind kind, string text, IEnumerable<string>? fromProcess = null, int limit = 10) =>
            kind == CatalogKind.Equipment ? ["Станок из справочника"] : ["Инструмент из справочника"];

        public IDisposable Attach(System.Windows.Controls.TextBox box, CatalogKind kind, Func<IEnumerable<string>>? fromProcess = null,
            Action<CatalogItem>? picked = null) => new Nop();

        private sealed class Nop : IDisposable { public void Dispose() { } }
    }
}
