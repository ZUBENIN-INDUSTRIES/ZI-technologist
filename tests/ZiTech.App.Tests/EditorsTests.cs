using System.IO;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Catalogs;
using ZiTech.App.Views.Editors;
using ZiTech.Catalogs;
using ZiTech.App.Views.Navigator;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Tests;

internal sealed class FakePicker(object result) : IResourceCatalogPicker
{
    public object? Pick(object card, IShell shell) => result;
}

public sealed class EditorsTests : IDisposable
{
    private readonly DocumentViewModel _doc = new(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
    public void Dispose() => _doc.Dispose();

    private Operation AddOp()
    {
        var op = new Operation();
        _doc.Execute(ProcessOps.AddOperation(op));
        return op;
    }

    [Fact]
    public void Operation_fields_and_manual_number_are_undoable_edits()
    {
        var op = AddOp();
        using var vm = new OperationEditorViewModel(_doc, op, null, null);
        vm.Name = "Токарная";
        vm.Koid = "2";
        vm.Number = "020/1";
        Assert.Equal(("Токарная", 2, "020/1", true), (op.Name, op.Koid, op.Number, op.ManualNumber));
        vm.Koid = "abc";                 // неверное число не принимается
        Assert.Equal(2, op.Koid);
        _doc.Undo();
        Assert.Equal(("005", false), (op.Number, op.ManualNumber));
        _doc.Undo(); _doc.Undo();
        Assert.Equal("", op.Name);
    }

    [Fact]
    public void Cards_are_added_from_menu_and_from_process_objects_moved_and_removed()
    {
        var op1 = AddOp();
        op1.Tooling.Add(new Tooling { Kind = ToolingKind.CuttingTool, Name = "Резец" });
        var op2 = AddOp();
        using var vm = new OperationEditorViewModel(_doc, op2, null, null);

        vm.EquipmentList.AddMenu().Single(e => e.Header == "Оборудование").Run!();
        vm.EquipmentList.AddMenu().Single(e => e.Header == "Профессию").Run!();
        Assert.Equal(2, vm.EquipmentList.Cards.Count);
        Assert.IsType<WorkerCardViewModel>(vm.EquipmentList.Selected);

        var fromProcess = vm.ToolingList.AddMenu().Single(e => e.Header == "Объекты из ТП");
        var resec = Assert.Single(fromProcess.Children!);
        Assert.Equal("РИ: Резец", resec.Header);
        resec.Run!();
        Assert.Equal("Резец", Assert.Single(op2.Tooling).Name);
        Assert.NotEqual(op1.Tooling[0].Id, op2.Tooling[0].Id);

        vm.ToolingList.AddMenu().Single(e => e.Header == "Материал").Run!();
        var material = (ToolingCardViewModel)vm.ToolingList.Selected!;
        material.IsCoolant = true;
        material.ConsumptionRate = "0,5";
        Assert.Equal((ToolingKind.Coolant, 0.5), (op2.Tooling[1].Kind, op2.Tooling[1].ConsumptionRate));

        vm.ToolingList.MoveUpCommand.Execute(null);
        Assert.Equal(ToolingKind.Coolant, op2.Tooling[0].Kind);
        vm.ToolingList.RemoveCommand.Execute(null);
        Assert.Equal("Резец", Assert.Single(op2.Tooling).Name);
        _doc.Undo();
        Assert.Equal(2, op2.Tooling.Count);
        Assert.Equal(2, vm.ToolingList.Cards.Count);
    }

    [Fact]
    public void Catalog_pick_fills_card_in_one_undoable_edit_and_keeps_id()
    {
        var op = AddOp();
        var picked = new Equipment { Name = "Токарный станок", Model = "16К20", CncDevice = "" };
        using var vm = new OperationEditorViewModel(_doc, op, new FakePicker(picked), new FakeShellStub());
        vm.EquipmentList.AddMenu()[0].Run!();
        var id = op.Equipment[0].Id;
        Assert.True(vm.EquipmentList.HasCatalog);
        vm.EquipmentList.PickCommand.Execute(null);
        Assert.Equal(("Токарный станок", "16К20", id), (op.Equipment[0].Name, op.Equipment[0].Model, op.Equipment[0].Id));
        _doc.Undo();
        Assert.Equal("", op.Equipment[0].Name);
    }

    [Fact]
    public void Card_suggestions_mix_catalog_entries_with_values_from_the_process()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "zitech-cardsug-" + Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            using var store = new SqliteCatalogStore(Path.Combine(dir, "catalogs.db"));
            store.Save(new CatalogItem(0, CatalogKind.Equipment, null, "16К20", "Станок токарно-винторезный", new()));
            store.Save(new CatalogItem(0, CatalogKind.Profession, null, "19149", "Токарь", new()));
            store.Save(new CatalogItem(0, CatalogKind.CuttingTool, null, "", "Резец проходной", new()));
            store.Save(new CatalogItem(0, CatalogKind.Fixture, null, "", "Резцедержатель", new()));
            var suggest = new CatalogSuggest(store, new FakeCatalogPicker(null));

            var op1 = AddOp();
            op1.Equipment.Add(new Equipment { Name = "Станок фрезерный" });
            op1.Tooling.Add(new Tooling { Kind = ToolingKind.CuttingTool, Name = "Резец отрезной" });
            var op2 = AddOp();
            using var vm = new OperationEditorViewModel(_doc, op2, null, null, suggest);
            vm.EquipmentList.AddMenu().Single(e => e.Header == "Оборудование").Run!();
            vm.EquipmentList.AddMenu().Single(e => e.Header == "Профессию").Run!();
            vm.ToolingList.AddMenu().Single(e => e.Header == "Инструмент").Run!();
            var equipment = vm.EquipmentList.Cards.OfType<EquipmentCardViewModel>().Single();
            var worker = vm.EquipmentList.Cards.OfType<WorkerCardViewModel>().Single();
            var tool = vm.ToolingList.Cards.OfType<ToolingCardViewModel>().Single();

            // Из ТП — первыми, затем справочник того же вида; другой вид справочника не подмешивается.
            Assert.Equal(["Станок фрезерный", "Станок токарно-винторезный"], equipment.Suggestions("Name", "ста"));
            Assert.Equal(["Токарь"], worker.Suggestions("Profession", "ток"));
            Assert.Equal(["Резец отрезной", "Резец проходной"], tool.Suggestions("Name", "рез"));
            // Пустой ввод — только значения из ТП, как раньше.
            Assert.Equal(["Станок фрезерный"], equipment.Suggestions("Name", ""));

            // Без справочника — только ТП.
            using var plain = new OperationEditorViewModel(_doc, op1, null, null);
            Assert.Equal(["Станок фрезерный"], plain.EquipmentList.Cards.OfType<EquipmentCardViewModel>().Single().Suggestions("Name", "ста"));
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    [Fact]
    public void Operation_name_button_picks_from_operation_catalog_and_sets_code_in_one_edit()
    {
        var op = AddOp();
        var catalog = new FakeCatalogPicker(new CatalogItem(1, CatalogKind.Operation, null, "4110", "Токарная", new()));
        using var vm = new OperationEditorViewModel(_doc, op, null, null, null, catalog);
        vm.Name = "Ток";
        Assert.True(vm.HasOperationCatalog);
        Assert.True(vm.PickOperationCommand.CanExecute(null));
        vm.PickOperationCommand.Execute(null);
        Assert.Equal((CatalogKind.Operation, "Ток"), (catalog.LastKind, catalog.LastSearch));
        Assert.Equal(("Токарная", "4110"), (op.Name, op.Code));
        Assert.Equal("Токарная", vm.Name);
        _doc.Undo();
        Assert.Equal(("Ток", ""), (op.Name, op.Code));

        using var none = new OperationEditorViewModel(_doc, op, null, null);
        Assert.False(none.HasOperationCatalog);
        Assert.False(none.PickOperationCommand.CanExecute(null));
    }

    [Fact]
    public void Module_replaces_builtin_navigator_and_process_info_and_adds_editor_tabs()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IShell>(new FakeShellStub());
        services.AddSingleton<IEditorTabProvider, ZiTech.App.Shell.BuiltIn.ProcessInfoTabProvider>();
        services.AddNavigator();
        using var sp = services.BuildServiceProvider();
        var tabs = sp.GetServices<IEditorTabProvider>().ToList();
        Assert.IsType<ProcessEditorTabProvider>(Assert.Single(ProviderSet.EditorTabs(tabs, new TechProcess())));
        Assert.Equal(["operation.info"], ProviderSet.EditorTabs(tabs, new Operation()).Select(t => t.Id));
        Assert.Equal(["step.text", "step.tooling"], ProviderSet.EditorTabs(tabs, new Step()).Select(t => t.Id));
        Assert.Equal(["comment.text"], ProviderSet.EditorTabs(tabs, new Comment()).Select(t => t.Id));
        Assert.IsType<ProcessNavigatorProvider>(sp.GetServices<INavigatorProvider>().Last());
        var ribbon = RibbonModel.Build(sp.GetServices<IRibbonContributor>());
        Assert.Contains(ribbon, t => t.Name == RibbonTabs.Process && t.Groups.Any(g => g.Items.Any(i => i.Id == "process.renumber")));
        Assert.Contains(ribbon, t => t.Name == RibbonTabs.Service && t.Groups.Any(g => g.Items.Any(i => i.Id == "service.numbering")));
    }
}

