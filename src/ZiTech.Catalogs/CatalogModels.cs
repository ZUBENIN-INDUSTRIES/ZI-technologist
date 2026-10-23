namespace ZiTech.Catalogs;

/// <summary>Вид справочника.</summary>
public enum CatalogKind { Equipment, Profession, Operation, Fixture, CuttingTool, AuxTool, MeasuringTool, Material, Coolant, StepTemplate, Signer }

/// <summary>Группа справочника (дерево). <see cref="ParentId"/> null — корневая.</summary>
public sealed record CatalogGroup(long Id, CatalogKind Kind, long? ParentId, string Name);

/// <summary>Запись справочника. <see cref="Id"/> = 0 — ещё не сохранена. Ключи <see cref="Fields"/> — из <see cref="CatalogSchema"/>.</summary>
public sealed record CatalogItem(long Id, CatalogKind Kind, long? GroupId, string Code, string Name, Dictionary<string, string> Fields);

/// <summary>Описание дополнительного поля вида справочника.</summary>
/// <param name="Key">Ключ в <see cref="CatalogItem.Fields"/> (английский).</param>
/// <param name="Label">Подпись в карточке и заголовок колонки Excel.</param>
/// <param name="Multiline">Многострочный текст (шаблоны переходов).</param>
public sealed record FieldDef(string Key, string Label, bool Multiline = false);

/// <summary>Состав справочников: названия, подписи кода и наименования, дополнительные поля по видам.</summary>
public static class CatalogSchema
{
    public static IReadOnlyList<CatalogKind> Kinds { get; } = Enum.GetValues<CatalogKind>();

    public static string Title(CatalogKind k) => k switch
    {
        CatalogKind.Equipment => "Оборудование",
        CatalogKind.Profession => "Профессии",
        CatalogKind.Operation => "Операции",
        CatalogKind.Fixture => "Приспособления",
        CatalogKind.CuttingTool => "Режущий инструмент",
        CatalogKind.AuxTool => "Вспомогательный инструмент",
        CatalogKind.MeasuringTool => "Средства измерения",
        CatalogKind.Material => "Материалы",
        CatalogKind.Coolant => "СОЖ",
        CatalogKind.StepTemplate => "Шаблоны переходов",
        CatalogKind.Signer => "Подписанты",
        _ => k.ToString(),
    };

    /// <summary>Подпись поля «Код» для вида.</summary>
    public static string CodeLabel(CatalogKind k) => k switch
    {
        CatalogKind.Profession => "Код профессии",
        CatalogKind.StepTemplate => "Краткое имя",
        CatalogKind.Signer => "Инициалы",
        _ => "Код",
    };

    /// <summary>Подпись поля «Наименование» для вида.</summary>
    public static string NameLabel(CatalogKind k) => k switch
    {
        CatalogKind.Signer => "ФИО",
        _ => "Наименование",
    };

    public static IReadOnlyList<FieldDef> Fields(CatalogKind k) => k switch
    {
        CatalogKind.Equipment =>
        [
            new("Model", "Модель"), new("CncDevice", "Устройство ЧПУ"), new("InventoryNo", "Инвентарный номер"),
            new("MaxRpm", "nmax, об/мин"), new("MaxPowerKw", "Nmax, кВт"), new("ServicePct", "а обс, %"),
        ],
        CatalogKind.Profession => [new("Grade", "Разряд"), new("Sm", "СМ"), new("Ut", "УТ")],
        CatalogKind.Operation => [],
        CatalogKind.Fixture or CatalogKind.CuttingTool or CatalogKind.AuxTool or CatalogKind.MeasuringTool =>
            [new("Designation", "Обозначение"), new("Standard", "ГОСТ")],
        CatalogKind.Material => [new("Grade", "Марка"), new("Standard", "ГОСТ"), new("Density", "Плотность, г/см³"), new("Hardness", "Твёрдость")],
        CatalogKind.Coolant => [new("Standard", "ГОСТ"), new("Unit", "Ед. изм.")],
        CatalogKind.StepTemplate => [new("Text", "Текст шаблона", Multiline: true)],
        CatalogKind.Signer => [new("Role", "Должность"), new("Organization", "Организация")],
        _ => [],
    };
}
