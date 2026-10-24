using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.App.Views.Dialogs;
using ZiTech.App.Views.StepText;
using ZiTech.Core.Model;

// Пространство имён ZiTech.App — чтобы App.ConfigureServices вызывал AddStepText() без правки блока using.
namespace ZiTech.App;

/// <summary>
/// Текст перехода (таск 03): редактор с объектами для перехода, комментария и ТИ, вкладка «Параметры»,
/// диалоги объектов и лента «Вставка» (Alt+S/R/T/A/M/P). Подключение: <c>services.AddStepText()</c> после навигатора.
/// </summary>
public static class StepTextModule
{
    public static IServiceCollection AddStepText(this IServiceCollection services)
    {
        services.AddSingleton<SymbolFavorites>();
        services.AddSingleton<IInlineObjectDialogs, InlineObjectDialogs>();
        services.AddSingleton<TextInsertService>();
        services.AddSingleton<IEditorTabProvider>(sp => new RichTextTabProvider("step.text", "Текст перехода", t => t is Step, false,
            sp.GetRequiredService<TextInsertService>(), sp.GetRequiredService<IInlineObjectDialogs>()));
        services.AddSingleton<IEditorTabProvider>(sp => new RichTextTabProvider("comment.text", "Комментарий", t => t is Comment, true,
            sp.GetRequiredService<TextInsertService>(), sp.GetRequiredService<IInlineObjectDialogs>()));
        services.AddSingleton<IEditorTabProvider>(sp => new RichTextTabProvider("instruction.text", "Технологическая инструкция", t => t is TechInstruction, true,
            sp.GetRequiredService<TextInsertService>(), sp.GetRequiredService<IInlineObjectDialogs>()));
        services.AddSingleton<IEditorTabProvider, StepParametersTabProvider>();
        services.AddSingleton<IRibbonContributor, TextInsertRibbon>();
        return services;
    }
}

/// <summary>Лента «Вставка»: объекты текста в позицию курсора (или в конец текста выбранного узла).</summary>
public sealed class TextInsertRibbon(TextInsertService service) : IRibbonContributor
{
    private ShellCommand Cmd(InlineKind kind) => new(() => service.Insert(kind), service.CanInsert);

    public IEnumerable<RibbonItem> GetItems()
    {
        const string tab = RibbonTabs.Insert;
        RibbonItem Item(string group, string label, SymbolRegular icon, InlineKind kind, int order, string tip, Key? key, bool large = true) =>
            new(tab, group, label, icon, Cmd(kind))
            {
                Id = "insert." + kind.ToString().ToLowerInvariant(),
                Order = order,
                ToolTip = tip,
                Gesture = key is { } k ? new KeyGesture(k, ModifierKeys.Alt) : null,
                Large = large,
            };

        yield return Item("Размеры", "Размер", SymbolRegular.Ruler24, InlineKind.Dimension, 0, "Линейный размер с квалитетом и отклонениями по ГОСТ 25346/25347", Key.S);
        yield return Item("Размеры", "Угол", SymbolRegular.Triangle24, InlineKind.Angle, 1, "Угловой размер", Key.A);
        yield return Item("Размеры", "Резьба", SymbolRegular.ArrowRotateClockwise24, InlineKind.Thread, 2, "Резьба (метрическая по ГОСТ 8724 и др.)", Key.T);
        yield return Item("Поверхность", "Шероховатость", SymbolRegular.LineStyle24, InlineKind.Roughness, 10, "Шероховатость поверхности (ГОСТ 2789)", Key.R);
        yield return Item("Поверхность", "Допуск формы", SymbolRegular.SquareHint24, InlineKind.FormTolerance, 11, "Допуск формы и расположения (ГОСТ 2.308)", Key.P);
        yield return Item("Прочее", "Маркер", SymbolRegular.NumberSymbolSquare24, InlineKind.Marker, 20, "Маркер — номер поверхности на эскизе «(N)»", Key.M, large: false);
        yield return Item("Прочее", "Величина", SymbolRegular.Scales24, InlineKind.Quantity, 21, "Измеряемая величина: значение и единица", null, large: false);
        yield return Item("Прочее", "Спецсимвол", SymbolRegular.MathSymbols24, InlineKind.Symbol, 22, "Таблица символов (⌀ ± ° × ≤ ≥ …) с избранным", null, large: false);
    }
}
