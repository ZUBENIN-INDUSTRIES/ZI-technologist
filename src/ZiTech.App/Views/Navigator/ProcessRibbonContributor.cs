using System.Windows;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.Core.Ops;

namespace ZiTech.App.Views.Navigator;

/// <summary>
/// Кнопки ленты «Техпроцесс» (добавить операцию/переход/комментарий/ТИ, вставить выше, вверх/вниз, удалить,
/// буфер обмена, перенумеровать) и «Сервис → Автонумерация». Действуют на выбранный узел активного документа.
/// Клавиши Ins, Ctrl+Del, Ctrl+C/X/V, Ctrl+↑/↓ работают в навигаторе (в полях ввода они остаются клавишами текста).
/// </summary>
public sealed class ProcessRibbonContributor(IShell shell, NodeClipboard clipboard) : IRibbonContributor
{
    private ProcessActions? Actions => shell.ActiveDocument is { } d ? new ProcessActions(d, shell.Dialogs, clipboard) : null;

    private ShellCommand Cmd(Action<ProcessActions> run, Func<ProcessActions, bool> can) =>
        new(() => { if (Actions is { } a) run(a); }, () => Actions is { } a && can(a));

    public IEnumerable<RibbonItem> GetItems()
    {
        const string tab = RibbonTabs.Process;
        yield return new RibbonItem(tab, "Добавить", "Операция", SymbolRegular.Wrench24,
            Cmd(a => a.Add(NodeKind.Operation), a => a.CanAdd(NodeKind.Operation)))
        { Id = "process.addOperation", Order = 0, ToolTip = "Добавить операцию после выбранной (Ins в навигаторе)" };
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

        yield return new RibbonItem(RibbonTabs.Service, "Нумерация", "Автонумерация", SymbolRegular.TextNumberFormat24,
            new ShellCommand(ShowNumberingDialog, () => shell.ActiveDocument is { IsReadOnly: false }))
        { Id = "service.numbering", Order = 0, ToolTip = "Настройка автоматической нумерации операций и переходов" };
    }

    private void ShowNumberingDialog()
    {
        if (shell.ActiveDocument is not { } doc) return;
        var dlg = new NumberingDialog(doc.Process.Numbering) { Owner = Application.Current?.MainWindow };
        if (dlg.ShowDialog() == true) doc.Execute(NumberingOps.SetSettings(dlg.Result));
    }
}
