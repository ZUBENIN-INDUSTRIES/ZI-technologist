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
    public void Tree_shows_numbered_labels_and_resources_as_nodes_under_operation_and_step()
    {
        var p = TechProcess.CreateNew();
        var tool = new Tooling { Kind = ToolingKind.CuttingTool, Name = "Резец", Designation = "2103-0711" };
        var step = new Step { Number = "1", Text = new RichText("Точить поверхность " + new string('А', 80)), Tooling = { tool } };
        var machine = new Equipment { Name = "Станок", Model = "16К20" };
        var worker = new Worker { Profession = "Токарь", Grade = "4" };
        var op = new Operation { Number = "005", Name = "Токарная", Equipment = { machine }, Workers = { worker }, Children = { step } };
        p.Children.AddRange([new TechInstruction { Text = new RichText("ИОТ-1") }, op]);

        var root = NavigatorTree.Build(p, "АБВГ.01");
        Assert.Equal("АБВГ.01", root.Label);
        Assert.Equal([NavItemKind.Instruction, NavItemKind.Operation], root.Children.Select(c => c.Kind));
        var opItem = root.Children[1];
        Assert.Equal("005 Токарная", opItem.Label);
        Assert.Equal([NavItemKind.Group, NavItemKind.Step], opItem.Children.Select(c => c.Kind));
        var group = opItem.Children[0];
        Assert.Equal("resources:" + op.Id, group.Key);
        Assert.Equal("Ресурсы · 2", group.Label);
        Assert.False(group.ExpandedByDefault);
        Assert.Same(op, group.Target);                                   // выбор группы — операция
        Assert.Equal([NavItemKind.Equipment, NavItemKind.Worker], group.Children.Select(c => c.Kind));
        Assert.Same(machine, group.Children[0].Target);                  // выбор узла ресурса — сам ресурс
        Assert.Same(worker, group.Children[1].Target);
        Assert.Equal("Станок 16К20", group.Children[0].Label);
        Assert.Equal("Токарь, 4 р.", group.Children[1].Label);
        var stepItem = opItem.Children[1];
        Assert.StartsWith("1. Точить поверхность ", stepItem.Label);
        Assert.EndsWith("…", stepItem.Label);
        var toolItem = Assert.Single(stepItem.Children);
        Assert.Equal(NavItemKind.Tooling, toolItem.Kind);
        Assert.Same(tool, toolItem.Target);
    }

    [Fact]
    public void Materials_are_nodes_under_source_data()
    {
        var p = TechProcess.CreateNew();
        var row = new MaterialRow { Name = "Сталь 40Х", Standard = "ГОСТ 4543-2016" };
        p.Source.Materials.Add(row);
        var root = NavigatorTree.Build(p, "ТП");
        var source = root.Children[0];
        Assert.Equal(NavItemKind.SourceData, source.Kind);
        Assert.Equal("Исходные данные", source.Label);
        var mat = Assert.Single(source.Children);
        Assert.Equal(NavItemKind.Material, mat.Kind);
        Assert.Same(row, mat.Target);
        Assert.Equal("Сталь 40Х ГОСТ 4543-2016", mat.Label);
    }

    [Fact]
    public void Node_status_comes_from_process_check_and_operation_takes_worst_of_its_steps()
    {
        var p = TechProcess.CreateNew();
        var empty = new Step { Number = "1" };
        var op = new Operation { Number = "005", Name = "Токарная", Children = { empty } };
        var ok = new Step { Number = "1", Text = new RichText("Точить") };
        var good = new Operation
        {
            Number = "010", Name = "Фрезерная", Children = { ok },
            Equipment = { new Equipment { Name = "Станок" } }, Workers = { new Worker { Profession = "Фрезеровщик" } },
        };
        p.Children.AddRange([op, good]);
        var issues = new List<ZiTech.Core.Validation.Issue>
        {
            new(ZiTech.Core.Validation.IssueSeverity.Warning, "пустой текст", empty.Id),
            new(ZiTech.Core.Validation.IssueSeverity.Error, "ошибка", op.Id),
            new(ZiTech.Core.Validation.IssueSeverity.Info, "нормы", good.Id),
        };

        var status = NodeStatuses.From(p, issues);
        Assert.Equal(NodeStatus.Error, status[op.Id]);
        Assert.Equal(NodeStatus.Incomplete, status[empty.Id]);
        Assert.Equal(NodeStatus.Ok, status[good.Id]);                     // «информация» не портит готовность
        Assert.Equal(NodeStatus.Ok, status[ok.Id]);

        var root = NavigatorTree.Build(p, "ТП", new NavigatorMarks(status, _ => false));
        Assert.Equal(NodeStatus.Error, root.Children[0].Status);
        Assert.Equal(NodeStatus.Incomplete, root.Children[0].Children[0].Status);
        Assert.Equal(NodeStatus.None, root.Status);
    }

    [Fact]
    public void Nodes_created_in_session_are_marked_added()
    {
        var doc = NewDoc();
        var old = new Operation { Number = "005", Name = "Старая" };
        doc.Process.Children.Add(old);
        var marks = SessionMarks.For(doc);                                // снимок «как открыли»
        Assert.Same(marks, SessionMarks.For(doc));

        var added = new Operation { Number = "010", Name = "Новая" };
        var machine = new Equipment { Name = "Станок" };
        added.Equipment.Add(machine);
        doc.Execute(ZiTech.Core.Ops.ResourceOps.Add(doc.Process.Children, (ProcessNode)added));

        Assert.False(marks.IsNew(old.Id));
        Assert.True(marks.IsNew(added.Id));
        Assert.True(marks.IsNew(machine.Id));
        Assert.Equal(2, marks.AddedCount(doc.Process));

        var root = NavigatorTree.Build(doc.Process, "ТП", new NavigatorMarks(new Dictionary<Guid, NodeStatus>(), marks.IsNew));
        Assert.False(root.Children[0].IsNew);
        Assert.True(root.Children[1].IsNew);
        Assert.True(root.Children[1].Children[0].Children[0].IsNew);     // станок внутри группы «Ресурсы»
    }

    [Fact]
    public void Operation_without_resources_has_no_resources_group_and_counts_all_three_kinds()
    {
        var p = TechProcess.CreateNew();
        p.Children.Add(new Operation { Number = "005", Name = "Пустая", Children = { new Step { Number = "1" } } });
        p.Children.Add(new Operation
        {
            Number = "010", Name = "Полная",
            Equipment = { new Equipment { Name = "Станок" } },
            Workers = { new Worker { Profession = "Токарь" }, new Worker { Profession = "Наладчик" } },
            Tooling = { new Tooling { Name = "Тиски" } },
        });
        var root = NavigatorTree.Build(p, "ТП");
        Assert.Equal([NavItemKind.Step], root.Children[0].Children.Select(c => c.Kind));
        Assert.Equal("Ресурсы · 4", root.Children[1].Children[0].Label);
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
