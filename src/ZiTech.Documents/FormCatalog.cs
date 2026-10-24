using ZiTech.Core.Model;
using ZiTech.Documents.Forms;

namespace ZiTech.Documents;

/// <summary>Шаблоны карт комплекта.</summary>
public static class FormCatalog
{
    private static readonly ICardForm[] Forms =
    [
        new TitlePageForm(),
        // Только формы с сеткой, снятой с образцов (docs/forms): МК ф.1 и ОК ф.2 добавятся вместе со своими сетками.
        new RouteCardForm(FormIds.RouteCard, "2"),
        new OperationCardForm(FormIds.OperationCard, "3"),
        new SketchCardForm(),
        new InspectionCardForm(),
    ];

    /// <summary>Все формы в порядке списка шаблонов.</summary>
    public static IReadOnlyList<ICardForm> All => Forms;

    /// <summary>Форма по идентификатору; нет такой — <see cref="KeyNotFoundException"/>.</summary>
    public static ICardForm Get(string formId) =>
        TryGet(formId) ?? throw new KeyNotFoundException($"Неизвестная форма карты «{formId}».");

    public static ICardForm? TryGet(string formId) =>
        Forms.FirstOrDefault(f => string.Equals(f.FormId, formId, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Комплект нового ТП: ТЛ, МК ф.2/1б, ОК ф.3/2а, КЭ ф.7/7а. Состав задан один раз — в <see cref="CardSet.CreateDefault"/>
    /// (Core не ссылается на Documents); здесь он только отдаётся вызывающим модуля карт.
    /// </summary>
    public static CardDef[] DefaultSet() => [.. CardSet.CreateDefault().Cards];
}