/// <summary>Оболочка-заглушка: для провайдеров, которым нужен <see cref="IShell"/>.</summary>
internal sealed class FakeShellStub : IShell
{
    public DocumentViewModel? ActiveDocument => null;
    public event EventHandler? ActiveDocumentChanged { add { } remove { } }
    public IReadOnlyList<DocumentViewModel> Documents => [];
    public IDialogService Dialogs { get; } = new ConfirmDialogs();
    public DocumentViewModel NewDocument() => throw new NotSupportedException();
    public DocumentViewModel? OpenFile(string path) => null;
    public DocumentViewModel OpenProcess(TechProcess process, ZitAssets assets, string? path, bool markDirty) => throw new NotSupportedException();
    public bool Save(DocumentViewModel doc) => false;
    public bool SaveAs(DocumentViewModel doc) => false;
    public bool CloseDocument(DocumentViewModel doc) => false;
    public void ShowHome() { }
    public void ShowToolTab(string id, string title, Func<System.Windows.FrameworkElement> create) { }
    public void Log(string text, MessageSeverity severity = MessageSeverity.Info) { }
}

/// <summary>Редактор операции на WPF: провайдер из DI получает справочник, «…» у наименования и подсказки карточек видны.</summary>
[Collection(WpfCollection.Name)]
public sealed class EditorsWpfTests(WpfApp wpf) : IDisposable
{
    private readonly DocumentViewModel _doc = new(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
    public void Dispose() => _doc.Dispose();

    [Fact]
    public void Operation_editor_from_DI_shows_catalog_button_and_card_suggestions()
    {
        var op = new Operation();
        _doc.Execute(ProcessOps.AddOperation(op));
        var services = new ServiceCollection();
        services.AddSingleton<IShell>(new FakeShellStub());
        services.AddSingleton<ICatalogPicker>(new FakeCatalogPicker(new CatalogItem(1, CatalogKind.Operation, null, "4110", "Токарная", new())));
        services.AddSingleton<ICatalogSuggest>(new FixedSuggest(["Станок из справочника"]));
        services.AddNavigator();
        using var sp = services.BuildServiceProvider();
        var provider = sp.GetServices<IEditorTabProvider>().Single(t => t.Id == "operation.info");

        wpf.Run(() =>
        {
            var view = (OperationEditor)provider.Create(new EditorContext(_doc, op, new FakeShellStub()));
            var host = new System.Windows.Window { Content = view, Width = 1100, Height = 700 };
            host.Show();
            try
            {
                host.UpdateLayout();
                var vm = (OperationEditorViewModel)view.DataContext;
                Assert.True(vm.HasOperationCatalog);
                Assert.True(view.PickOperationButton.IsVisible);
                view.PickOperationButton.Command.Execute(null);
                Assert.Equal(("Токарная", "4110"), (op.Name, op.Code));

                vm.EquipmentList.AddMenu().Single(e => e.Header == "Оборудование").Run!();
                host.UpdateLayout();
                var card = vm.EquipmentList.Cards.OfType<EquipmentCardViewModel>().Single();
                Assert.Equal(["Станок из справочника"], card.Suggestions("Name", "ст"));
                vm.Dispose();
            }
            finally { host.Close(); }
        });
    }

    private sealed class FixedSuggest(IReadOnlyList<string> items) : ICatalogSuggest
    {
        public IReadOnlyList<string> Suggest(CatalogKind kind, string text, IEnumerable<string>? fromProcess = null, int limit = 10) =>
            kind == CatalogKind.Equipment ? items : [];
        public IDisposable Attach(System.Windows.Controls.TextBox box, CatalogKind kind, Func<IEnumerable<string>>? fromProcess = null, Action<CatalogItem>? picked = null) => new Nop();
        private sealed class Nop : IDisposable { public void Dispose() { } }
    }
}
