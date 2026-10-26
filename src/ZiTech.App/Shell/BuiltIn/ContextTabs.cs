using ZiTech.Core.Model;

namespace ZiTech.App.Shell.BuiltIn;

/// <summary>
/// Встроенные контекстные вкладки ленты: «Операция», «Переход», «Ресурс», «Материал». Кнопки на них кладут модули
/// (<see cref="RibbonItem.Tab"/> = Id вкладки); вкладка без кнопок не показывается.
/// </summary>
public sealed class BuiltInContextTabs : IRibbonContextContributor
{
    public IEnumerable<RibbonContextTab> GetContextTabs() =>
    [
        new(RibbonTabs.ContextOperation, "Операция", o => o is Operation, 10),
        new(RibbonTabs.ContextStep, "Переход", o => o is Step, 20),
        new(RibbonTabs.ContextResource, "Ресурс", o => o is Equipment or Worker or Tooling, 30),
        new(RibbonTabs.ContextMaterial, "Материал", o => o is MaterialRow, 40),
    ];
}
