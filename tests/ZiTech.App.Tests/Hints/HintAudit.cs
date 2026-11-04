using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using ZiTech.App.UI.Hints;

namespace ZiTech.App.Tests.Hints;

/// <summary>Обход визуального дерева: у каждой кнопки и поля должна быть подсказка с текстом (таск 09, истории 8, 9, 24).</summary>
internal static class HintAudit
{
    /// <summary>Нужна ли подсказка элементу: кнопки, поля, списки с вводом. Части шаблонов других элементов не в счёт.</summary>
    public static bool NeedsHint(DependencyObject o) =>
        o is FrameworkElement { TemplatedParent: null, IsVisible: true } and (ButtonBase or TextBoxBase or ComboBox or Slider)
        && o is not (RepeatButton or System.Windows.Controls.Primitives.DataGridColumnHeader);

    public static IEnumerable<DependencyObject> Walk(DependencyObject root)
    {
        yield return root;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var c in Walk(VisualTreeHelper.GetChild(root, i))) yield return c;
    }

    /// <summary>Описание элемента для сообщения: тип, имя, ближайшие хозяева.</summary>
    public static string Describe(DependencyObject o)
    {
        var chain = new List<string>();
        for (var p = VisualTreeHelper.GetParent(o); p is not null && chain.Count < 4; p = VisualTreeHelper.GetParent(p))
            if (p is Window or UserControl or TabItem or FrameworkElement { Name.Length: > 0 })
                chain.Add(p.GetType().Name);
        var name = AutomationProperties.GetName(o);
        if (string.IsNullOrEmpty(name) && o is ContentControl { Content: string s }) name = s;
        if (string.IsNullOrEmpty(name) && o is TextBox tb) name = "«" + tb.Text + "»";
        return $"{o.GetType().Name}[{name}] <- {string.Join("/", chain)}";
    }

    public static IEnumerable<string> Missing(DependencyObject root)
    {
        foreach (var o in Walk(root).Where(NeedsHint))
        {
            var key = Hint.GetKey(o);
            if (key is null) { yield return "нет ключа: " + Describe(o); continue; }
            var text = UiHints.Get(key);
            if (text is null) { yield return $"нет текста для {key}: " + Describe(o); continue; }
            var fe = (FrameworkElement)o;
            // G03: UI Automation видит поле по AutomationId = ключу и по имени
            var peer = UIElementAutomationPeer.CreatePeerForElement(fe);
            // Панель быстрого доступа: Hint.Key = ribbon.<Id>, AutomationId = qat.<Id> (T02, interfaces.md)
            var quick = key.StartsWith("ribbon.", StringComparison.Ordinal) ? "qat." + key["ribbon.".Length..] : null;
            if (peer is not null && peer.GetAutomationId() != key && peer.GetAutomationId() != quick) yield return $"AutomationId не ключ ({key}): " + Describe(o);
            if (peer is not null && string.IsNullOrWhiteSpace(peer.GetName())) yield return $"у элемента нет имени для UI Automation ({key}): " + Describe(o);
            if (o is TextBoxBase or ComboBox && string.IsNullOrWhiteSpace(text.Example) && string.IsNullOrWhiteSpace(text.Unit))
                yield return $"поле без примера и единиц ({key}): " + Describe(o);
            if (o is ButtonBase { Content: string label } && string.Equals(label.Trim('.', '…', ' '), text.Body.Trim('.', ' '), StringComparison.OrdinalIgnoreCase))
                yield return $"текст подсказки совпадает с подписью ({key}): " + Describe(o);
        }
    }

    /// <summary>Пройти все вкладки всех TabControl под корнем (рекурсивно) и собрать то, что без подсказок.</summary>
    public static void VisitTabs(FrameworkElement root, ISet<string> missing, int depth = 0)
    {
        root.UpdateLayout();
        foreach (var m in Missing(root)) missing.Add(m);
        if (depth > 3) return;
        foreach (var tabs in Walk(root).OfType<TabControl>().Where(t => t.IsVisible && t.TemplatedParent is null).ToList())
        {
            var old = tabs.SelectedIndex;
            for (var i = 0; i < tabs.Items.Count; i++)
            {
                if (tabs.Items[i] is TabItem { Visibility: not Visibility.Visible }) continue;
                tabs.SelectedIndex = i;
                tabs.UpdateLayout();
                WpfApp.PumpUntil(() => false, TimeSpan.FromMilliseconds(40));
                if (tabs.SelectedContent is FrameworkElement content) VisitTabs(content, missing, depth + 1);
                else foreach (var m in Missing(tabs)) missing.Add(m);
            }
            tabs.SelectedIndex = old;
        }
    }
}
