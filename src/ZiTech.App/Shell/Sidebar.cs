using Wpf.Ui.Controls;

namespace ZiTech.App.Shell;

/// <summary>
/// Кнопка узкой боковой панели слева (44 px): «Дерево ТП», «Исходные данные», «Комплект карт», «Справочники»…
/// Регистрируется в DI одиночкой; кнопка с тем же <see cref="Id"/>, зарегистрированная позже, заменяет прежнюю.
/// </summary>
public interface ISidebarItemProvider
{
    string Id { get; }
    /// <summary>Подпись (подсказка кнопки).</summary>
    string Title { get; }
    SymbolRegular Icon { get; }
    /// <summary>Порядок сверху вниз.</summary>
    int Order { get; }
    /// <summary>Открыть раздел.</summary>
    void Activate(IShell shell);
}

/// <summary>Поиск по всем справочникам (Ctrl+K, поле в строке вкладок документов).</summary>
public interface IGlobalSearch
{
    /// <summary>Открыть поиск (поставить курсор в поле поиска).</summary>
    void Open(IShell shell);
}

/// <summary>
/// Признак вкладки редактора, чей View один на документ и не пересоздаётся при смене выбранного объекта
/// (предпросмотр карт: перестраивать листы на каждый щелчок по дереву дорого). Сам следит за
/// <see cref="ViewModels.DocumentViewModel.SelectedObject"/>.
/// </summary>
public interface IPersistentEditorTab
{
}

/// <summary>
/// Кнопки построенной ленты по Id — чтобы боковая панель и меню «Файл» вызывали команды модулей, не зная их классов.
/// Заполняется главным окном.
/// </summary>
public sealed class RibbonRegistry
{
    private readonly Dictionary<string, RibbonItem> _items = new(StringComparer.Ordinal);

    public void Register(IEnumerable<RibbonItem> items)
    {
        foreach (var i in items) _items[i.Id] = i;
    }

    public RibbonItem? Find(string id) => _items.GetValueOrDefault(id);

    /// <summary>Выполнить команду кнопки; false — кнопки нет или она недоступна.</summary>
    public bool Execute(string id)
    {
        if (Find(id) is not { } item || !item.Command.CanExecute(null)) return false;
        item.Command.Execute(null);
        return true;
    }
}
