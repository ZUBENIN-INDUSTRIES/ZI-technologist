using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Navigator;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;
using ZiTech.Core.Text;
using ZiTech.Storage;

namespace ZiTech.App.Tests;

/// <summary>Диалоги для навигатора: ответ на «Удалить объект технологии?» задаёт тест.</summary>
internal sealed class ConfirmDialogs : IDialogService
{
    public bool Answer { get; set; } = true;
    public List<string> Questions { get; } = [];
    public List<string> Infos { get; } = [];
    public SaveChoice AskSave(string documentTitle) => SaveChoice.Cancel;
    public bool Confirm(string text, string title = "") { Questions.Add(text); return Answer; }
    public void Info(string text, string title = "") => Infos.Add(text);
    public void Error(string text, string title = "") => Infos.Add(text);
    public string? OpenFile(string filter, string? initialFolder = null) => null;
    public string? SaveFile(string filter, string defaultName, string? initialFolder = null) => null;
}

public sealed class NavigatorTests : IDisposable
{
    private readonly List<DocumentViewModel> _docs = [];
    private readonly ConfirmDialogs _dialogs = new();
    private readonly NodeClipboard _clip = new(useSystemClipboard: false);

    private DocumentViewModel NewDoc(string? readOnly = null)
    {
        var d = new DocumentViewModel(TechProcess.CreateNew(), new ZitAssets(), null, null, readOnly);
        _docs.Add(d);
        return d;
    }

    private ProcessActions Actions(DocumentViewModel d) => new(d, _dialogs, _clip);

    public void Dispose()
    {
        foreach (var d in _docs) d.Dispose();
    }

    [Fact]
    public void Tree_shows_numbered_labels_icons_by_type_and_collapsed_resources()
    {
        var p = TechProcess.CreateNew();
        var step = new Step { Number = "1", Text = new RichText("Точить поверхность " + new string('А', 80)) };
        var op = new Operation { Number = "005", Name = "Токарная", Equipment = { new Equipment { Name = "Станок", Model = "16К20" } }, Children = { step } };
        p.Children.AddRange([new TechInstruction { Text = new RichText("ИОТ-1") }, op]);

        var root = NavigatorTree.Build(p, "АБВГ.01", NavigatorMode.Structure);
        Assert.Equal("АБВГ.01", root.Label);
        Assert.Equal([NavItemKind.Instruction, NavItemKind.Operation], root.Children.Select(c => c.Kind));
        var opItem = root.Children[1];
        Assert.Equal("005 Токарная", opItem.Label);
        var res = opItem.Children[0];
        Assert.Equal(NavItemKind.Resources, res.Kind);
        Assert.False(res.ExpandedByDefault);
        Assert.Equal("ОБОР: Станок 16К20", Assert.Single(res.Children).Label);
        Assert.StartsWith("1. Точить поверхность ", opItem.Children[1].Label);
        Assert.EndsWith("…", opItem.Children[1].Label);

        var byEq = NavigatorTree.Build(p, "АБВГ.01", NavigatorMode.ByEquipment);
        Assert.Equal("Станок 16К20 (1)", Assert.Single(byEq.Children).Label);
    }

    [Fact]
    public void Add_by_kind_and_by_context_selects_new_node_and_is_undoable()
    {
        var d = NewDoc();
        var a = Actions(d);
        a.Add(NodeKind.Operation);
        var op = Assert.IsType<Operation>(d.SelectedObject);
        Assert.Equal("005", op.Number);

        a.Add(NodeKind.Step);
        var s1 = Assert.IsType<Step>(d.SelectedObject);
        a.AddByContext();                                 // Ins на переходе — ещё переход
        var s2 = Assert.IsType<Step>(d.SelectedObject);
        Assert.Equal(["1", "2"], op.Children.OfType<Step>().Select(s => s.Number));

        d.SelectedObject = op;
        a.AddByContext();                                 // Ins на операции — операция
        Assert.Equal(["005", "010"], d.Process.Operations().Select(o => o.Number));

        d.SelectedObject = s1;
        Assert.True(a.CanInsertAbove);
        a.InsertAbove();
        Assert.Equal(3, op.Children.Count);
        Assert.Equal("2", s1.Number);

        d.Undo(); d.Undo(); d.Undo(); d.Undo(); d.Undo();
        Assert.Empty(d.Process.Children);
        Assert.NotSame(s2, d.SelectedObject);
    }

