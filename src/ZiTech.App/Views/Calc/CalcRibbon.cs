using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.Core.Calc;
using ZiTech.Core.Model;

namespace ZiTech.App.Views.Calc;

/// <summary>
/// Расчёты на ленте: «Техпроцесс → Расчёт» (Заготовка, Пересчитать всё) и контекстная «Переход → Рассчитать режим».
/// Вкладки «Режимы» и «Нормирование» открываются в редакторе — кнопками ленты их не повторяем.
/// </summary>
public sealed class CalcRibbon(IShell shell, IEnumerable<IEditorTabProvider> tabs) : IRibbonContributor
{
    /// <summary>Выбор вкладки редактора по заголовку (в тестах — подмена).</summary>
    internal Func<string, bool> SelectTab { get; set; } = EditorTabSelector.SelectInMainWindow;

    public IEnumerable<RibbonItem> GetItems()
    {
        yield return new RibbonItem(RibbonTabs.Process, "Расчёт", "Заготовка", SymbolRegular.Cube24,
            new ShellCommand(() => GoToSource(), () => shell.ActiveDocument is not null && Provider(SourceTabId) is not null))
        {
            Id = "calc.blank", Order = 50,
            ToolTip = "Материал и заготовка: размер из ряда стандарта, масса, норма расхода и КИМ",
        };
        yield return new RibbonItem(RibbonTabs.Process, "Расчёт", "Пересчитать всё", SymbolRegular.ArrowSync24,
            new ShellCommand(() => RecalculateAll(), () => shell.ActiveDocument is { IsReadOnly: false }))
        {
            Id = "process.recalcAll", Order = 51,
            ToolTip = "Пересчитать режимы резания и нормы времени всех переходов ТП одной командой; пропущенное — в «Сообщениях»",
        };

        yield return new RibbonItem(RibbonTabs.ContextStep, "Переход", "Рассчитать режим", SymbolRegular.Calculator24,
            new ShellCommand(() => RecalculateStep(), () => SelectedCuttingStep() is not null))
        {
            Id = "context.step.calcMode", Order = 1,
            ToolTip = "Пересчитать режим выбранного перехода по введённым параметрам (как «Рассчитать» на вкладке «Режимы»)",
        };
    }

    private Step? SelectedCuttingStep() =>
        shell.ActiveDocument is { IsReadOnly: false } d && d.SelectedObject is Step s && ModeKinds.IsCutting(s.Mode.Kind) ? s : null;

    /// <summary>«Рассчитать режим»: режим выбранного перехода одной командой. false — нечего считать или ничего не изменилось.</summary>
    internal bool RecalculateStep()
    {
        if (shell.ActiveDocument is not { } doc || SelectedCuttingStep() is not { } step) return false;
        return CalcOps.RecalculateStep(doc.Process, step) is { } command && doc.Execute(command);
    }

    /// <summary>
    /// «Пересчитать всё»: режимы и нормы всех переходов одной отменяемой командой; переходы без данных и превышение паспорта станка — в «Сообщения».
    /// </summary>
    internal void RecalculateAll()
    {
        if (shell.ActiveDocument is not { IsReadOnly: false } doc) return;
        var (command, skipped, warnings) = CalcOps.RecalculateAll(doc.Process);
        if (command is not null) doc.Execute(command);
        foreach (var line in skipped) shell.Log("Пересчитать всё — пропущено: " + line, MessageSeverity.Warning);
        foreach (var line in warnings) shell.Log("Пересчитать всё — " + line, MessageSeverity.Warning);
        shell.Log(command is null
            ? $"Пересчитать всё: режимы и нормы уже актуальны{(skipped.Count > 0 ? $", пропущено переходов: {skipped.Count}" : "")}."
            : $"Пересчитать всё: режимы и нормы пересчитаны{(skipped.Count > 0 ? $", пропущено переходов: {skipped.Count}" : "")}.");
    }

    public const string SourceTabId = "source.data";

    /// <summary>«Заготовка и КИМ»: «Исходные данные» ТП — таблица материалов с заготовкой, массой, нормой и КИМ.</summary>
    internal bool GoToSource()
    {
        if (shell.ActiveDocument is not { } doc || Provider(SourceTabId) is not { } p) return false;
        doc.SelectedObject = doc.Process;   // таблица материалов одна на ТП — открываем её у корня
        return SelectTab(p.Title);
    }

    private IEditorTabProvider? Provider(string id) => tabs.LastOrDefault(t => t.Id == id);
}
