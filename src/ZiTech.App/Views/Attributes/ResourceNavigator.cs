using System.Windows;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Document;
using ZiTech.App.Views.Workflow;
using ZiTech.Catalogs;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;

namespace ZiTech.App.Views.Attributes;

/// <summary>
/// «Открыть карточку ресурса»: выбрать ресурс, вкладку «Карточка» и поставить курсор в первое поле
/// (оснастка — «Наименование», станок — «Наименование», исполнитель — «Профессия»). Фокус ставит
/// <see cref="WorkflowNavigator.Open"/> — тот же механизм, что у подсказочного маршрута.
/// </summary>
public static class ResourceNavigator
{
    /// <summary>Первое поле карточки ресурса; null — не ресурс.</summary>
    public static string? FieldKeyOf(object resource) => resource switch
    {
        Tooling => FieldKeys.ToolingName,
        Equipment => FieldKeys.EquipmentName,
        Worker => FieldKeys.WorkerProfession,
        _ => null,
    };

    /// <summary>Открыть карточку <paramref name="resource"/>. <paramref name="from"/> — элемент, откуда пришёл запрос (ищется окно документа).</summary>
    public static void OpenCard(DocumentViewModel doc, object resource, DependencyObject? from = null)
    {
        var root = RootOf(doc, from);
        WorkflowNavigator.Open(doc, resource, AttributesTabProvider.TabTitle, FieldKeyOf(resource), () => root);
    }

    /// <summary>
    /// Добавить ресурс в список одной правкой и открыть его карточку. Отмена убирает ресурс и возвращает выбор туда,
    /// где он был до добавления (переход или операция).
    /// </summary>
    public static bool AddAndOpen<T>(DocumentViewModel doc, List<T> list, T item, DependencyObject? from = null) where T : class
    {
        // Окно ищется до правки: элемент-источник (строка таблицы) после неё может быть пересоздан.
        var root = RootOf(doc, from);
        if (!doc.Execute(new SelectBackOnUndo(doc, ResourceOps.Add(list, item), item, doc.SelectedObject))) return false;
        WorkflowNavigator.Open(doc, item, AttributesTabProvider.TabTitle, FieldKeyOf(item), () => root);
        return true;
    }

    /// <summary>Вид документа: от элемента-источника, иначе в окне, где этот документ активен; не нашлось — null (только выбор).</summary>
    internal static DependencyObject? RootOf(DocumentViewModel doc, DependencyObject? from)
    {
        var window = from is null ? null : from as Window ?? Window.GetWindow(from);
        // Окна приложения доступны только из его потока (правка из фонового потока — только выбор, без фокуса).
        if (window is null && Application.Current is { } app && app.CheckAccess())
            window = app.Windows.OfType<Window>().FirstOrDefault(w => w.DataContext is MainViewModel m && ReferenceEquals(m.ActiveDocument, doc));
        if (window is null) return null;
        return EditorTabSelector.Descendants(window).OfType<DocumentView>().FirstOrDefault(v => v.IsVisible) ?? (DependencyObject)window;
    }

    /// <summary>Правка-обёртка: после отмены выбранный (уже удалённый) ресурс уступает выбор прежнему объекту.</summary>
    private sealed class SelectBackOnUndo(DocumentViewModel doc, IEditCommand inner, object item, object back) : IEditCommand
    {
        public string Title => inner.Title;
        public void Do(TechProcess p) => inner.Do(p);

        public void Undo(TechProcess p)
        {
            inner.Undo(p);
            if (ReferenceEquals(doc.SelectedObject, item)) doc.SelectedObject = back;
        }
    }
}
