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

/// <summary>
/// Контекстная вкладка ленты (подсвечена акцентом, справа от обычных): видна, пока выбранный объект подходит
/// (<see cref="AppliesTo"/>). Кнопки на неё кладутся обычным <see cref="RibbonItem"/> с <c>Tab = Id</c>.
/// </summary>
/// <param name="Id">Ключ вкладки — его ставят в <see cref="RibbonItem.Tab"/> (например <c>context.operation</c>).</param>
/// <param name="Title">Заголовок («Операция»).</param>
/// <param name="AppliesTo">Подходит ли выбранный объект документа (null — документа нет).</param>
/// <param name="Order">Порядок среди контекстных вкладок.</param>
public sealed record RibbonContextTab(string Id, string Title, Func<object?, bool> AppliesTo, int Order);

/// <summary>
/// Точка расширения: модуль объявляет контекстные вкладки ленты. Вкладка с тем же Id, объявленная позже, заменяет прежнюю.
/// </summary>
public interface IRibbonContextContributor
{
    IEnumerable<RibbonContextTab> GetContextTabs();
}

/// <summary>
/// Вкладки ленты в порядке показа: Файл · Техпроцесс · КОМПАС · Сервис (+ контекстные справа).
/// Своя вкладка вне списка встаёт после них. Частые команды (Создать, Открыть, Сохранить, Отменить, Вернуть,
/// Сформировать PDF) — не на вкладках, а в панели быстрого доступа (<see cref="RibbonItem.QuickAccess"/>).
/// </summary>
public static class RibbonTabs
{
    public const string File = "Файл";
    public const string Process = "Техпроцесс";
    public const string Kompas = "КОМПАС";
    public const string Service = "Сервис";

    public static readonly IReadOnlyList<string> Order = [File, Process, Kompas, Service];

    /// <summary>Id встроенных контекстных вкладок.</summary>
    public const string ContextOperation = "context.operation";
    public const string ContextStep = "context.step";
    public const string ContextResource = "context.resource";
    public const string ContextMaterial = "context.material";

    /// <summary>Префикс Id контекстных вкладок: такие кнопки не попадают на обычные вкладки.</summary>
    public const string ContextPrefix = "context.";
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

    /// <summary>Ключ подсказки (тексты — <c>hints.ru.json</c>); по умолчанию <c>ribbon.{Id}</c>.</summary>
    public string? HintKey
    {
        get => _hintKey ?? $"ribbon.{Id}";
        init => _hintKey = value;
    }

    private readonly string? _hintKey;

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

    /// <summary>
    /// Меню «▾», которое строится при каждом открытии (например, «Добавить операцию» начинается с того, что обычно идёт следом).
    /// Если задано, заменяет <see cref="MenuItems"/>.
    /// </summary>
    public Func<IReadOnlyList<RibbonItem>>? DynamicMenu { get; init; }

    /// <summary>
    /// Не null — кнопка показывается ТОЛЬКО в панели быстрого доступа в заголовке окна (порядок = значение), на вкладке её нет.
    /// Tab/Group такой кнопки не используются; кнопки с разницей порядка больше 1 разделяются чертой.
    /// </summary>
    public int? QuickAccess { get; init; }

    /// <summary>Тумблер «вкл/выкл» (Сервис → Вид): команда переключает, состояние читается из <see cref="IsChecked"/>.</summary>
    public bool IsToggle { get; init; }

    /// <summary>Состояние тумблера; перечитывается после нажатия и при каждой перепроверке команд.</summary>
    public Func<bool>? IsChecked { get; init; }

    /// <summary>
    /// Кнопки нет нигде (ни на вкладке, ни в панели быстрого доступа) — работает только горячая клавиша <see cref="Gesture"/>.
    /// Для команд, чьё место уже занято другим элементом окна (F5 — вкладка «Предпросмотр карт»): не дублировать кнопкой.
    /// </summary>
    public bool KeyOnly { get; init; }

    /// <summary>
    /// Не null — вместо кнопки поле «значок, подпись, поле ввода или список» (Сервис → Автосохранение «Каждые, мин»).
    /// Всегда мелкое (столбцом по три); доступность — <see cref="ICommand.CanExecute"/> команды, сама команда не вызывается.
    /// </summary>
    public RibbonField? Field { get; init; }

    /// <summary>Вся кнопка открывает меню (<see cref="MenuItems"/>), своего действия у неё нет («Символы ▾»).</summary>
    public bool MenuOnly { get; init; }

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

/// <summary>
/// Поле ленты (<see cref="RibbonItem.Field"/>): значение читается <see cref="Get"/> при показе и после каждой перепроверки команд,
/// записывается <see cref="Set"/> по Enter, уходу фокуса или выбору из списка; после записи поле перечитывает значение
/// (так видно, к чему его ограничили).
/// </summary>
/// <param name="Get">Текущее значение текстом.</param>
/// <param name="Set">Принять введённое или выбранное значение.</param>
public sealed record RibbonField(Func<string> Get, Action<string> Set)
{
    /// <summary>Не null — выпадающий список с этими значениями; null — простое поле ввода.</summary>
    public Func<IReadOnlyList<string>>? Options { get; init; }

    /// <summary>В списке можно вписать своё значение (число, имя шрифта); false — только выбор из списка.</summary>
    public bool IsEditable { get; init; } = true;

