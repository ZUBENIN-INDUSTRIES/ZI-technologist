using System.Windows.Input;
using ZiTech.App.Shell;

namespace ZiTech.App.Views.Attributes;

/// <summary>
/// Строка атрибута. <paramref name="Key"/> — ключ поля (<c>FieldKeys</c>), он же <c>Hint.Key</c> и ключ автодополнения.
/// <paramref name="Set"/> = null — только чтение; значение, не принятое моделью, строка вернёт на место.
/// <paramref name="Target"/> — объект строки (ресурс в группе операции), для автодополнения; null — объект вкладки.
/// </summary>
public sealed record AttributeRow(string Key, string Label, Func<string?> Get, Action<string?>? Set, string? Unit = null, bool HasCatalog = false, object? Target = null)
{
    /// <summary>Обязательное поле: пустое подсвечено рамкой <c>Zs.Warning</c> и пометкой «обязательно».</summary>
    public bool Required { get; init; }

    /// <summary>Варианты значения: не null — поле строится выпадающим списком (<c>ComboBox</c>), а не текстом.</summary>
    public IReadOnlyList<AttributeChoice>? Choices { get; init; }
}

/// <summary>Вариант выпадающего списка строки: <paramref name="Value"/> передаётся в <see cref="AttributeRow.Set"/>, <paramref name="ToolTip"/> — расшифровка при наведении.</summary>
public sealed record AttributeChoice(string Value, string Label, string ToolTip);

/// <summary>
/// Раздел карточки: строки под общим заголовком. Свёрнутый раздел показывает одну строку «▸ ✓ Заголовок  Сводка».
/// </summary>
public sealed record AttributeGroup(string Title, IReadOnlyList<AttributeRow> Rows)
{
    /// <summary>Строка-сводка свёрнутого раздела; null — сводки нет.</summary>
    public string? Summary { get; init; }

    /// <summary>Раздел заполнен: ✓ в заголовке; на узкой карточке свёрнут по умолчанию.</summary>
    public bool IsComplete { get; init; }

    /// <summary>Кнопки под строками раздела: «+ ещё станок», «+ Добавить ▾»…</summary>
    public IReadOnlyList<GroupAction> Actions { get; init; } = [];

    /// <summary>Ключ раздела (operation, equipment, worker, tooling, placement); по нему сетка помнит, свёрнут ли раздел.</summary>
    public string Key { get; init; } = "";

    /// <summary>
    /// Раздел-таблица: каждая строка таблицы — свои поля (ячейки) и кнопка удаления; <see cref="Rows"/> — те же поля подряд.
    /// null — обычный раздел «подпись — поле».
    /// </summary>
    public IReadOnlyList<AttributeTableRow>? Table { get; init; }

    /// <summary>Ресурс раздела: двойной щелчок по заголовку открывает его карточку (<see cref="ResourceNavigator.OpenCard"/>); null — нет.</summary>
    public object? Resource { get; init; }
}

/// <summary>Кнопка раздела. <paramref name="Key"/> — <c>Hint.Key</c>; <paramref name="Menu"/> не null — кнопка открывает меню из этих пунктов.</summary>
public sealed record GroupAction(string Key, string Label, ICommand Command, IReadOnlyList<GroupAction>? Menu = null);

/// <summary>
/// Строка раздела-таблицы: значок вида (<see cref="KindGlyph"/> — код вида, подсказка — <see cref="KindTitle"/>), поля-ячейки
/// (их <see cref="AttributeRow.Label"/> — заголовок колонки) и удаление строки.
/// </summary>
public sealed record AttributeTableRow(string KindGlyph, string KindTitle, IReadOnlyList<AttributeRow> Cells, GroupAction? Remove)
{
    /// <summary>Строка вида с <see cref="AttributeRow.Choices"/>: значок вида становится выпадающим списком; null — значок только для чтения.</summary>
    public AttributeRow? Kind { get; init; }

    /// <summary>Ресурс строки: двойной щелчок по её полям открывает его карточку; null — заготовка, открывать нечего.</summary>
    public object? Resource { get; init; }
}

/// <summary>Источник атрибутов объекта. Источники регистрируются в DI; берутся все, для которых <see cref="AppliesTo"/> истинно.</summary>
public interface IAttributeSource
{
    bool AppliesTo(object? target);
    IReadOnlyList<AttributeGroup> Build(EditorContext ctx);
}
