using System.Windows.Input;
using Wpf.Ui.Controls;

namespace ZiTech.App.Shell;

/// <summary>
/// Точка расширения ленты. Лента собирается из всех вкладчиков, зарегистрированных в DI:
/// <c>services.AddSingleton&lt;IRibbonContributor, МойВкладчик&gt;()</c>. Вкладчик создаётся после главного окна,
/// поэтому может принимать в конструкторе <see cref="IShell"/>.
/// Вкладка без кнопок не показывается. Кнопка, чей <see cref="RibbonItem.Id"/> совпадает с уже добавленной,
/// заменяет её (выигрывает зарегистрированный позже).
/// </summary>
public interface IRibbonContributor
{
    /// <summary>Кнопки этого модуля. Вызывается один раз при построении ленты.</summary>
    IEnumerable<RibbonItem> GetItems();
}

/// <summary>Вкладки ленты в порядке показа (история 4). Своя вкладка вне списка встаёт после них.</summary>
public static class RibbonTabs
{
    public const string Home = "Главная";
    public const string Process = "Техпроцесс";
    public const string Insert = "Вставка";
    public const string Catalogs = "Справочники";
    public const string Calculations = "Расчёты";
    public const string Documents = "Документы";
    public const string Kompas = "КОМПАС";
    public const string Service = "Сервис";
    public const string Help = "Справка";

    public static readonly IReadOnlyList<string> Order =
        [Home, Process, Insert, Catalogs, Calculations, Documents, Kompas, Service, Help];
}

/// <summary>
/// Кнопка ленты.
/// </summary>
/// <param name="Tab">Вкладка — одна из <see cref="RibbonTabs"/> или своя.</param>
/// <param name="Group">Подпись группы внутри вкладки («Файл», «Правка»…).</param>
/// <param name="Label">Подпись кнопки (по-русски).</param>
/// <param name="Icon">Иконка Fluent из WPF-UI (<see cref="SymbolRegular"/>, вариант …24).</param>
/// <param name="Command">Команда; доступность — через <see cref="ICommand.CanExecute"/>
/// (удобно <see cref="ShellCommand"/>, который сам перепроверяется при любой правке).</param>
public sealed record RibbonItem(string Tab, string Group, string Label, SymbolRegular Icon, ICommand Command)
{
    /// <summary>Ключ кнопки для замены; по умолчанию «вкладка/группа/подпись».</summary>
    public string Id { get; init; } = $"{Tab}/{Group}/{Label}";

    /// <summary>Подсказка; горячая клавиша дописывается к ней автоматически.</summary>
    public string? ToolTip { get; init; }

    /// <summary>Горячая клавиша — работает во всём окне, пока у команды CanExecute = true.</summary>
    public KeyGesture? Gesture { get; init; }

    /// <summary>
    /// Порядок внутри группы (меньше — левее). Группы вкладки упорядочены по наименьшему
    /// <see cref="Order"/> своих кнопок.
    /// </summary>
    public int Order { get; init; }

    /// <summary>Крупная кнопка (иконка над подписью); false — мелкая в столбик по три.</summary>
    public bool Large { get; init; } = true;

    /// <summary>Пункты выпадающего меню «▾» рядом с кнопкой (например «Сохранить как»). Их Tab/Group не используются.</summary>
    public IReadOnlyList<RibbonItem>? MenuItems { get; init; }

    /// <summary>Подсказка вместе с клавишей: «Сохранить (Ctrl+S)».</summary>
    public string FullToolTip
    {
        get
        {
            var text = ToolTip ?? Label;
            var keys = GestureText;
            return keys is null ? text : $"{text} ({keys})";
        }
    }

    /// <summary>Клавиша текстом, например «Ctrl+Shift+S».</summary>
    public string? GestureText => Gesture?.GetDisplayStringForCulture(System.Globalization.CultureInfo.CurrentUICulture);
}

/// <summary>Построенная лента: вкладки → группы → кнопки.</summary>
public sealed record RibbonTabModel(string Name, IReadOnlyList<RibbonGroupModel> Groups);

public sealed record RibbonGroupModel(string Name, IReadOnlyList<RibbonItem> Items);

/// <summary>Сборка ленты из вкладчиков (без WPF-элементов — проверяется тестами).</summary>
public static class RibbonModel
{
    public static IReadOnlyList<RibbonTabModel> Build(IEnumerable<IRibbonContributor> contributors)
    {
        // Порядок появления сохраняется; повтор Id заменяет кнопку на месте первой.
        var items = new List<RibbonItem>();
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var item in contributors.SelectMany(c => c.GetItems()))
        {
            if (index.TryGetValue(item.Id, out var i)) items[i] = item;
            else
            {
                index[item.Id] = items.Count;
                items.Add(item);
            }
        }

        int TabRank(string tab)
        {
            for (var i = 0; i < RibbonTabs.Order.Count; i++)
                if (RibbonTabs.Order[i] == tab) return i;
            return RibbonTabs.Order.Count;
        }

        return items
            .Select((item, seq) => (item, seq))
            .GroupBy(x => x.item.Tab)
            .OrderBy(g => TabRank(g.Key)).ThenBy(g => g.Min(x => x.seq))
            .Select(tab => new RibbonTabModel(tab.Key, tab
                .GroupBy(x => x.item.Group)
                .OrderBy(g => g.Min(x => x.item.Order)).ThenBy(g => g.Min(x => x.seq))
                .Select(g => new RibbonGroupModel(g.Key, g.OrderBy(x => x.item.Order).ThenBy(x => x.seq).Select(x => x.item).ToList()))
                .ToList()))
            .ToList();
    }

    /// <summary>Все кнопки с горячими клавишами (включая пункты меню) — для привязок окна.</summary>
    public static IEnumerable<RibbonItem> WithGestures(IEnumerable<RibbonTabModel> tabs) =>
        tabs.SelectMany(t => t.Groups).SelectMany(g => g.Items)
            .SelectMany(i => new[] { i }.Concat(i.MenuItems ?? []))
            .Where(i => i.Gesture is not null);
}