    /// <summary>Ширина поля, px.</summary>
    public double Width { get; init; } = 64;
}

/// <summary>Построенная лента: вкладки → группы → кнопки.</summary>
public sealed record RibbonTabModel(string Name, IReadOnlyList<RibbonGroupModel> Groups);

public sealed record RibbonGroupModel(string Name, IReadOnlyList<RibbonItem> Items);

/// <summary>Построенная контекстная вкладка: объявление и группы кнопок.</summary>
public sealed record RibbonContextTabModel(RibbonContextTab Tab, IReadOnlyList<RibbonGroupModel> Groups);

/// <summary>Сборка ленты из вкладчиков (без WPF-элементов — проверяется тестами).</summary>
public static class RibbonModel
{
    /// <summary>Обычные вкладки: «Файл» первой, затем по <see cref="RibbonTabs.Order"/>; кнопки контекстных вкладок сюда не входят.</summary>
    public static IReadOnlyList<RibbonTabModel> Build(IEnumerable<IRibbonContributor> contributors, IEnumerable<RibbonContextTab>? contextTabs = null)
    {
        var context = (contextTabs ?? []).Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
        bool IsContext(string tab) => context.Contains(tab) || tab.StartsWith(RibbonTabs.ContextPrefix, StringComparison.Ordinal);

        int TabRank(string tab)
        {
            for (var i = 0; i < RibbonTabs.Order.Count; i++)
                if (RibbonTabs.Order[i] == tab) return i;
            return RibbonTabs.Order.Count;
        }

        return Merge(contributors)
            .Select((item, seq) => (item, seq))
            .Where(x => !IsContext(x.item.Tab) && x.item.QuickAccess is null && !x.item.KeyOnly)
            .GroupBy(x => x.item.Tab)
            .OrderBy(g => TabRank(g.Key)).ThenBy(g => g.Min(x => x.seq))
            .Select(tab => new RibbonTabModel(tab.Key, Groups(tab)))
            .ToList();
    }

    /// <summary>Контекстные вкладки, у которых есть кнопки, по <see cref="RibbonContextTab.Order"/>; повтор Id — заменяет.</summary>
    public static IReadOnlyList<RibbonContextTabModel> BuildContext(IEnumerable<IRibbonContributor> contributors, IEnumerable<RibbonContextTab> contextTabs)
    {
        var tabs = ProviderSet.Resolve(contextTabs, t => t.Id, t => t.Order);
        var items = Merge(contributors).Select((item, seq) => (item, seq)).Where(x => x.item.QuickAccess is null && !x.item.KeyOnly).ToList();
        return tabs
            .Select(t => new RibbonContextTabModel(t, Groups(items.Where(x => x.item.Tab == t.Id))))
            .Where(m => m.Groups.Count > 0)
            .ToList();
    }

    /// <summary>Кнопки панели быстрого доступа (<see cref="RibbonItem.QuickAccess"/> не null) по порядку; повтор Id — заменяет.</summary>
    public static IReadOnlyList<RibbonItem> QuickAccess(IEnumerable<IRibbonContributor> contributors) =>
        Merge(contributors).Where(i => i.QuickAccess is not null && !i.KeyOnly).OrderBy(i => i.QuickAccess).ToList();

    /// <summary>Команды только с горячей клавишей (<see cref="RibbonItem.KeyOnly"/>); повтор Id — заменяет.</summary>
    public static IReadOnlyList<RibbonItem> KeyOnly(IEnumerable<IRibbonContributor> contributors) =>
        Merge(contributors).Where(i => i.KeyOnly && i.Gesture is not null).ToList();

    /// <summary>Объявления контекстных вкладок всех вкладчиков.</summary>
    public static IReadOnlyList<RibbonContextTab> ContextTabs(IEnumerable<IRibbonContextContributor> contributors) =>
        ProviderSet.Resolve(contributors.SelectMany(c => c.GetContextTabs()), t => t.Id, t => t.Order);

    /// <summary>Все кнопки с горячими клавишами (включая пункты меню) — для привязок окна.</summary>
    public static IEnumerable<RibbonItem> WithGestures(IEnumerable<RibbonTabModel> tabs) =>
        WithGestures(tabs.SelectMany(t => t.Groups));

    /// <summary>То же для групп (в том числе контекстных вкладок).</summary>
    public static IEnumerable<RibbonItem> WithGestures(IEnumerable<RibbonGroupModel> groups) =>
        AllItems(groups).Where(i => i.Gesture is not null);

    /// <summary>Все кнопки и пункты их меню.</summary>
    public static IEnumerable<RibbonItem> AllItems(IEnumerable<RibbonGroupModel> groups) =>
        groups.SelectMany(g => g.Items).SelectMany(i => new[] { i }.Concat(i.MenuItems ?? []));

    // Порядок появления сохраняется; повтор Id заменяет кнопку на месте первой.
    private static List<RibbonItem> Merge(IEnumerable<IRibbonContributor> contributors)
    {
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
        return items;
    }

    private static IReadOnlyList<RibbonGroupModel> Groups(IEnumerable<(RibbonItem item, int seq)> items) =>
        items
            .GroupBy(x => x.item.Group)
            .OrderBy(g => g.Min(x => x.item.Order)).ThenBy(g => g.Min(x => x.seq))
            .Select(g => new RibbonGroupModel(g.Key, g.OrderBy(x => x.item.Order).ThenBy(x => x.seq).Select(x => x.item).ToList()))
            .ToList();
}
