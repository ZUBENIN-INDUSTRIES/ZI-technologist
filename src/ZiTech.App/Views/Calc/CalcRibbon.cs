using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.Core.Model;

namespace ZiTech.App.Views.Calc;

/// <summary>
/// Вкладка ленты «Расчёты»: переход к вкладкам «Режимы» (переход) и «Трудовое нормирование» выбранного узла.
/// Нормирование для узла без этой вкладки открывается на корне ТП (таблица по всему дереву).
/// </summary>
public sealed class CalcRibbon(IShell shell, IEnumerable<IEditorTabProvider> tabs) : IRibbonContributor
{
    public const string ModesTabId = "step.modes";
    public const string NormTabId = "norm";

    /// <summary>Выбор вкладки редактора по заголовку (в тестах — подмена).</summary>
    internal Func<string, bool> SelectTab { get; set; } = EditorTabSelector.SelectInMainWindow;

    public IEnumerable<RibbonItem> GetItems()
    {
        const string tab = RibbonTabs.Calculations;
        yield return new RibbonItem(tab, "Расчёты", "Режимы", SymbolRegular.Gauge24,
            new ShellCommand(() => Go(ModesTabId), () => Provider(ModesTabId) is { } p && shell.ActiveDocument is { } d && p.AppliesTo(d.SelectedObject)))
        {
            Id = "calc.modes", Order = 0,
            ToolTip = "Режимы резания выбранного перехода: n, V, Sм, То и строка режима",
        };
        yield return new RibbonItem(tab, "Расчёты", "Нормирование", SymbolRegular.Timer24,
            new ShellCommand(() => Go(NormTabId), () => shell.ActiveDocument is not null && Provider(NormTabId) is not null))
        {
            Id = "calc.norm", Order = 1,
            ToolTip = "Трудовое нормирование выбранного узла (То, Тв, Тшт, Тпз, Тшт.к)",
        };
        yield return new RibbonItem(tab, "Расчёты", "Заготовка и КИМ", SymbolRegular.Cube24,
            new ShellCommand(() => GoToSource(), () => shell.ActiveDocument is not null && Provider(SourceTabId) is not null))
        {
            Id = "calc.blank", Order = 2,
            ToolTip = "Материал и заготовка: размер из ряда стандарта, масса, норма расхода и КИМ",
        };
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

    /// <summary>Открыть вкладку <paramref name="id"/> у выбранного узла (нормирование — при необходимости у корня ТП).</summary>
    internal bool Go(string id)
    {
        if (shell.ActiveDocument is not { } doc || Provider(id) is not { } p) return false;
        if (!p.AppliesTo(doc.SelectedObject))
        {
            if (id != NormTabId || !p.AppliesTo(doc.Process)) return false;
            doc.SelectedObject = doc.Process;
        }
        return SelectTab(p.Title);
    }
}
