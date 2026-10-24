using System.IO;
using System.Windows.Input;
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

    [Fact]
    public void Settings_apply_writes_settings_json_clamps_values_and_notifies()
    {
        var path = Path.Combine(_dir, "settings.json");
        var settings = AppSettings.Load(path);
        AppSettings? applied = null;
        var vm = new SettingsViewModel(settings, s => applied = s)
        {
            UiFontSize = 15, DefaultFolder = @" C:\ТП ", RestoreOpenDocuments = true, AutosaveEnabled = false,
            AutosaveMinutes = 0, RecentCount = 500, DimensionsAsOnDrawing = true, DimensionsInBrackets = true,
            Organization = "ООО Пример", CardFont = "Arial", KompasPath = @"C:\K\kStudy.exe",
        };
        Assert.True(vm.Apply());
        Assert.Same(settings, applied);

        var loaded = AppSettings.Load(path);
        Assert.Equal(15, loaded.UiFontSize);
        Assert.Equal(@"C:\ТП", loaded.DefaultFolder);
        Assert.True(loaded.RestoreOpenDocuments);
        Assert.False(loaded.AutosaveEnabled);
        Assert.Equal(1, loaded.AutosaveMinutes);      // не меньше минуты
        Assert.Equal(100, loaded.RecentCount);        // не больше 100
        Assert.True(loaded.DimensionsAsOnDrawing && loaded.DimensionsInBrackets);
        Assert.Equal("ООО Пример", loaded.Organization);
        Assert.Equal("Arial", loaded.CardFont);
        Assert.Equal(@"C:\K\kStudy.exe", loaded.KompasPath);
        Assert.Equal(100, vm.RecentCount);            // поля показывают то, что записано
    }

    [Fact]
    public void Settings_revert_returns_saved_values()
    {
        var settings = AppSettings.Load(Path.Combine(_dir, "s2.json"));
        var vm = new SettingsViewModel(settings) { Organization = "Не сохранять" };
        vm.Revert();
        Assert.Equal(settings.Organization, vm.Organization);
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
            Assert.NotNull(new SettingsView(new SettingsViewModel(settings)));
            var w = new SearchWindow(new SearchViewModel { Document = doc });
            Assert.Equal("Найти и заменить", w.Title);
        });
    }
}
