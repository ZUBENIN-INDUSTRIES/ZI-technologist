using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.UI.Hints;
using ZiTech.App.UI.Ribbon;
using ZiTech.App.ViewModels;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Tests.Shell;

/// <summary>
/// Короткая лента (история 12–15, 18): Файл · Техпроцесс · КОМПАС · Сервис, панель быстрого доступа в заголовке,
/// ни одной команды дважды, ничего из прежней ленты не потеряно, поиск Ctrl+K в строке вкладок, «Компоновки» нет.
/// </summary>
[Collection(WpfCollection.Name)]
public sealed class RibbonLayoutTests(WpfApp wpf) : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-ribbon-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private sealed record Composition(
        IReadOnlyList<RibbonTabModel> Tabs, IReadOnlyList<RibbonContextTabModel> Context, IReadOnlyList<RibbonItem> QuickAccess,
        IReadOnlyList<string> EditorTabs)
    {
        /// <summary>Всё, что видно пользователю: кнопки вкладок, контекстных вкладок, панели быстрого доступа и их меню.</summary>
        public IReadOnlyList<RibbonItem> All =>
            RibbonModel.AllItems(Tabs.SelectMany(t => t.Groups).Concat(Context.SelectMany(c => c.Groups)))
                .Concat(QuickAccess.SelectMany(i => new[] { i }.Concat(i.MenuItems ?? []))).ToList();
    }

    private Composition Compose(Action<IServiceCollection>? extra = null)
    {
        Directory.CreateDirectory(_dir);
        Composition? result = null;
        wpf.Run(() =>
        {
            var services = new ServiceCollection();
            App.ConfigureServices(services, Path.Combine(_dir, "settings.json"));
            extra?.Invoke(services);
            using var sp = services.BuildServiceProvider();
            var contributors = sp.GetServices<IRibbonContributor>().ToList();
            var contexts = RibbonModel.ContextTabs(sp.GetServices<IRibbonContextContributor>());
            result = new Composition(RibbonModel.Build(contributors, contexts), RibbonModel.BuildContext(contributors, contexts),
                RibbonModel.QuickAccess(contributors),
                ProviderSet.Resolve(sp.GetServices<IEditorTabProvider>(), p => p.Id, p => p.Order).Select(p => p.Title).Where(t => t.Length > 0).ToList());
        });
        return result!;
    }

    [Fact]
    public void Tabs_are_file_process_kompas_service_and_quick_access_has_six_commands()
    {
        var c = Compose();
        Assert.Equal(["Файл", "Техпроцесс", "КОМПАС", "Сервис"], RibbonTabs.Order);
        Assert.Equal(RibbonTabs.Order, c.Tabs.Select(t => t.Name));
        Assert.Equal(["file.new", "file.open", "file.save", "edit.undo", "edit.redo", "documents.generate.pdf"], c.QuickAccess.Select(i => i.Id));
        Assert.Equal([Key.N, Key.O, Key.S, Key.Z, Key.Y], c.QuickAccess.Take(5).Select(i => i.Gesture!.Key));
        // «Операция» опустела (эскизы и нормирование — вкладки карточки) и не показывается
        Assert.Equal(["Переход", "Ресурс", "Материал"], c.Context.Select(t => t.Tab.Title));
    }

    /// <summary>
    /// Дубли с точки зрения пользователя: одна и та же кнопка (подпись + значок), одна клавиша или один экземпляр команды
    /// в двух местах ленты / панели быстрого доступа (Id при этом могут быть разными), две кнопки с одной подписью на одной
    /// вкладке («Справочники» с другим значком), и кнопка, повторяющая вкладку редактора
    /// («Эскизы» = вкладка «Эскизы», «Нормирование операции» = «Нормирование», «Предпросмотр» = «Предпросмотр карт»).
    /// </summary>
    private static IReadOnlyList<string> Duplicates(Composition c)
    {
        var all = c.All;
        static string Norm(string label) => label.Trim().TrimEnd('…', '.').ToLowerInvariant();
        IEnumerable<string> Groups<TKey>(Func<RibbonItem, TKey> key, IEqualityComparer<TKey>? cmp = null) where TKey : notnull =>
            all.GroupBy(key, cmp).Where(g => g.Count() > 1).Select(g => string.Join(" = ", g.Select(i => i.Id)));
        return Groups(i => (Norm(i.Label), i.Icon))
            .Concat(Groups<object>(i => i.Command, ReferenceEqualityComparer.Instance))
            .Concat(Groups(i => i.Gesture is { } g ? $"{g.Modifiers}+{g.Key}" : "-" + i.Id))
            .Concat(Groups(i => (i.Tab, Norm(i.Label))))
            // Кнопка с подписью вкладки редактора (или её началом/продолжением) только открывает ту же вкладку;
            // «Комментарий» (process.addComment) добавляет узел, а не открывает вкладку
            .Concat(all.Where(i => i.Id != "context.material.source" && !i.Id.Split('.')[^1].StartsWith("add", StringComparison.Ordinal))
                .SelectMany(i => c.EditorTabs.Where(t => SameTab(Norm(i.Label), Norm(t)))
                .Select(t => $"{i.Id} = вкладка редактора «{t}»")))
            .Distinct().ToList();
    }

    /// <summary>«Нормирование операции» ~ «Нормирование», «Предпросмотр» ~ «Предпросмотр карт»: совпадение или одно — начало другого по словам.</summary>
    private static bool SameTab(string label, string tab) =>
        label == tab || label.StartsWith(tab + " ", StringComparison.Ordinal) || tab.StartsWith(label + " ", StringComparison.Ordinal);

    /// <summary>Модуль кладёт на контекстную «Операция» ту же «Переход», что на «Техпроцесс», — с другим Id и своей командой.</summary>
    private sealed class DuplicatingContributor : IRibbonContributor
    {
        public IEnumerable<RibbonItem> GetItems()
        {
            yield return new RibbonItem(RibbonTabs.ContextOperation, "Операция", "Переход", Wpf.Ui.Controls.SymbolRegular.TextBulletListLtr24,
                new ShellCommand(() => { })) { Id = "context.operation.addStepAgain" };
            yield return new RibbonItem(RibbonTabs.Service, "Программа", "Справочники", Wpf.Ui.Controls.SymbolRegular.BookOpen24,
                new ShellCommand(() => { })) { Id = "service.catalogsAgain" };
            yield return new RibbonItem(RibbonTabs.ContextOperation, "Операция", "Эскизы", Wpf.Ui.Controls.SymbolRegular.Image24,
                new ShellCommand(() => { })) { Id = "context.operation.sketchesAgain" };
            yield return new RibbonItem(RibbonTabs.Process, "Карты", "Предпросмотр", Wpf.Ui.Controls.SymbolRegular.Eye24,
                new ShellCommand(() => { })) { Id = "documents.previewAgain" };
        }
    }

    [Fact]
    public void No_command_is_shown_twice_among_tabs_context_tabs_and_quick_access()
    {
        var c = Compose();
        Assert.Empty(Duplicates(c));
        // Боковой полосы нет: Справочники (окно), Настройки и «Дерево ТП» — на «Сервисе»
        var service = c.Tabs.Single(t => t.Name == RibbonTabs.Service).Groups.SelectMany(g => g.Items).Select(i => i.Id).ToList();
        Assert.Contains("service.catalogs", service);
        Assert.DoesNotContain("service.settings", service);   // окна настроек нет — настройки полями и тумблерами
        Assert.Contains("service.autosave", service);
        Assert.Contains("service.kompasSyncMinutes", service);
        Assert.Contains("view.navigator", service);
        Assert.All(c.All, i => Assert.NotNull(UiHints.Get(i.HintKey!)));
    }

    [Fact]
    public void Duplicate_check_catches_the_same_button_under_another_id_and_a_second_catalogs_button()
    {
        var found = Duplicates(Compose(s => s.AddSingleton<IRibbonContributor, DuplicatingContributor>()));
        Assert.Contains("process.addStep = context.operation.addStepAgain", found);
        Assert.Contains("service.catalogs = service.catalogsAgain", found);
        Assert.Contains("context.operation.sketchesAgain = вкладка редактора «Эскизы»", found);
        Assert.Contains("documents.previewAgain = вкладка редактора «Предпросмотр карт»", found);
    }

    /// <summary>Таблица spec «Лента: что куда»: прежний Id → где он теперь (null — убран как дубль).</summary>
    public static readonly Dictionary<string, string?> Moved = new()
    {
        // Главная → панель быстрого доступа и «Файл»
        ["home.new"] = "file.new", ["home.open"] = "file.open", ["home.save"] = "file.save", ["home.saveAs"] = "file.saveAs",
        ["home.undo"] = "edit.undo", ["home.redo"] = "edit.redo",
        ["home.home"] = null,                                   // вкладка «Домой» в строке документов
        ["file.new"] = "file.new", ["file.open"] = "file.open", ["file.save"] = "file.save", ["file.saveAs"] = "file.saveAs",
        ["file.recent"] = "file.recent", ["file.exit"] = "file.exit",
        ["file.export"] = "documents.generate", ["file.settings"] = null,   // значок «Настройки» боковой панели
        ["search.find"] = "search.find", ["search.replace"] = "search.replace",
        // Техпроцесс — как было
        ["process.addOperation"] = "process.addOperation", ["process.addStep"] = "process.addStep", ["process.addComment"] = "process.addComment",
        ["process.addInstruction"] = "process.addInstruction", ["process.insertAbove"] = "process.insertAbove",
        ["process.up"] = "process.up", ["process.down"] = "process.down", ["process.delete"] = "process.delete",
        ["process.copy"] = "process.copy", ["process.cut"] = "process.cut", ["process.paste"] = "process.paste",
        ["process.renumber"] = "process.renumber",
        ["process.addEquipment"] = "process.addEquipment", ["process.addWorker"] = "process.addWorker", ["process.addTooling"] = "process.addTooling",
        // Вставка → «Переход» → «Символы ▾»
        ["insert.dimension"] = "insert.dimension", ["insert.angle"] = "insert.angle", ["insert.thread"] = "insert.thread",
        ["insert.roughness"] = "insert.roughness", ["insert.formtolerance"] = "insert.formtolerance", ["insert.marker"] = "insert.marker",
        ["insert.quantity"] = "insert.quantity", ["insert.symbol"] = "insert.symbol",
        // Справочники, Расчёты, Документы, КОМПАС, Сервис, Справка
        ["catalogs.open"] = "service.catalogs",                  // «Сервис → Справочники» — окно справочников
        ["catalogs.globalSearch"] = null,                       // поле Ctrl+K в строке вкладок
        ["calc.modes"] = null, ["calc.norm"] = null,   // вкладки редактора «Режимы», «Нормирование»
        ["calc.blank"] = "calc.blank",
        ["documents.generate"] = "documents.generate", ["documents.generate.pdf"] = "documents.generate.pdf",
        ["documents.generate.xlsx"] = "documents.generate.xlsx", ["documents.generate.both"] = "documents.generate.both",
        ["documents.preview"] = null,                           // вкладка редактора «Предпросмотр карт» (F5 работает)
        ["kompas.connect"] = "kompas.connect", ["kompas.takeActive"] = "kompas.takeActive", ["kompas.takeFile"] = "kompas.takeFile",
        ["kompas.open"] = "kompas.open",
        ["service.numbering"] = "service.numbering", ["service.settings"] = null,  // настройки — поля и тумблеры «Сервиса»
        ["service.theme"] = "service.theme",
        ["service.theme.dark"] = "service.theme.dark", ["service.theme.light"] = "service.theme.light",
        ["help.about"] = "help.about", ["help.manual"] = "help.manual",
        // Контекстные — только то, чего нет на «Техпроцесс»
        ["context.operation.addStep"] = "process.addStep", ["context.operation.addOperation"] = "process.addOperation",
        ["context.operation.insertAbove"] = "process.insertAbove", ["context.operation.up"] = "process.up",
        ["context.operation.down"] = "process.down", ["context.operation.delete"] = "process.delete",
        ["context.operation.norm"] = null, ["context.operation.sketches"] = null,   // вкладки «Нормирование», «Эскизы»
        ["context.operation.text"] = null,                      // вкладка редактора «Текст технологии»
        ["context.step.addStep"] = "process.addStep", ["context.step.addComment"] = "process.addComment",
        ["context.step.insertAbove"] = "process.insertAbove", ["context.step.up"] = "process.up", ["context.step.down"] = "process.down",
        ["context.step.delete"] = "process.delete", ["context.step.modes"] = null,   // вкладка «Режимы»
        ["context.step.text"] = null,                           // вкладка редактора «Текст перехода»
        ["context.step.preview"] = null,
        ["context.resource.owner"] = "context.resource.owner", ["context.resource.up"] = "process.up",
        ["context.resource.down"] = "process.down", ["context.resource.delete"] = "process.delete",
        ["context.material.source"] = "context.material.source", ["context.material.up"] = "process.up",
        ["context.material.down"] = "process.down", ["context.material.delete"] = "process.delete",
    };

    [Fact]
    public void Every_old_button_has_a_new_place_or_is_retired_as_a_duplicate()
    {
        var c = Compose();
        var ids = c.All.Select(i => i.Id).ToHashSet();
        var kompasMissing = ids.Contains("kompas.notFound");
        foreach (var (old, now) in Moved)
        {
            if (kompasMissing && old.StartsWith("kompas.")) continue;
            if (now is null) Assert.False(ids.Contains(old), $"{old} должен быть убран");
            else Assert.True(ids.Contains(now), $"{old} → {now}: нет на ленте");
            if (now != old) Assert.False(ids.Contains(old), $"{old} остался на прежнем месте");
        }
        // Переезды по таблице: вкладка/группа
        RibbonItem Find(string id) => c.All.Single(i => i.Id == id);
        Assert.Equal(RibbonTabs.Process, Find("search.find").Tab);
        Assert.Equal((RibbonTabs.Process, "Расчёт"), (Find("calc.blank").Tab, Find("calc.blank").Group));
        Assert.Equal((RibbonTabs.Process, "Расчёт"), (Find("process.recalcAll").Tab, Find("process.recalcAll").Group));
        Assert.Equal(RibbonTabs.Service, Find("help.about").Tab);
        Assert.DoesNotContain("documents.cardSet", ids);                  // «Комплект карт» — вкладка корня ТП в редакторе
        Assert.DoesNotContain("context.operation.advice", ids);           // советы — в «Операция ▾» и в панели проверки
        var symbols = Find("context.step.symbols");
        Assert.Equal(RibbonTabs.ContextStep, symbols.Tab);
        Assert.Equal(8, symbols.MenuItems!.Count);
        Assert.Equal(["Размер", "Шероховатость", "Допуск формы", "Резьба", "Угол"], symbols.MenuItems.Take(5).Select(i => i.Label));
        Assert.DoesNotContain(c.Context, t => t.Tab.Id == RibbonTabs.ContextOperation);
        Assert.Equal(["context.step.calcMode", "context.step.templates", "context.step.symbols"],
            c.Context.Single(t => t.Tab.Id == RibbonTabs.ContextStep).Groups.SelectMany(g => g.Items).Select(i => i.Id));
        var documents = Find("documents.generate");
        Assert.Equal(["documents.generate.xlsx", "documents.generate.both"], documents.MenuItems!.Select(i => i.Id));
        Assert.Equal(RibbonTabs.Process, documents.Tab);
        Assert.Equal("Карты", documents.Group);
        Assert.Equal("Карты", c.Tabs.Single(x => x.Name == RibbonTabs.Process).Groups.Last().Name);
        Assert.Equal(["ribbon.view.navigator", "ribbon.view.workflowGuide", "ribbon.view.rightPanel", "ribbon.view.bottomPanel",
            "ribbon.service.fontSize"],
            c.Tabs.Single(t => t.Name == RibbonTabs.Service).Groups.Single(g => g.Name == "Вид").Items.Select(i => i.HintKey));
    }

    // ── Окно ──

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        yield return root;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var d in Descendants(VisualTreeHelper.GetChild(root, i))) yield return d;
    }

    private void WithWindow(Action<MainWindow, MainViewModel, ServiceProvider> test, Action<string>? prepareSettings = null,
        FakeDialogs? dialogs = null)
    {
        Directory.CreateDirectory(_dir);
        var settingsPath = Path.Combine(_dir, "settings.json");
        prepareSettings?.Invoke(settingsPath);
        wpf.Run(() =>
        {
            var services = new ServiceCollection();
            App.ConfigureServices(services, settingsPath);
            services.AddSingleton<IDialogService>(dialogs ?? new FakeDialogs());
            using var sp = services.BuildServiceProvider();
            var window = sp.GetRequiredService<MainWindow>();
            window.Left = -20000;
            window.ShowActivated = false;
            window.Show();
            try
            {
                window.UpdateLayout();
                test(window, sp.GetRequiredService<MainViewModel>(), sp);
            }
            finally { window.Close(); }
        });
    }

    private static Button QuickButton(Window w, string id) =>
        Descendants(w).OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "qat." + id);

    private static void Press(Button b)
    {
        CommandManager.InvalidateRequerySuggested();             // доступность команд пересчитывается в простое диспетчера
        WpfApp.PumpUntil(() => b.IsEnabled, TimeSpan.FromSeconds(2));
        var invoke = (IInvokeProvider)new ButtonAutomationPeer(b).GetPattern(PatternInterface.Invoke)!;
        invoke.Invoke();
        WpfApp.PumpUntil(() => false, TimeSpan.FromMilliseconds(50));
    }

    [Fact]
    public void Quick_access_bar_sits_in_the_title_bar_and_save_and_undo_work()
    {
        var path = Path.Combine(_dir, "Вал.zit");
        var dialogs = new FakeDialogs();
        dialogs.SavePaths.Enqueue(path);
        WithWindow((window, vm, _) =>
        {
            var ids = new[] { "file.new", "file.open", "file.save", "edit.undo", "edit.redo", "documents.generate.pdf" };
            foreach (var id in ids)
            {
                var b = QuickButton(window, id);
                Assert.Equal("ribbon." + id, Hint.GetKey(b));
                Assert.NotNull(UiHints.Get("ribbon." + id));
                Assert.Contains(Descendants(window.TitleBar), d => ReferenceEquals(d, b));
            }

            var doc = vm.NewDocument();
            doc.Execute(ProcessOps.SetProperty(doc.Process.Info, nameof(ProcessInfo.DocumentDesignation), "АБВГ.1"));
            Press(QuickButton(window, "edit.undo"));
            Assert.NotEqual("АБВГ.1", doc.Process.Info.DocumentDesignation);
            Press(QuickButton(window, "edit.redo"));
            Assert.Equal("АБВГ.1", doc.Process.Info.DocumentDesignation);

            Press(QuickButton(window, "file.save"));
            Assert.True(File.Exists(path));
            Assert.False(doc.IsDirty);

            // Заголовок — имя файла, полный путь — в подсказке
            Assert.Equal("Вал.zit — ZI-technologist", window.Title);
            Assert.Equal(path, vm.WindowTitleToolTip);
        }, dialogs: dialogs);
    }

    [Fact]
    public void Catalog_search_sits_in_the_ribbon_tab_row_and_layout_choice_is_gone_even_with_old_settings()
    {
        WithWindow((window, _, _) =>
        {
            Assert.NotNull(window.SearchBox);
            Assert.Contains(Descendants(window.Ribbon), d => ReferenceEquals(d, window.SearchBox));
            Assert.DoesNotContain(Descendants(window).OfType<FrameworkElement>(), e => Hint.GetKey(e) is { } k && k.StartsWith("layout."));
            Assert.Contains(window.InputBindings.OfType<KeyBinding>(), b => b.Key == Key.K && b.Modifiers == ModifierKeys.Control);
            Assert.DoesNotContain(window.Ribbon.VisibleTabs, t => t is "Главная" or "Вставка" or "Справочники" or "Расчёты" or "Документы" or "Справка");
        }, prepareSettings: path =>
        {
            var s = AppSettings.Load(path);
            s.Extra["layout.preset"] = "review";
            s.Save();
        });
    }

    [Fact]
    public void View_toggles_switch_workflow_guide_and_panels_and_remember_the_choice()
    {
        WithWindow((window, vm, sp) =>
        {
            var registry = sp.GetRequiredService<RibbonRegistry>();
            var settings = sp.GetRequiredService<AppSettings>();
            var guide = registry.Find("view.workflowGuide")!;
            Assert.True(guide.IsToggle);
            Assert.True(settings.ShowWorkflowGuide);
            Assert.True(guide.IsChecked!());
            guide.Command.Execute(null);
            Assert.False(settings.ShowWorkflowGuide);
            Assert.False(guide.IsChecked());
            Assert.False(AppSettings.Load(settings.FilePath).ShowWorkflowGuide);

            var bottom = registry.Find("view.bottomPanel")!;
            var before = vm.BottomPanelVisible;
            bottom.Command.Execute(null);
            Assert.Equal(!before, vm.BottomPanelVisible);
            Assert.Equal(vm.BottomPanelVisible, bottom.IsChecked!());
            var right = registry.Find("view.rightPanel")!;
            right.Command.Execute(null);
            Assert.Equal(vm.RightPanelVisible, right.IsChecked!());
        });
    }
}
