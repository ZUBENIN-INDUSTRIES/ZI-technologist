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
/// диалоги объектов и «Переход → Символы ▾» (Alt+S/R/T/A/M/P). Подключение: <c>services.AddStepText()</c> после навигатора.
/// </summary>
public static class StepTextModule
{
    public static IServiceCollection AddStepText(this IServiceCollection services)
    {
        services.AddSingleton<SymbolFavorites>();
        services.AddSingleton<IInlineObjectDialogs, InlineObjectDialogs>();
        services.AddSingleton<TextInsertService>();
        services.AddSingleton<IEditorTabProvider>(sp => new RichTextTabProvider("step.text", "Текст перехода", t => t is Step, false,
            sp.GetRequiredService<TextInsertService>(), sp.GetRequiredService<IInlineObjectDialogs>(), sp.GetService<IDimensionLinkActions>));
        services.AddSingleton<IEditorTabProvider>(sp => new RichTextTabProvider("comment.text", "Комментарий", t => t is Comment, true,
            sp.GetRequiredService<TextInsertService>(), sp.GetRequiredService<IInlineObjectDialogs>(), sp.GetService<IDimensionLinkActions>));
        services.AddSingleton<IEditorTabProvider>(sp => new RichTextTabProvider("instruction.text", "Технологическая инструкция", t => t is TechInstruction, true,
            sp.GetRequiredService<TextInsertService>(), sp.GetRequiredService<IInlineObjectDialogs>(), sp.GetService<IDimensionLinkActions>));
        services.AddSingleton<IEditorTabProvider, StepParametersTabProvider>();
        services.AddSingleton<IRibbonContributor, TextInsertRibbon>();
        return services;
    }
}

/// <summary>
/// Контекстная «Переход → Символы ▾»: объекты текста в позицию курсора (или в конец текста выбранного узла).
/// Клавиши Alt+S/R/T/A/M/P работают во всём окне — и в тексте комментария и ТИ.
/// </summary>
public sealed class TextInsertRibbon(TextInsertService service) : IRibbonContributor
{
    private ShellCommand Cmd(InlineKind kind) => new(() => service.Insert(kind), service.CanInsert);

    public IEnumerable<RibbonItem> GetItems()
    {
        const string tab = RibbonTabs.ContextStep;
        RibbonItem Item(string label, SymbolRegular icon, InlineKind kind, string tip, Key? key) =>
            new(tab, "Текст", label, icon, Cmd(kind))
            {
                Id = "insert." + kind.ToString().ToLowerInvariant(),
                ToolTip = tip,
                Gesture = key is { } k ? new KeyGesture(k, ModifierKeys.Alt) : null,
            };

        yield return new RibbonItem(tab, "Текст", "Символы", SymbolRegular.MathSymbols24, new ShellCommand(() => { }, service.CanInsert))
        {
            Id = "context.step.symbols",
            Order = 10,
            MenuOnly = true,
            ToolTip = "Вставить в текст перехода размер, шероховатость, допуск, резьбу, угол, символ…",
            MenuItems =
            [
                Item("Размер", SymbolRegular.Ruler24, InlineKind.Dimension, "Линейный размер с квалитетом и отклонениями по ГОСТ 25346/25347", Key.S),
                Item("Шероховатость", SymbolRegular.LineStyle24, InlineKind.Roughness, "Шероховатость поверхности (ГОСТ 2789)", Key.R),
                Item("Допуск формы", SymbolRegular.SquareHint24, InlineKind.FormTolerance, "Допуск формы и расположения (ГОСТ 2.308)", Key.P),
                Item("Резьба", SymbolRegular.ArrowRotateClockwise24, InlineKind.Thread, "Резьба (метрическая по ГОСТ 8724 и др.)", Key.T),
                Item("Угол", SymbolRegular.Triangle24, InlineKind.Angle, "Угловой размер", Key.A),
                Item("Символ…", SymbolRegular.MathSymbols24, InlineKind.Symbol, "Таблица символов (⌀ ± ° × ≤ ≥ …) с избранным", null),
                Item("Маркер", SymbolRegular.NumberSymbolSquare24, InlineKind.Marker, "Маркер — номер поверхности на эскизе «(N)»", Key.M),
                Item("Величина", SymbolRegular.Scales24, InlineKind.Quantity, "Измеряемая величина: значение и единица", null),
            ],
        };
    }
}
