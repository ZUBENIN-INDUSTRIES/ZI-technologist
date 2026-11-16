using System.IO;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Check;
using ZiTech.App.Views.Search;
using ZiTech.App.Views.Settings;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Storage;

namespace ZiTech.App.Tests;

/// <summary>Проверка ТП, поиск/замена и настройки (таск 11).</summary>
[Collection(WpfCollection.Name)]
public sealed class ToolsUiTests(WpfApp wpf) : IDisposable
{
    private readonly WpfApp _wpf = wpf;
    private readonly string _dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "zitech-tools-tests-" + Guid.NewGuid().ToString("N"))).FullName;
    private readonly List<DocumentViewModel> _docs = [];


    public void Dispose()
    {
        foreach (var d in _docs) d.Dispose();
        Directory.Delete(_dir, true);
    }

    private (DocumentViewModel Doc, Operation Op, Step Step) NewDoc(string? readOnly = null)
    {
        var p = TechProcess.CreateNew();
        var step = new Step { Number = "1", Text = new RichText("Точить резцом") };
        var op = new Operation
        {
            Number = "005", Name = "Токарная",
            Equipment = { new Equipment { Name = "Станок" } },
            Workers = { new Worker { Profession = "Токарь" } },
            Children = { step },
        };
        p.Children.Add(op);
        var d = new DocumentViewModel(p, new ZitAssets(), null, null, readOnly);
        _docs.Add(d);
        return (d, op, step);
    }

    [Fact]
    public void Check_panel_refreshes_after_each_edit_updates_title_and_navigates_to_object()
    {
        var (doc, op, _) = NewDoc();
        var titles = new List<string>();
        using var vm = new CheckViewModel(doc, titles.Add);
        var before = vm.Items.Count;
        Assert.True(before > 0);   // обозначения, подписи, нормы, эскиз

        doc.Execute(ProcessOps.AddStep(op.Id));   // новый переход с пустым текстом
        Assert.Equal(before + 1, vm.Items.Count);
        Assert.Equal($"Проверка ТП ({vm.Items.Count})", titles[^1]);

        var row = vm.Items.First(r => r.Message.Contains("пустой текст"));
        Assert.True(vm.Navigate(row));
        var selected = Assert.IsType<Step>(doc.SelectedObject);
        Assert.Equal(row.Issue.TargetId, selected.Id);

        var rootRow = vm.Items.First(r => r.Message.Contains("обозначение"));
        Assert.True(vm.Navigate(rootRow));
        Assert.Same(doc.Process, doc.SelectedObject);

        doc.Undo();
        Assert.Equal(before, vm.Items.Count);
    }

    [Fact]
    public void Check_panel_stops_listening_after_detach()
    {
        var (doc, op, _) = NewDoc();
        var vm = new CheckViewModel(doc);
        vm.Detach();
        var n = vm.Items.Count;
        doc.Execute(ProcessOps.AddStep(op.Id));
        Assert.Equal(n, vm.Items.Count);
        vm.Attach();
        Assert.Equal(n + 1, vm.Items.Count);
    }

    [Fact]
    public void Replace_all_is_one_undoable_command_and_find_selects_object()
    {
        var (doc, op, step) = NewDoc();
        step.Text = new RichText("Точить резец. Подрезать резец.");
        var vm = new SearchViewModel { Document = doc, FindText = "резец", ReplaceText = "фрезу" };

        vm.Find();
        Assert.Single(vm.Results);   // одно поле (кусок текста) — одно место
        Assert.True(vm.Navigate(vm.Results[0]));
        Assert.Same(step, doc.SelectedObject);

        Assert.Equal(1, vm.ReplaceAll());
        Assert.Equal("Точить фрезу. Подрезать фрезу.", step.Text.ToPlain());
        Assert.True(doc.IsDirty);
        doc.Undo();
        Assert.Equal("Точить резец. Подрезать резец.", step.Text.ToPlain());
        Assert.False(doc.History.CanUndo);
    }

    [Fact]
    public void Replace_is_refused_in_read_only_document()
    {
        var (doc, _, step) = NewDoc(readOnly: "открыт в другой копии");
        var vm = new SearchViewModel { Document = doc, FindText = "резц", ReplaceText = "х" };
        Assert.False(vm.CanReplace);
        Assert.Equal(0, vm.ReplaceAll());
        Assert.Equal("Точить резцом", step.Text.ToPlain());
    }

    /// <summary>Настройки — поля и тумблеры «Сервиса»: правка сразу пишется в settings.json, числа ограничиваются, поле показывает записанное.</summary>
    [Fact]
    public void Service_tab_fields_and_toggles_write_settings_json_and_clamp_values()
    {
        var path = Path.Combine(_dir, "settings.json");
        _wpf.Run(() =>
        {
            var services = new ServiceCollection();
            App.ConfigureServices(services, path);
            using var sp = services.BuildServiceProvider();
            var items = RibbonModel.Build(sp.GetServices<IRibbonContributor>())
                .Single(t => t.Name == RibbonTabs.Service).Groups.SelectMany(g => g.Items).ToDictionary(i => i.Id);
            RibbonField F(string id) => items[id].Field!;

            Assert.False(items.ContainsKey("service.settings"));   // окна настроек нет
            F("service.fontSize").Set("15");
            var applier = sp.GetRequiredService<SettingsApplier>();
            applier.Change(s => s.DefaultFolder = @" C:\ТП ");   // кнопка «Папка ТП» выбирает в окне Windows
            F("service.autosaveMinutes").Set("0");
            F("service.recentCount").Set("500");
            F("service.organization").Set("ООО Пример");
            F("service.cardFont").Set("Arial");
            applier.Change(s => s.KompasPath = @"C:\K\kStudy.exe");
            F("service.kompasSyncMinutes").Set("7");
            F("service.fontSize").Set("не число");                      // не число — без изменений
            var restore = items["service.restoreDocuments"];
            var was = restore.IsChecked!();
            restore.Command.Execute(null);
            Assert.Equal(!was, restore.IsChecked!());
            items["service.sizesLikeDrawing"].Command.Execute(null);
            items["service.sizesInBrackets"].Command.Execute(null);

            var loaded = AppSettings.Load(path);
            Assert.Equal(15, loaded.UiFontSize);
            Assert.Equal(@"C:\ТП", loaded.DefaultFolder);
            Assert.Equal(!was, loaded.RestoreOpenDocuments);
            Assert.Equal(1, loaded.AutosaveMinutes);      // не меньше минуты
            Assert.Equal(100, loaded.RecentCount);        // не больше 100
            Assert.True(loaded.DimensionsAsOnDrawing && loaded.DimensionsInBrackets);
            Assert.Equal("ООО Пример", loaded.Organization);
            Assert.Equal("Arial", loaded.CardFont);
            Assert.Equal(@"C:\K\kStudy.exe", loaded.KompasPath);
            Assert.Equal(7, loaded.KompasSyncMinutes);
            Assert.Equal("100", F("service.recentCount").Get());   // поле показывает то, что записано
            Assert.Equal("15", F("service.fontSize").Get());

            // «▾» у пути: текущий (неактивный пункт) и сброс
            var menu = items["service.kompasPath"].DynamicMenu!();
            Assert.Equal(@"Сейчас: C:\K\kStudy.exe", menu[0].Label);
            Assert.False(menu[0].Command.CanExecute(null));
            menu[1].Command.Execute(null);
            Assert.Equal("", AppSettings.Load(path).KompasPath);
            Assert.False(items["service.kompasPath"].DynamicMenu!()[1].Command.CanExecute(null));

            F("service.cardFont").Set("Авто");
            Assert.Equal("", AppSettings.Load(path).CardFont);

            // «В файл проекта» и интервал доступны, только пока автосохранение включено
            var autosave = items["service.autosave"];
            if (!autosave.IsChecked!()) autosave.Command.Execute(null);
            Assert.True(items["service.autosaveToFile"].Command.CanExecute(null));
            autosave.Command.Execute(null);
            Assert.False(AppSettings.Load(path).AutosaveEnabled);
            Assert.False(items["service.autosaveToFile"].Command.CanExecute(null));
            Assert.False(items["service.autosaveMinutes"].Command.CanExecute(null));
            F("service.fontSize").Set("13");   // вернуть шрифт прочим тестам
        });
    }

    [Fact]
    public void Ribbon_binds_Ctrl_F_and_Ctrl_H_and_needs_an_open_document()
    {
        var settings = AppSettings.Load(Path.Combine(_dir, "s3.json"));
        var shell = new MainViewModel(settings, new RecentFiles(settings), new AutosaveService(Path.Combine(_dir, "R")), [], new FakeDialogs(), Path.Combine(_dir, "L"));
        var ribbon = new SearchRibbon(new SearchController(shell));
        var items = ribbon.GetItems().ToList();
        Assert.Contains(items, i => i.Gesture is { Key: Key.F, Modifiers: ModifierKeys.Control });
        Assert.Contains(items, i => i.Gesture is { Key: Key.H, Modifiers: ModifierKeys.Control });
        Assert.All(items, i => Assert.False(i.Command.CanExecute(null)));   // «Домой» активна, документа нет
        shell.NewDocument();
        Assert.All(items, i => Assert.True(i.Command.CanExecute(null)));
        foreach (var d in shell.Documents) d.Dispose();
    }

    [Fact]
    public void Views_can_be_created()
    {
        var (doc, _, _) = NewDoc();
        var settings = AppSettings.Load(Path.Combine(_dir, "s4.json"));
        _wpf.Run(() =>
        {
            var panel = new CheckPanelProvider().Create(new PanelContext(doc, null!, _ => { }));
            Assert.NotNull(panel);
            var w = new SearchWindow(new SearchViewModel { Document = doc });
            Assert.Equal("Найти и заменить", w.Title);
        });
    }
}
