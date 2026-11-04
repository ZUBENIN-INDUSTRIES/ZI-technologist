using System.Windows;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.Catalogs;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;

namespace ZiTech.App.Views.Navigator;

/// <summary>
/// Кнопки ленты «Техпроцесс» (добавить операцию/переход/комментарий/ТИ, ресурс, выше/ниже, вставить перед, перенумеровать,
/// буфер обмена, удалить), контекстных «Операция» (эскизы), «Ресурс», «Материал» и «Сервис → Автонумерация».
/// Действуют на выбранный узел (ресурс, материал) активного документа.
/// Клавиши Ins, Ctrl+Del, Ctrl+C/X/V, Ctrl+↑/↓ работают в навигаторе (в полях ввода они остаются клавишами текста).
/// </summary>
public sealed class ProcessRibbonContributor(IShell shell, NodeClipboard clipboard,
    INextOperationAdvisor? advisor = null, IStandardCatalog? standard = null) : IRibbonContributor
{
    private ProcessActions? Actions => shell.ActiveDocument is { } d ? new ProcessActions(d, shell.Dialogs, clipboard, advisor, standard) : null;

    // Операция, после которой ищем совет: выбранная или та, в которую входит выбранный переход (как в ProcessActions.SuggestedAfter).
    private static string OwnerName(ProcessActions a) => a.Selected switch
    {
        Operation o => o.Name,
        { } n when a.Document.Process.Locate(n.Id) is { Parent: Operation parent } => parent.Name,
        { } n when ZiTech.App.Shell.ObjectPath.OwnerOf(a.Document.Process, n) is Operation owner => owner.Name,
        _ => "",
    };

    /// <summary>
    /// Меню «▾» у «Добавить операцию»: строится при каждом открытии — сначала то, что обычно идёт после текущей операции
    /// («обычно после …», как в дереве), затем обычная новая операция.
    /// </summary>
    private IReadOnlyList<RibbonItem> AddOperationMenu()
    {
        var list = new List<RibbonItem>();
        if (Actions is not { } a) return list;
        var current = OwnerName(a);
        foreach (var hint in a.SuggestedAfter())
        {
            var h = hint;
            list.Add(new RibbonItem(RibbonTabs.Process, "Добавить", $"{h.Name} — обычно после «{current}»", SymbolRegular.Lightbulb24,
                new ShellCommand(() => Actions?.AddSuggested(h), () => Actions?.CanAdd(NodeKind.Operation) == true))
            { Id = "process.addSuggested", HintKey = "ribbon.process.addSuggested" });
        }
        list.Add(new RibbonItem(RibbonTabs.Process, "Добавить", "Новая операция", SymbolRegular.Wrench24,
            Cmd(x => x.Add(NodeKind.Operation), x => x.CanAdd(NodeKind.Operation)))
        { Id = "process.addBlankOperation", HintKey = "ribbon.process.addBlankOperation" });
        return list;
    }

    /// <summary>
    /// Операция выбранного узла: сама операция, операция перехода (комментария) или владелец выбранного ресурса.
    /// null — выбран не узел операции (корень, «Исходные данные», материал).
    /// </summary>
    private static Operation? TargetOperation(DocumentViewModel doc)
    {
        var p = doc.Process;
        object? current = doc.SelectedObject is ProcessNode or null ? doc.SelectedObject : ObjectPath.OwnerOf(p, doc.SelectedObject);
        while (current is ProcessNode node)
        {
            if (node is Operation op) return p.Find(op.Id) is not null ? op : null;
            current = p.Locate(node.Id)?.Parent;
        }
        return null;
    }

    /// <summary>«Ресурсы»: новый пустой ресурс в операцию одной командой; он выбирается, и его атрибуты заполняются с подсказками.</summary>
    private ShellCommand AddResource<T>(Func<Operation, List<T>> list, Func<T> create) where T : class =>
        new(() =>
        {
            if (shell.ActiveDocument is not { IsReadOnly: false } doc || TargetOperation(doc) is not { } op) return;
            var item = create();
            if (doc.Execute(ResourceOps.Add(list(op), item))) doc.SelectedObject = item;
        }, () => shell.ActiveDocument is { IsReadOnly: false } doc && TargetOperation(doc) is not null);

    private ShellCommand Cmd(Action<ProcessActions> run, Func<ProcessActions, bool> can) =>
        new(() => { if (Actions is { } a) run(a); }, () => Actions is { } a && can(a));

    public IEnumerable<RibbonItem> GetItems()
    {
        const string tab = RibbonTabs.Process;
        yield return new RibbonItem(tab, "Добавить", "Операция", SymbolRegular.Wrench24,
            Cmd(a => a.Add(NodeKind.Operation), a => a.CanAdd(NodeKind.Operation)))
        { Id = "process.addOperation", Order = 0, DynamicMenu = AddOperationMenu, ToolTip = "Добавить операцию после выбранной (Ins в навигаторе)" };
        yield return new RibbonItem(tab, "Добавить", "Переход", SymbolRegular.TextBulletListLtr24,
            Cmd(a => a.Add(NodeKind.Step), a => a.CanAdd(NodeKind.Step)))
        { Id = "process.addStep", Order = 1, ToolTip = "Добавить переход в выбранную операцию или после выбранного перехода" };
        yield return new RibbonItem(tab, "Добавить", "Комментарий", SymbolRegular.Comment24,
            Cmd(a => a.Add(NodeKind.Comment), a => a.CanAdd(NodeKind.Comment)))
        { Id = "process.addComment", Order = 2, Large = false, ToolTip = "Добавить комментарий к выбранному узлу" };
        yield return new RibbonItem(tab, "Добавить", "Тех. инструкция", SymbolRegular.BookInformation24,
            Cmd(a => a.Add(NodeKind.Instruction), a => a.CanAdd(NodeKind.Instruction)))
        { Id = "process.addInstruction", Order = 3, Large = false, ToolTip = "Добавить технологическую инструкцию (ставится в начало ТП)" };

        yield return new RibbonItem(tab, "Ресурс", "Оборудование", SymbolRegular.WrenchScrewdriver24,
            AddResource(op => op.Equipment, () => new Equipment()))
        { Id = "process.addEquipment", Order = 10, Large = false, ToolTip = "Добавить станок к выбранной операции" };
        yield return new RibbonItem(tab, "Ресурс", "Исполнитель", SymbolRegular.Person24,
            AddResource(op => op.Workers, () => new Worker()))
        { Id = "process.addWorker", Order = 11, Large = false, ToolTip = "Добавить рабочего (профессию) к выбранной операции" };
        yield return new RibbonItem(tab, "Ресурс", "Оснастка", SymbolRegular.Toolbox24,
            AddResource(op => op.Tooling, () => new Tooling { Kind = ToolingKind.CuttingTool }))
        { Id = "process.addTooling", Order = 12, Large = false, ToolTip = "Добавить инструмент или приспособление к выбранной операции" };

        // «Выше / Ниже / Удалить» — для узла дерева, ресурса операции и строки материала (контекстные вкладки их больше не повторяют).
        yield return new RibbonItem(tab, "Порядок", "Выше", SymbolRegular.ArrowUp24, Move(-1))
        { Id = "process.up", Order = 20, Large = false, ToolTip = "Переместить выбранное выше (Ctrl+↑ в навигаторе)" };
        yield return new RibbonItem(tab, "Порядок", "Ниже", SymbolRegular.ArrowDown24, Move(+1))
        { Id = "process.down", Order = 21, Large = false, ToolTip = "Переместить выбранное ниже (Ctrl+↓ в навигаторе)" };
        yield return new RibbonItem(tab, "Порядок", "Вставить перед", SymbolRegular.ArrowStepInLeft24,
            Cmd(a => a.InsertAbove(), a => a.CanInsertAbove))
        { Id = "process.insertAbove", Order = 22, Large = false, ToolTip = "Вставить новую операцию (переход) перед выбранной" };
        yield return new RibbonItem(tab, "Порядок", "Перенумеровать", SymbolRegular.TextNumberListLtr24, Cmd(a => a.Renumber(), a => a.CanRenumber))
        { Id = "process.renumber", Order = 23, Large = false, ToolTip = "Снять ручные номера и пронумеровать операции и переходы по настройке автонумерации" };

        yield return new RibbonItem(tab, "Буфер", "Вставить", SymbolRegular.ClipboardPaste24, Cmd(a => a.Paste(), a => a.CanPaste))
        { Id = "process.paste", Order = 30, ToolTip = "Вставить в выбранный узел или после него (Ctrl+V в навигаторе)" };
        yield return new RibbonItem(tab, "Буфер", "Вырезать", SymbolRegular.Cut24, Cmd(a => a.Cut(), a => a.CanCut))
        { Id = "process.cut", Order = 31, Large = false, ToolTip = "Вырезать узел (Ctrl+X в навигаторе)" };
        yield return new RibbonItem(tab, "Буфер", "Копировать", SymbolRegular.Copy24, Cmd(a => a.Copy(), a => a.CanCopy))
        { Id = "process.copy", Order = 32, Large = false, ToolTip = "Копировать узел, в т.ч. для вставки в другой ТП (Ctrl+C в навигаторе)" };
        yield return new RibbonItem(tab, "Буфер", "Удалить", SymbolRegular.Delete24,
            Cmd(a => { if (a.CanDeleteResource) a.DeleteResource(); else a.Delete(); }, a => a.CanDeleteResource || a.CanDelete))
        { Id = "process.delete", Order = 33, Large = false, ToolTip = "Удалить выбранный узел, ресурс или материал (Ctrl+Del в навигаторе)" };

        foreach (var item in ContextItems()) yield return item;

        yield return new RibbonItem(RibbonTabs.Service, "Программа", "Автонумерация", SymbolRegular.TextNumberFormat24,
            new ShellCommand(ShowNumberingDialog, () => shell.ActiveDocument is { IsReadOnly: false }))
        { Id = "service.numbering", Order = 1, ToolTip = "Настройка автоматической нумерации операций и переходов" };
    }

    private ShellCommand Move(int delta) =>
        Cmd(a => { if (a.CanMoveResource(delta)) a.MoveResource(delta); else a.Move(delta); }, a => a.CanMoveResource(delta) || a.CanMove(delta));

    /// <summary>
    /// Кнопки контекстных вкладок — только то, чего нет на «Техпроцесс»: «Операция» — эскизы (нормирование и режимы
    /// кладёт модуль расчётов; советы «что дальше» — в меню «Операция ▾» и в панели проверки), «Ресурс» — к операции, «Материал» — к исходным данным.
    /// </summary>
    private IEnumerable<RibbonItem> ContextItems()
    {
        var has = () => shell.ActiveDocument is not null;

        const string op = RibbonTabs.ContextOperation;
        yield return new RibbonItem(op, "Операция", "Эскизы", SymbolRegular.Image24,
            new ShellCommand(() => EditorTabSelector.SelectInMainWindow("Эскизы"), has))
        { Id = "context.operation.sketches", Order = 0, ToolTip = "Открыть эскизы операции" };
        const string res = RibbonTabs.ContextResource;
        yield return new RibbonItem(res, "Ресурс", "К операции", SymbolRegular.ArrowCircleUpLeft24, Cmd(a => a.SelectOwner(), a => a.SelectedResource is not null))
        { Id = "context.resource.owner", Order = 0, ToolTip = "Выбрать операцию (переход), к которой относится ресурс" };

        const string mat = RibbonTabs.ContextMaterial;
        yield return new RibbonItem(mat, "Материал", "Исходные данные", SymbolRegular.DocumentData24,
            new ShellCommand(() =>
            {
                if (shell.ActiveDocument is not { } d) return;
                d.SelectedObject = d.Process;
                EditorTabSelector.SelectInMainWindow("Исходные данные");
            }, has))
        { Id = "context.material.source", Order = 0, ToolTip = "Открыть исходные данные: материал, заготовка, расчёт массы и КИМ" };
    }

    private void ShowNumberingDialog()
    {
        if (shell.ActiveDocument is not { } doc) return;
        var dlg = new NumberingDialog(doc.Process.Numbering) { Owner = Application.Current?.MainWindow };
        if (dlg.ShowDialog() == true) doc.Execute(NumberingOps.SetSettings(dlg.Result));
    }
}
