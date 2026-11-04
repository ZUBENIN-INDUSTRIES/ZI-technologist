using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ZiTech.App.Shell;

/// <summary>
/// Перейти к вкладке редактора выбранного узла по её заголовку (команды ленты «Расчёты» → «Режимы», «Нормирование»).
/// Ищется видимый <see cref="TabControl"/> окна с такой вкладкой — у неактивных документов вкладки скрыты.
/// </summary>
public static class EditorTabSelector
{
    /// <summary>Выбрать вкладку с заголовком <paramref name="header"/> под <paramref name="root"/>; false — не найдена.</summary>
    public static bool Select(DependencyObject? root, string header)
    {
        if (root is null) return false;
        foreach (var tabs in Descendants(root).OfType<TabControl>())
        {
            if (tabs is { IsVisible: false }) continue;
            var item = tabs.Items.OfType<TabItem>().FirstOrDefault(t => t.Header as string == header);
            if (item is null) continue;
            tabs.SelectedItem = item;
            return true;
        }
        return false;
    }

    /// <summary>Тот же поиск в главном окне программы.</summary>
    public static bool SelectInMainWindow(string header) => Select(Application.Current?.MainWindow, header);

    /// <summary>Обход визуального дерева от <paramref name="root"/> (сам корень — первым); общий для поиска вкладок и полей.</summary>
    internal static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        var stack = new Stack<DependencyObject>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var d = stack.Pop();
            yield return d;
            if (d is not Visual and not System.Windows.Media.Media3D.Visual3D) continue;
            for (var i = VisualTreeHelper.GetChildrenCount(d) - 1; i >= 0; i--) stack.Push(VisualTreeHelper.GetChild(d, i));
        }
    }
}
