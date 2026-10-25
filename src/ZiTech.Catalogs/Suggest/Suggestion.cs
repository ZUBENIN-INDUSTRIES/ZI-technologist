using ZiTech.Core.Model;

namespace ZiTech.Catalogs;

/// <summary>Откуда подсказка; порядок значений = порядок в списке.</summary>
public enum SuggestionSource
{
    /// <summary>Уже введено в этом ТП.</summary>
    Process,
    /// <summary>Свои справочники («Мои») и последние введённые значения поля (<see cref="IFieldHistory"/>).</summary>
    Mine,
    /// <summary>Встроенный стандартный справочник (только чтение) и ряды стандарта.</summary>
    Standard,
}

/// <summary>Строка списка автодополнения.</summary>
/// <param name="Text">Что встанет в поле (для поля кода — код, для поля модели — модель).</param>
/// <param name="Code">Код записи (операции, профессии, станка), если есть.</param>
/// <param name="Detail">Пояснение справа: название для поля кода, ГОСТ, плотность, пределы станка, «почему» совета.</param>
/// <param name="Item">Запись справочника, из которой взята строка (для заполнения связанных полей); null — из ТП или истории.</param>
/// <param name="Badge">Метка совета («обычно после Токарной», «типовая для Токарной»).</param>
public sealed record Suggestion(string Text, string? Code, string? Detail, SuggestionSource Source, CatalogItem? Item, string? Badge = null);

/// <summary>
/// Где идёт ввод: <paramref name="Process"/> — открытый ТП (значения из него), <paramref name="Target"/> — объект поля
/// (<see cref="Operation"/>, <see cref="Worker"/>, <see cref="Tooling"/>, <see cref="MaterialRow"/>…),
/// <paramref name="PreviousOperation"/> — операция, после которой вставляется новая (для советов).
/// </summary>
public sealed record SuggestContext(TechProcess? Process, object? Target, Operation? PreviousOperation = null);

/// <summary>Подсказки для поля по ключу (<see cref="FieldKeys"/>): ТП → Мои → Стандарт, без дублей.</summary>
public interface ISuggestionService
{
    IReadOnlyList<Suggestion> Suggest(string fieldKey, string text, SuggestContext ctx, int limit = 12);
}

/// <summary>
/// Последние значения поля, введённые пользователем в любых ТП (App хранит их в <c>AppSettings.Extra</c>).
/// Необязательная служба: без неё у полей без справочника остаются только значения из ТП.
/// </summary>
public interface IFieldHistory
{
    /// <summary>Значения поля, свежие первыми.</summary>
    IReadOnlyList<string> Recent(string fieldKey);
}
