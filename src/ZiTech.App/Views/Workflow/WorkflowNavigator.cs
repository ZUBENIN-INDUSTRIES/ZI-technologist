using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ZiTech.App.Shell;
using ZiTech.App.UI.Controls;
using ZiTech.App.UI.Hints;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Attributes;
using ZiTech.Core.Model;
using ZiTech.Core.Workflow;

namespace ZiTech.App.Views.Workflow;

/// <summary>
/// Переход к шагу маршрута: выбрать узел или ресурс ТП, открыть вкладку редактора (по Id провайдера — через его заголовок,
/// <see cref="EditorTabSelector"/>) и поставить курсор в поле (<see cref="AttributeGrid.Editor"/>; не нашлось — первое пустое
/// обязательное поле карточки; ключ — не поле карточки — элемент с таким AutomationId, например «+ Операция» пустого дерева).
/// </summary>
public sealed class WorkflowNavigator(IReadOnlyList<IEditorTabProvider> editorTabs, Func<DependencyObject?> root)
{
    /// <summary>Объект ТП по Id: узел, материал или ресурс операции/перехода; null — корень ТП.</summary>
    public static object Resolve(TechProcess p, Guid? id)
    {
        if (id is not { } g || g == p.Id) return p;
        if (p.Find(g) is { } node) return node;
        if (p.Source.Materials.FirstOrDefault(m => m.Id == g) is { } m) return m;
        foreach (var n in p.AllNodes())
        {
            switch (n)
            {
                case Operation op:
                    if (op.Equipment.FirstOrDefault(e => e.Id == g) is { } e) return e;
                    if (op.Workers.FirstOrDefault(w => w.Id == g) is { } w) return w;
                    if (op.Tooling.FirstOrDefault(t => t.Id == g) is { } t) return t;
                    break;
                case Step s when s.Tooling.FirstOrDefault(t => t.Id == g) is { } st:
                    return st;
            }
        }
        return p;
    }

    /// <summary>Перейти к цели шага в документе <paramref name="doc"/>. Ничего не блокирует: не нашлось — остаёмся где были.</summary>
    public void Navigate(DocumentViewModel doc, WorkflowTarget target)
    {
        doc.SelectedObject = Resolve(doc.Process, target.NodeId);
        if (target.EditorTabId is { } id && editorTabs.FirstOrDefault(t => t.Id == id) is { } tab)
            EditorTabSelector.Select(root(), tab.Title);
        FocusLater(target.FieldKey, attempts: 10);
    }

    /// <summary>Фокус — когда вкладка построена и показана: несколько попыток в простое диспетчера.</summary>
    private void FocusLater(string? key, int attempts)
    {
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (TryFocus(key) || attempts <= 1) return;
            FocusLater(key, attempts - 1);
        });
    }

    private bool TryFocus(string? key)
    {
        if (root() is not { } r) return true;
        var all = Descendants(r).OfType<FrameworkElement>().Where(e => e.IsVisible).ToList();
        var grids = all.OfType<AttributeGrid>().ToList();
        Control? field = null;
        if (key is not null)
            field = grids.Select(g => g.Editor(key)).FirstOrDefault(b => b is not null)
                ?? all.OfType<Control>().FirstOrDefault(c => AutomationProperties.GetAutomationId(c) == key || Hint.GetKey(c) == key);
        field ??= grids.SelectMany(g => g.Editors).FirstOrDefault(b => Required.GetIsMissing(b) && b.IsEnabled && !b.IsReadOnly);
        if (field is null) return key is null;   // поле не задано и пустых обязательных нет — фокус не нужен; задано — ждём построения вкладки
        field.BringIntoView();
        if (field.Focusable) field.Focus();
        if (field is TextBox box) box.SelectAll();
        return !field.Focusable || field.IsKeyboardFocused;
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        var stack = new Stack<DependencyObject>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var d = stack.Pop();
            yield return d;
            if (d is not Visual) continue;
            for (var i = VisualTreeHelper.GetChildrenCount(d) - 1; i >= 0; i--) stack.Push(VisualTreeHelper.GetChild(d, i));
        }
    }
}