    [Fact]
    public void Delete_asks_confirmation_and_selects_previous_node()
    {
        var d = NewDoc();
        var a = Actions(d);
        a.Add(NodeKind.Operation);
        var first = d.SelectedObject;
        a.Add(NodeKind.Operation);
        var second = (ProcessNode)d.SelectedObject;

        _dialogs.Answer = false;
        a.Delete();
        Assert.Equal(2, d.Process.Children.Count);
        Assert.Equal("Удалить объект технологии?", Assert.Single(_dialogs.Questions));

        _dialogs.Answer = true;
        a.Delete();
        Assert.Same(first, d.SelectedObject);
        Assert.Null(d.Process.Find(second.Id));
        d.Undo();
        Assert.NotNull(d.Process.Find(second.Id));
    }

    [Fact]
    public void Copy_paste_between_documents_gives_new_ids_and_carries_sketch_bytes_undoably()
    {
        var src = NewDoc();
        var name = src.Assets.Add([1, 2, 3], ".png");
        var op = new Operation { Name = "Фрезерная", Sketches = { new Sketch { Title = "Эскиз", FileName = name } }, Children = { new Step() } };
        src.Execute(ProcessOps.AddOperation(op));
        src.SelectedObject = op;
        Actions(src).Copy();

        var dst = NewDoc();
        var a = Actions(dst);
        Assert.True(a.CanPaste);
        a.Paste();
        var copy = Assert.IsType<Operation>(Assert.Single(dst.Process.Children));
        Assert.Same(copy, dst.SelectedObject);
        Assert.NotEqual(op.Id, copy.Id);
        Assert.NotEqual(op.Children[0].Id, copy.Children[0].Id);
        Assert.Equal("Фрезерная", copy.Name);
        var sketchName = copy.Sketches[0].FileName;
        Assert.Equal([1, 2, 3], dst.Assets.Get(sketchName));

        a.Paste();                                        // второй раз — ещё одна копия со своими Id
        Assert.Equal(2, dst.Process.Children.Count);
        Assert.NotEqual(dst.Process.Children[0].Id, dst.Process.Children[1].Id);

        dst.Undo(); dst.Undo();
        Assert.Empty(dst.Process.Children);
        Assert.False(dst.Assets.Contains(sketchName));
    }

    [Fact]
    public void Cut_then_paste_moves_and_drop_moves_or_copies_with_ctrl()
    {
        var d = NewDoc();
        var a = Actions(d);
        a.Add(NodeKind.Operation);
        var op1 = (Operation)d.SelectedObject;
        a.Add(NodeKind.Step);
        var step = (Step)d.SelectedObject;
        a.Add(NodeKind.Operation);
        var op2 = (Operation)d.SelectedObject;

        Assert.True(a.Drop(step.Id, op2.Id, copy: true));
        Assert.Single(op1.Children);
        Assert.Single(op2.Children);
        Assert.NotEqual(step.Id, op2.Children[0].Id);

        Assert.True(a.Drop(step.Id, op2.Id, copy: false));
        Assert.Empty(op1.Children);
        Assert.Same(step, op2.Children[1]);
        Assert.False(a.Drop(op2.Id, step.Id, copy: false));   // операцию в переход — нельзя

        d.SelectedObject = op1;
        a.Cut();
        Assert.Single(d.Process.Children);
        d.SelectedObject = d.Process;
        a.Paste();
        Assert.Equal(2, d.Process.Children.Count);
    }

    [Fact]
    public void Read_only_document_is_not_changed_by_actions()
    {
        var d = NewDoc(readOnly: "Файл открыт в другой копии программы.");
        var a = Actions(d);
        Assert.False(a.CanAdd(NodeKind.Operation));
        a.Add(NodeKind.Operation);
        Assert.Empty(d.Process.Children);
    }
}
