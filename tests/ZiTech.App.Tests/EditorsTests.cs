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
    public void Cards_are_added_from_menu_and_from_process_objects_moved_and_removed()
    {
        var op1 = AddOp();
        op1.Tooling.Add(new Tooling { Kind = ToolingKind.CuttingTool, Name = "Резец" });
        var op2 = AddOp();
        using var equipment = ResourceListViewModel.ForEquipment(_doc, op2, null, null);
        using var tooling = ResourceListViewModel.ForTooling(_doc, () => op2.Tooling, null, null);

        equipment.AddMenu().Single(e => e.Header == "Оборудование").Run!();
        equipment.AddMenu().Single(e => e.Header == "Профессию").Run!();
        Assert.Equal(2, equipment.Cards.Count);
        Assert.IsType<WorkerCardViewModel>(equipment.Selected);

        var fromProcess = tooling.AddMenu().Single(e => e.Header == "Объекты из ТП");
        var resec = Assert.Single(fromProcess.Children!);
        Assert.Equal("РИ: Резец", resec.Header);
        resec.Run!();
        Assert.Equal("Резец", Assert.Single(op2.Tooling).Name);
        Assert.NotEqual(op1.Tooling[0].Id, op2.Tooling[0].Id);
        Assert.Equal(("Инструмент", "Резец"), (tooling.Cards[0].Caption, tooling.Cards[0].Title));

        tooling.AddMenu().Single(e => e.Header == "Материал").Run!();
        Assert.Equal("Материал", tooling.Selected!.Caption);
        op2.Tooling[1].Kind = ToolingKind.Coolant;       // вид меняется на «Атрибутах»; подпись в списке следует за ним
        tooling.Selected.Refresh();
        Assert.Equal("Материал (СОЖ)", tooling.Selected.Caption);

        tooling.MoveUpCommand.Execute(null);
        Assert.Equal(ToolingKind.Coolant, op2.Tooling[0].Kind);
        tooling.RemoveCommand.Execute(null);
        Assert.Equal("Резец", Assert.Single(op2.Tooling).Name);
        _doc.Undo();
        Assert.Equal(2, op2.Tooling.Count);
        Assert.Equal(2, tooling.Cards.Count);
    }

    [Fact]
    public void Catalog_pick_fills_card_in_one_undoable_edit_and_keeps_id()
    {
        var op = AddOp();
        var picked = new Equipment { Name = "Токарный станок", Model = "16К20", CncDevice = "" };
        using var list = ResourceListViewModel.ForEquipment(_doc, op, new FakePicker(picked), new FakeShellStub());
        list.AddMenu()[0].Run!();
        var id = op.Equipment[0].Id;
        Assert.True(list.HasCatalog);
        list.PickCommand.Execute(null);
        Assert.Equal(("Токарный станок", "16К20", id), (op.Equipment[0].Name, op.Equipment[0].Model, op.Equipment[0].Id));
        _doc.Undo();
        Assert.Equal("", op.Equipment[0].Name);
    }

    [Fact]
    public void Modules_replace_process_info_with_attributes_and_add_editor_tabs()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IShell>(new FakeShellStub());
        services.AddSingleton<IEditorTabProvider, ZiTech.App.Shell.BuiltIn.ProcessInfoTabProvider>();
        services.AddAttributes();
        services.AddNavigator();
        using var sp = services.BuildServiceProvider();
        var tabs = sp.GetServices<IEditorTabProvider>().ToList();
        Assert.Equal(["attributes"], ProviderSet.EditorTabs(tabs, new TechProcess()).Select(t => t.Id));   // «Информация о ТП» заменена атрибутами
        Assert.Equal(["attributes"], ProviderSet.EditorTabs(tabs, new Operation()).Select(t => t.Id));   // вкладки «Ресурсы» нет — всё в карточке
        Assert.Equal(["attributes", "step.text", "step.tooling"], ProviderSet.EditorTabs(tabs, new Step()).Select(t => t.Id));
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
