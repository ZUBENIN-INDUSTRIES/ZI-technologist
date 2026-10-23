using System.Windows;
using ZiTech.App.ViewModels;
using ZiTech.Core.Model;

namespace ZiTech.App.Shell;

// Точки расширения окна документа. Все провайдеры регистрируются в DI одиночками:
//   services.AddSingleton<IEditorTabProvider, OperationInfoTab>();
// Провайдер с тем же Id, зарегистрированный позже, заменяет прежний (так модуль подменяет встроенный).
// Созданный View, который (или чей DataContext) реализует IDisposable, освобождается при замене —
// там отписывайтесь от EditHistory.Changed.

/// <summary>Что открыто в редакторе: документ и выбранный в навигаторе объект.</summary>
/// <param name="Document">Документ (модель, история правок, путь, «только чтение»).</param>
/// <param name="Target">Выбранный объект: <see cref="TechProcess"/> (корень) или <see cref="ProcessNode"/>
/// (<see cref="Operation"/>, <see cref="Step"/>, <see cref="Comment"/>, <see cref="TechInstruction"/>).</param>
/// <param name="Shell">Оболочка.</param>
public sealed record EditorContext(DocumentViewModel Document, object Target, IShell Shell);

/// <summary>
/// Вкладка редактора в центре окна для выбранного объекта («Информация о ТП», «Свойства», «Текст», «Режимы»…).
/// Вкладки всех провайдеров, для которых <see cref="AppliesTo"/> = true, показываются по <see cref="Order"/>.
/// Правка модели — только через <see cref="DocumentViewModel.Execute"/>; перечитывать модель — по
/// <see cref="DocumentViewModel.Changed"/>.
/// </summary>
public interface IEditorTabProvider
{
    /// <summary>Ключ для замены провайдера.</summary>
    string Id { get; }
    /// <summary>Заголовок вкладки.</summary>
    string Title { get; }
    /// <summary>Порядок вкладок (меньше — левее).</summary>
    int Order { get; }
    /// <summary>Показывать ли вкладку для объекта (например <c>target is Operation</c>).</summary>
    bool AppliesTo(object target);
    /// <summary>Создать View (с DataContext). Вызывается при каждом выборе объекта.</summary>
    FrameworkElement Create(EditorContext context);
}

/// <summary>Контекст панели документа.</summary>
/// <param name="Document">Документ, к окну которого относится панель.</param>
/// <param name="Shell">Оболочка.</param>
/// <param name="SetTitle">Сменить заголовок вкладки панели (например «Проверка ТП (3)»).</param>
public sealed record PanelContext(DocumentViewModel Document, IShell Shell, Action<string> SetTitle);

/// <summary>
/// Вкладка нижней панели документа («Проверка ТП», «Сообщения»). Панель сворачивается и меняет высоту;
/// создаётся один раз на окно документа.
/// </summary>
public interface IBottomPanelProvider
{
    string Id { get; }
    /// <summary>Начальный заголовок вкладки (дальше — через <see cref="PanelContext.SetTitle"/>).</summary>
    string Title { get; }
    int Order { get; }
    FrameworkElement Create(PanelContext context);
}

/// <summary>
/// Вкладка правой панели документа («Предпросмотр» карт). Нет ни одного провайдера — правой панели нет.
/// </summary>
public interface IRightPanelProvider
{
    string Id { get; }
    string Title { get; }
    int Order { get; }
    FrameworkElement Create(PanelContext context);
}

/// <summary>
/// Навигатор (дерево ТП) слева. Используется последний зарегистрированный — модуль навигатора
/// регистрирует свой и тем заменяет встроенное простое дерево. Выбор узла — запись в
/// <see cref="DocumentViewModel.SelectedObject"/>.
/// </summary>
public interface INavigatorProvider
{
    FrameworkElement Create(DocumentViewModel document, IShell shell);
}

/// <summary>
/// Элемент строки состояния (Тшт по ТП, «КОМПАС: подключён»…). Элементы стоят по <see cref="Order"/>
/// после встроенных (путь — 0, «только чтение» — 10). Элемент сам следит за
/// <see cref="IShell.ActiveDocumentChanged"/>.
/// </summary>
public interface IStatusBarItemProvider
{
    string Id { get; }
    int Order { get; }
    /// <summary>Создаётся один раз на окно.</summary>
    FrameworkElement Create(IShell shell);
}

/// <summary>Выбор провайдеров с учётом замены по Id (последний зарегистрированный побеждает).</summary>
public static class ProviderSet
{
    /// <summary>Провайдеры без дублей Id, по порядку.</summary>
    public static IReadOnlyList<T> Resolve<T>(IEnumerable<T> registered, Func<T, string> id, Func<T, int> order)
    {
        var byId = new Dictionary<string, (T Item, int Seq)>(StringComparer.Ordinal);
        var seq = 0;
        foreach (var p in registered)
        {
            var key = id(p);
            byId[key] = byId.TryGetValue(key, out var prev) ? (p, prev.Seq) : (p, seq);
            seq++;
        }
        return byId.Values.OrderBy(x => order(x.Item)).ThenBy(x => x.Seq).Select(x => x.Item).ToList();
    }

    /// <summary>Вкладки редактора для объекта.</summary>
    public static IReadOnlyList<IEditorTabProvider> EditorTabs(IEnumerable<IEditorTabProvider> registered, object target) =>
        Resolve(registered, p => p.Id, p => p.Order).Where(p => p.AppliesTo(target)).ToList();
}
