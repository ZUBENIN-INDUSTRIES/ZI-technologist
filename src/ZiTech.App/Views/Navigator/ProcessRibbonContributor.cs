using System.Windows;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.Catalogs;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;

namespace ZiTech.App.Views.Navigator;

/// <summary>
/// Кнопки ленты «Техпроцесс» (добавить операцию/переход/комментарий/ТИ, вставить выше, вверх/вниз, удалить,
/// буфер обмена, перенумеровать) и «Сервис → Автонумерация». Действуют на выбранный узел активного документа.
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
        yield return new RibbonItem(tab, "Добавить", "Вставить выше", SymbolRegular.ArrowUp24,
            Cmd(a => a.InsertAbove(), a => a.CanInsertAbove))
        { Id = "process.insertAbove", Order = 4, Large = false, ToolTip = "Вставить операцию (переход) выше выбранной" };

        yield return new RibbonItem(tab, "Порядок", "Вверх", SymbolRegular.ArrowUp24, Cmd(a => a.Move(-1), a => a.CanMove(-1)))
        { Id = "process.up", Order = 10, Large = false, ToolTip = "Переместить выше (Ctrl+↑ в навигаторе)" };
        yield return new RibbonItem(tab, "Порядок", "Вниз", SymbolRegular.ArrowDown24, Cmd(a => a.Move(+1), a => a.CanMove(+1)))
        { Id = "process.down", Order = 11, Large = false, ToolTip = "Переместить ниже (Ctrl+↓ в навигаторе)" };
        yield return new RibbonItem(tab, "Порядок", "Удалить", SymbolRegular.Delete24, Cmd(a => a.Delete(), a => a.CanDelete))
        { Id = "process.delete", Order = 12, Large = false, ToolTip = "Удалить выбранный узел (Ctrl+Del в навигаторе)" };

        yield return new RibbonItem(tab, "Буфер", "Копировать", SymbolRegular.Copy24, Cmd(a => a.Copy(), a => a.CanCopy))
        { Id = "process.copy", Order = 20, Large = false, ToolTip = "Копировать узел, в т.ч. для вставки в другой ТП (Ctrl+C в навигаторе)" };
        yield return new RibbonItem(tab, "Буфер", "Вырезать", SymbolRegular.Cut24, Cmd(a => a.Cut(), a => a.CanCut))
        { Id = "process.cut", Order = 21, Large = false, ToolTip = "Вырезать узел (Ctrl+X в навигаторе)" };
        yield return new RibbonItem(tab, "Буфер", "Вставить", SymbolRegular.ClipboardPaste24, Cmd(a => a.Paste(), a => a.CanPaste))
        { Id = "process.paste", Order = 22, Large = false, ToolTip = "Вставить в выбранный узел или после него (Ctrl+V в навигаторе)" };

        yield return new RibbonItem(tab, "Нумерация", "Перенумеровать", SymbolRegular.TextNumberListLtr24, Cmd(a => a.Renumber(), a => a.CanRenumber))
        { Id = "process.renumber", Order = 30, ToolTip = "Снять ручные номера и пронумеровать операции и переходы по настройке автонумерации" };

        yield return new RibbonItem(tab, "Ресурсы", "Оборудование", SymbolRegular.WrenchScrewdriver24,
            AddResource(op => op.Equipment, () => new Equipment()))
        { Id = "process.addEquipment", Order = 40, Large = false, ToolTip = "Добавить станок к выбранной операции" };
        yield return new RibbonItem(tab, "Ресурсы", "Исполнитель", SymbolRegular.Person24,
            AddResource(op => op.Workers, () => new Worker()))
        { Id = "process.addWorker", Order = 41, Large = false, ToolTip = "Добавить рабочего (профессию) к выбранной операции" };
        yield return new RibbonItem(tab, "Ресурсы", "Оснастка", SymbolRegular.Toolbox24,
            AddResource(op => op.Tooling, () => new Tooling { Kind = ToolingKind.CuttingTool }))
        { Id = "process.addTooling", Order = 42, Large = false, ToolTip = "Добавить инструмент или приспособление к выбранной операции" };

        foreach (var item in ContextItems()) yield return item;

        yield return new RibbonItem(RibbonTabs.Service, "Нумерация", "Автонумерация", SymbolRegular.TextNumberFormat24,
            new ShellCommand(ShowNumberingDialog, () => shell.ActiveDocument is { IsReadOnly: false }))
        { Id = "service.numbering", Order = 0, ToolTip = "Настройка автоматической нумерации операций и переходов" };
    }

    /// <summary>Кнопки контекстных вкладок «Операция», «Переход», «Ресурс», «Материал».</summary>
    private IEnumerable<RibbonItem> ContextItems()
    {
        var has = () => shell.ActiveDocument is not null;
        ShellCommand Go(string header) => new(() => EditorTabSelector.SelectInMainWindow(header), has);

        const string op = RibbonTabs.ContextOperation;
        yield return new RibbonItem(op, "Создать", "Переход", SymbolRegular.TextBulletListLtr24,
            Cmd(a => a.Add(NodeKind.Step), a => a.CanAdd(NodeKind.Step)))
        { Id = "context.operation.addStep", Order = 0, ToolTip = "Добавить переход в конец выбранной операции" };
        yield return new RibbonItem(op, "Создать", "Операция ниже", SymbolRegular.Wrench24,
            Cmd(a => a.Add(NodeKind.Operation), a => a.CanAdd(NodeKind.Operation)))
        { Id = "context.operation.addOperation", Order = 1, DynamicMenu = AddOperationMenu, ToolTip = "Добавить новую операцию сразу после выбранной" };
        yield return new RibbonItem(op, "Создать", "Вставить выше", SymbolRegular.ArrowUp24, Cmd(a => a.InsertAbove(), a => a.CanInsertAbove))
        { Id = "context.operation.insertAbove", Order = 2, Large = false, ToolTip = "Вставить новую операцию перед выбранной" };
        yield return new RibbonItem(op, "Порядок", "Выше", SymbolRegular.ArrowUp24, Cmd(a => a.Move(-1), a => a.CanMove(-1)))
        { Id = "context.operation.up", Order = 10, Large = false, ToolTip = "Переместить операцию выше (Ctrl+↑ в дереве)" };
        yield return new RibbonItem(op, "Порядок", "Ниже", SymbolRegular.ArrowDown24, Cmd(a => a.Move(+1), a => a.CanMove(+1)))
        { Id = "context.operation.down", Order = 11, Large = false, ToolTip = "Переместить операцию ниже (Ctrl+↓ в дереве)" };
        yield return new RibbonItem(op, "Порядок", "Удалить", SymbolRegular.Delete24, Cmd(a => a.Delete(), a => a.CanDelete))
        { Id = "context.operation.delete", Order = 12, Large = false, ToolTip = "Удалить операцию со всеми переходами (с подтверждением)" };
        yield return new RibbonItem(op, "Перейти", "Нормирование", SymbolRegular.Timer24, Go("Трудовое нормирование"))
        { Id = "context.operation.norm", Order = 20, ToolTip = "Открыть вкладку «Трудовое нормирование» операции" };
        yield return new RibbonItem(op, "Перейти", "Эскизы", SymbolRegular.Image24, Go("Эскизы"))
        { Id = "context.operation.sketches", Order = 21, ToolTip = "Открыть эскизы операции" };
        yield return new RibbonItem(op, "Перейти", "Текст технологии", SymbolRegular.TextDescription24, Go("Текст технологии"))
        { Id = "context.operation.text", Order = 22, ToolTip = "Показать собранный текст операции, как он уйдёт в карту" };

        const string st = RibbonTabs.ContextStep;
        yield return new RibbonItem(st, "Создать", "Переход ниже", SymbolRegular.TextBulletListLtr24,
            Cmd(a => a.Add(NodeKind.Step), a => a.CanAdd(NodeKind.Step)))
        { Id = "context.step.addStep", Order = 0, ToolTip = "Добавить новый переход сразу после выбранного" };
        yield return new RibbonItem(st, "Создать", "Комментарий", SymbolRegular.Comment24,
            Cmd(a => a.Add(NodeKind.Comment), a => a.CanAdd(NodeKind.Comment)))
        { Id = "context.step.addComment", Order = 1, Large = false, ToolTip = "Добавить комментарий к переходу" };
        yield return new RibbonItem(st, "Создать", "Вставить выше", SymbolRegular.ArrowUp24, Cmd(a => a.InsertAbove(), a => a.CanInsertAbove))
        { Id = "context.step.insertAbove", Order = 2, Large = false, ToolTip = "Вставить новый переход перед выбранным" };
        yield return new RibbonItem(st, "Порядок", "Выше", SymbolRegular.ArrowUp24, Cmd(a => a.Move(-1), a => a.CanMove(-1)))
        { Id = "context.step.up", Order = 10, Large = false, ToolTip = "Переместить переход выше (Ctrl+↑ в дереве)" };
        yield return new RibbonItem(st, "Порядок", "Ниже", SymbolRegular.ArrowDown24, Cmd(a => a.Move(+1), a => a.CanMove(+1)))
        { Id = "context.step.down", Order = 11, Large = false, ToolTip = "Переместить переход ниже (Ctrl+↓ в дереве)" };
        yield return new RibbonItem(st, "Порядок", "Удалить", SymbolRegular.Delete24, Cmd(a => a.Delete(), a => a.CanDelete))
        { Id = "context.step.delete", Order = 12, Large = false, ToolTip = "Удалить переход (с подтверждением)" };
        yield return new RibbonItem(st, "Перейти", "Текст перехода", SymbolRegular.TextEditStyle24, Go("Текст перехода"))
        { Id = "context.step.text", Order = 20, ToolTip = "Открыть редактор текста перехода" };
        yield return new RibbonItem(st, "Перейти", "Режимы", SymbolRegular.Gauge24, Go("Режимы"))
        { Id = "context.step.modes", Order = 21, ToolTip = "Открыть режимы резания перехода" };
        yield return new RibbonItem(st, "Перейти", "Предпросмотр", SymbolRegular.Eye24, Go("Предпросмотр карт"))
        { Id = "context.step.preview", Order = 22, ToolTip = "Показать строки перехода в предпросмотре карт" };

        const string res = RibbonTabs.ContextResource;
        yield return new RibbonItem(res, "Ресурс", "К операции", SymbolRegular.ArrowCircleUpLeft24, Cmd(a => a.SelectOwner(), a => a.SelectedResource is not null))
        { Id = "context.resource.owner", Order = 0, ToolTip = "Выбрать операцию (переход), к которой относится ресурс" };
        yield return new RibbonItem(res, "Порядок", "Выше", SymbolRegular.ArrowUp24, Cmd(a => a.MoveResource(-1), a => a.CanMoveResource(-1)))
        { Id = "context.resource.up", Order = 10, Large = false, ToolTip = "Переместить ресурс выше в списке операции" };
        yield return new RibbonItem(res, "Порядок", "Ниже", SymbolRegular.ArrowDown24, Cmd(a => a.MoveResource(+1), a => a.CanMoveResource(+1)))
        { Id = "context.resource.down", Order = 11, Large = false, ToolTip = "Переместить ресурс ниже в списке операции" };
        yield return new RibbonItem(res, "Порядок", "Удалить", SymbolRegular.Delete24, Cmd(a => a.DeleteResource(), a => a.CanDeleteResource))
        { Id = "context.resource.delete", Order = 12, Large = false, ToolTip = "Удалить ресурс из операции (с подтверждением)" };

        const string mat = RibbonTabs.ContextMaterial;
        yield return new RibbonItem(mat, "Материал", "Исходные данные", SymbolRegular.DocumentData24,
            new ShellCommand(() =>
            {
                if (shell.ActiveDocument is not { } d) return;
                d.SelectedObject = d.Process;
                EditorTabSelector.SelectInMainWindow("Исходные данные");
            }, has))
        { Id = "context.material.source", Order = 0, ToolTip = "Открыть исходные данные: материал, заготовка, расчёт массы и КИМ" };
        yield return new RibbonItem(mat, "Порядок", "Выше", SymbolRegular.ArrowUp24, Cmd(a => a.MoveResource(-1), a => a.CanMoveResource(-1)))
        { Id = "context.material.up", Order = 10, Large = false, ToolTip = "Переместить материал выше в списке" };
        yield return new RibbonItem(mat, "Порядок", "Ниже", SymbolRegular.ArrowDown24, Cmd(a => a.MoveResource(+1), a => a.CanMoveResource(+1)))
        { Id = "context.material.down", Order = 11, Large = false, ToolTip = "Переместить материал ниже в списке" };
        yield return new RibbonItem(mat, "Порядок", "Удалить", SymbolRegular.Delete24, Cmd(a => a.DeleteResource(), a => a.CanDeleteResource))
        { Id = "context.material.delete", Order = 12, Large = false, ToolTip = "Удалить материал из исходных данных (с подтверждением)" };
    }

    private void ShowNumberingDialog()
    {
        if (shell.ActiveDocument is not { } doc) return;
        var dlg = new NumberingDialog(doc.Process.Numbering) { Owner = Application.Current?.MainWindow };
        if (dlg.ShowDialog() == true) doc.Execute(NumberingOps.SetSettings(dlg.Result));
    }
}
