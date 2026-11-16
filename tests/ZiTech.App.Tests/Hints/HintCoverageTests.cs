using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.UI.Hints;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Document;
using ZiTech.Core.Model;

namespace ZiTech.App.Tests.Hints;

/// <summary>Подсказки есть у всех кнопок и полей главного окна, всех вкладок редакторов и панелей (R02, R03, G03).</summary>
[Collection(WpfCollection.Name)]
public sealed class HintCoverageTests(WpfApp wpf) : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-hcov-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    private sealed class QuietDialogs : IDialogService
    {
        public SaveChoice AskSave(string documentTitle) => SaveChoice.Discard;
        public bool Confirm(string text, string title = "") => true;
        public void Info(string text, string title = "") { }
        public void Error(string text, string title = "") { }
        public string? OpenFile(string filter, string? initialFolder = null) => null;
        public string? SaveFile(string filter, string defaultName, string? initialFolder = null) => null;
    }

    [Fact]
    public void Group_action_menu_items_have_hint_keys_with_texts()
    {
        var op = new Operation { Name = "Токарная" };
        var other = new Operation { Name = "Фрезерная", Tooling = { new Tooling { Kind = ToolingKind.CuttingTool, Name = "Фреза" } } };
        using var doc = new DocumentViewModel(TechProcess.CreateNew(), new ZiTech.Storage.ZitAssets(), null, null, null);
        doc.Execute(ZiTech.Core.Ops.ResourceOps.Add(doc.Process.Children, (ProcessNode)other));
        doc.Execute(ZiTech.Core.Ops.ResourceOps.Add(doc.Process.Children, (ProcessNode)op));
        var group = new ZiTech.App.Views.Attributes.OperationAttributeSource().Build(new EditorContext(doc, op, new ZiTech.App.Tests.FakeShellStub()))
            .Single(g => g.Key == "tooling");
        var missing = new List<string>();
        wpf.Run(() =>
        {
            void Visit(ZiTech.App.Views.Attributes.GroupAction a)
            {
                var item = ZiTech.App.Views.Attributes.AttributeGrid.MenuItemOf(a);
                CheckItem(item, missing);
                foreach (var c in a.Menu ?? []) Visit(c);
            }
            foreach (var a in group.Actions.SelectMany(x => x.Menu ?? [])) Visit(a);
        });
        Assert.Empty(missing);
        Assert.Contains(group.Actions[0].Menu!, m => m.Key == "operation.tooling.add.item");
        Assert.Contains(group.Actions[0].Menu!, m => m.Key == "operation.tooling.add.process");
    }

    [Fact]
    public void Add_menus_of_tooling_list_and_process_tree_have_hint_keys_with_texts()
    {
        var step = new Step { Number = "1" };
        var op = new Operation { Number = "005", Name = "Токарная", Children = { step } };
        var other = new Operation
        {
            Number = "010", Name = "Фрезерная",
            Equipment = { new Equipment { Name = "Станок" } }, Workers = { new Worker { Profession = "Фрезеровщик" } },
            Tooling = { new Tooling { Kind = ToolingKind.CuttingTool, Name = "Фреза" } },
        };
        using var doc = new DocumentViewModel(TechProcess.CreateNew(), new ZiTech.Storage.ZitAssets(), null, null, null);
        doc.Execute(ZiTech.Core.Editing.ProcessOps.AddOperation(op));
        doc.Execute(ZiTech.Core.Editing.ProcessOps.AddOperation(other));
        var missing = new List<string>();
        var visited = 0;
        void Visit(MenuItem item)
        {
            visited++;
            CheckItem(item, missing);
            foreach (var c in item.Items.OfType<MenuItem>()) Visit(c);
        }
        wpf.Run(() =>
        {
            // «Добавить ▾» на «Оснащении» перехода и в списке оборудования операции, с подменю «Объекты из ТП ▸»
            using (var tooling = ZiTech.App.Views.Editors.ResourceListViewModel.ForTooling(doc, () => step.Tooling, null, null))
                foreach (var item in ZiTech.App.Views.Editors.ResourceListView.AddMenuItems(tooling)) Visit(item);
            using (var empty = ZiTech.App.Views.Editors.ResourceListViewModel.ForEquipment(
                       new DocumentViewModel(TechProcess.CreateNew(), new ZiTech.Storage.ZitAssets(), null, null, null), new Operation(), null, null))
                foreach (var item in ZiTech.App.Views.Editors.ResourceListView.AddMenuItems(empty)) Visit(item);   // «В этом ТП ещё ничего нет»
            using (var equipment = ZiTech.App.Views.Editors.ResourceListViewModel.ForEquipment(doc, op, null, null))
                foreach (var item in ZiTech.App.Views.Editors.ResourceListView.AddMenuItems(equipment)) Visit(item);
            // «+» на панели дерева ТП: корень, операция (с советом «обычно после …»), переход
            var advisor = new ZiTech.Catalogs.NextOperationAdvisor(new ZiTech.Catalogs.EmbeddedStandardCatalog());
            using var nav = new ZiTech.App.Views.Navigator.ProcessNavigator(doc, new QuietDialogs(), new ZiTech.App.Views.Navigator.NodeClipboard(useSystemClipboard: false), advisor);
            foreach (var target in new object[] { doc.Process, op, step })
            {
                doc.SelectedObject = target;
                foreach (var item in nav.AddItems()) Visit(item);
            }
        });
        Assert.True(visited >= 20, "обойдено пунктов: " + visited);
        Assert.Empty(missing);
    }

    private static void CheckItem(MenuItem item, List<string> missing)
    {
        if (Hint.GetKey(item) is not { Length: > 0 } key) missing.Add("[меню] пункт без Hint.Key: " + item.Header);
        else if (Hint.Describe(item) is null) missing.Add("[меню] нет текста подсказки: " + key);
    }

    [Fact]
    public void Main_window_tabs_panels_and_every_selected_object_have_hints_on_all_buttons_and_fields()
    {
        Directory.CreateDirectory(_dir);
        var missing = new SortedSet<string>(StringComparer.Ordinal);
        wpf.Run(() =>
        {
            var services = new ServiceCollection();
            App.ConfigureServices(services, Path.Combine(_dir, "settings.json"));
            services.AddSingleton<IDialogService, QuietDialogs>();
            using var sp = services.BuildServiceProvider();
            var window = sp.GetRequiredService<MainWindow>();
            window.Left = -20000;
            window.Width = 1500;
            window.Height = 900;
            window.ShowActivated = false;
            window.Show();
            try
            {
                var vm = sp.GetRequiredService<MainViewModel>();
                window.UpdateLayout();
                foreach (var m in HintAudit.Missing(window)) missing.Add("[дом] " + m);   // стартовая страница, лента, боковая панель, строка состояния
                var doc = vm.NewDocument();
                var step = new Step { Number = "1" };
                var machine = new Equipment { Name = "Станок", Model = "16К20" };
                var worker = new Worker { Profession = "Токарь", ProfessionCode = "19149" };
                var op = new Operation { Number = "005", Name = "Токарная", Children = { step } };
                op.Equipment.Add(machine);
                op.Workers.Add(worker);
                var toolings = Enum.GetValues<ToolingKind>().Select(k => new Tooling { Kind = k, Name = "Оснастка " + k }).ToList();
                op.Tooling.AddRange(toolings);
                var material = new MaterialRow { Name = "Сталь", Grade = "45", BlankSize = "50", BlankLength = 100 };
                doc.Process.Source.Materials.Add(material);
                doc.Execute(ZiTech.Core.Ops.ResourceOps.Add(doc.Process.Children, (ProcessNode)op));
                window.UpdateLayout();
                WpfApp.PumpUntil(() => HintAudit.Walk(window).OfType<DocumentView>().Any(), TimeSpan.FromSeconds(5));

                var targets = new List<(string Name, object Target)>
                {
                    ("ТП", doc.Process), ("операция", op), ("переход", step), ("станок", machine), ("рабочий", worker), ("материал", material),
                };
                targets.AddRange(toolings.Select(t => ($"оснастка {t.Kind}", (object)t)));
                foreach (var (name, target) in targets)
                {
                    doc.SelectedObject = target;
                    window.UpdateLayout();
                    WpfApp.PumpUntil(() => false, TimeSpan.FromMilliseconds(60));
                    var found = new SortedSet<string>(StringComparer.Ordinal);
                    HintAudit.VisitTabs(window, found);
                    foreach (var m in found) missing.Add($"[{name}] {m}");
                }

                // служебные вкладки: настройки, справочники, поиск и замена (окно не модальное), нумерация
                var registry = sp.GetRequiredService<RibbonRegistry>();
                foreach (var id in new[] { "service.settings", "service.catalogs" })
                {
                    Assert.True(registry.Execute(id));
                    window.UpdateLayout();
                    WpfApp.PumpUntil(() => false, TimeSpan.FromMilliseconds(150));
                    // Настройки — вкладка главного окна, Справочники — своё окно
                    Window host = id == "service.catalogs"
                        ? Application.Current.Windows.OfType<ZiTech.App.Views.Catalogs.CatalogsWindow>().Single()
                        : window;
                    host.UpdateLayout();
                    var expected = id == "service.settings" ? "settings.save" : "catalogs.addItem";
                    Assert.Contains(HintAudit.Walk(host), o => Hint.GetKey(o) == expected);   // открылось и обойдено
                    var found = new SortedSet<string>(StringComparer.Ordinal);
                    HintAudit.VisitTabs(host, found);
                    foreach (var m in found) missing.Add($"[{id}] {m}");
                    if (host != window) host.Close();
                }
                // диалог нумерации: открывается отдельным окном
                var numbering = new ZiTech.App.Views.Navigator.NumberingDialog(new NumberingSettings());
                numbering.Left = -20000;
                numbering.ShowActivated = false;
                numbering.Show();
                try
                {
                    numbering.UpdateLayout();
                    Assert.Contains(HintAudit.Walk(numbering), o => Hint.GetKey(o) == "numbering.opStart");
                    foreach (var m in HintAudit.Missing(numbering)) missing.Add("[нумерация] " + m);
                }
                finally { numbering.Close(); }
            }
            finally { window.Close(); }
        });
        if (Environment.GetEnvironmentVariable("HINT_DUMP") is { Length: > 0 } dump) File.WriteAllLines(dump, missing);
        Assert.True(missing.Count == 0, Environment.NewLine + string.Join(Environment.NewLine, missing.Take(150)) + Environment.NewLine + $"всего: {missing.Count}");
    }
}
