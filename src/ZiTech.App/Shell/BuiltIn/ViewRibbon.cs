using Wpf.Ui.Controls;
using ZiTech.App.ViewModels;

namespace ZiTech.App.Shell.BuiltIn;

/// <summary>
/// «Сервис → Вид»: тумблеры «Дерево ТП» (<see cref="ShellLayout.NavigatorVisible"/>), «Подсказочный маршрут» (<see cref="MainViewModel.ShowWorkflowGuide"/>, сохраняется сразу),
/// «Правая панель» и «Нижняя панель» (те же, что кнопки в строке состояния).
/// </summary>
public sealed class ViewRibbonContributor(MainViewModel shell, ShellLayout layout) : IRibbonContributor
{
    public IEnumerable<RibbonItem> GetItems()
    {
        const string tab = RibbonTabs.Service;
        yield return new RibbonItem(tab, "Вид", "Дерево ТП", SymbolRegular.TextBulletListTree24,
            new ShellCommand(() => layout.NavigatorVisible = !layout.NavigatorVisible, () => shell.ActiveDocument is not null))
        {
            Id = "view.navigator", Order = 19, Large = false, IsToggle = true,
            IsChecked = () => shell.ActiveDocument is not null && layout.NavigatorVisible,
            ToolTip = "Показать или спрятать слева дерево операций и переходов",
        };
        yield return new RibbonItem(tab, "Вид", "Подсказочный маршрут", SymbolRegular.Map24,
            new ShellCommand(() => shell.ShowWorkflowGuide = !shell.ShowWorkflowGuide))
        {
            Id = "view.workflowGuide", Order = 20, Large = false, IsToggle = true, IsChecked = () => shell.ShowWorkflowGuide,
            ToolTip = "Показывать внизу, какой шаг ТП не заполнен и что ввести сейчас",
        };
        yield return new RibbonItem(tab, "Вид", "Правая панель", SymbolRegular.PanelRight24,
            new ShellCommand(() => shell.RightPanelVisible = !shell.RightPanelVisible))
        {
            Id = "view.rightPanel", Order = 21, Large = false, IsToggle = true, IsChecked = () => shell.RightPanelVisible,
            ToolTip = "Правая панель: эскиз операции или перехода и предпросмотр карт",
        };
        yield return new RibbonItem(tab, "Вид", "Нижняя панель", SymbolRegular.PanelBottom20,
            new ShellCommand(() => shell.BottomPanelVisible = !shell.BottomPanelVisible))
        {
            Id = "view.bottomPanel", Order = 22, Large = false, IsToggle = true, IsChecked = () => shell.BottomPanelVisible,
            ToolTip = "Проверка ТП, сообщения, связь с КОМПАС",
        };
    }
}
