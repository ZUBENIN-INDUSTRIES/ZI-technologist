namespace ZiTech.Catalogs;

/// <summary>Вид справочника.</summary>
/// <remarks>Новые виды — только в конец: число вида хранится в <c>catalogs.db</c>.</remarks>
public enum CatalogKind
{
    Equipment, Profession, Operation, Fixture, CuttingTool, AuxTool, MeasuringTool, Material, Coolant, StepTemplate, Signer,
    /// <summary>Сортамент заготовок (вид, стандарт, ряд размеров).</summary>
    Blank,
    /// <summary>Правила советов «после операции обычно следует»; в окне справочников не показывается.</summary>
    NextOperation,
}

/// <summary>Группа справочника (дерево). <see cref="ParentId"/> null — корневая.</summary>
public sealed record CatalogGroup(long Id, CatalogKind Kind, long? ParentId, string Name);

/// <summary>Запись справочника. <see cref="Id"/> = 0 — ещё не сохранена. Ключи <see cref="Fields"/> — из <see cref="CatalogSchema"/>.</summary>
/// <remarks>Записи стандартного слоя (<see cref="IStandardCatalog"/>) — <see cref="IsStandard"/> = true, Id отрицательные и
/// стабильные между запусками; их нельзя сохранять в <see cref="ICatalogStore"/> как есть — копия в «Мои» делается с Id = 0
/// и <see cref="IsStandard"/> = false.</remarks>
public sealed record CatalogItem(long Id, CatalogKind Kind, long? GroupId, string Code, string Name, Dictionary<string, string> Fields)
{
    /// <summary>Запись встроенного стандартного справочника (только чтение); false — «Мои».</summary>
    public bool IsStandard { get; init; }
}

/// <summary>Описание дополнительного поля вида справочника.</summary>
/// <param name="Key">Ключ в <see cref="CatalogItem.Fields"/> (английский).</param>
/// <param name="Label">Подпись в карточке и заголовок колонки Excel.</param>
/// <param name="Multiline">Многострочный текст (шаблоны переходов).</param>
public sealed record FieldDef(string Key, string Label, bool Multiline = false);

/// <summary>Состав справочников: названия, подписи кода и наименования, дополнительные поля по видам.</summary>
public static class CatalogSchema
{
    /// <summary>Виды, которые видит пользователь (окно справочников, XLSX); без служебного <see cref="CatalogKind.NextOperation"/>.</summary>
    public static IReadOnlyList<CatalogKind> Kinds { get; } = Enum.GetValues<CatalogKind>().Where(k => k != CatalogKind.NextOperation).ToArray();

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
        CatalogKind.Blank => "Сортамент заготовок",
        CatalogKind.NextOperation => "Советы: следующая операция",
        _ => k.ToString(),
    };

    /// <summary>Подпись поля «Код» для вида.</summary>
    public static string CodeLabel(CatalogKind k) => k switch
    {
        CatalogKind.Profession => "Код профессии",
        CatalogKind.StepTemplate => "Краткое имя",
        CatalogKind.Signer => "Инициалы",
        CatalogKind.Blank => "Код заготовки",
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
            new("Type", "Тип станка"), new("Maker", "Изготовитель"),
        ],
        CatalogKind.Profession => [new("Grade", "Разряд"), new("Sm", "СМ"), new("Ut", "УТ")],
        CatalogKind.Operation =>
            [new("ProfessionCodes", "Коды профессий"), new("EquipmentType", "Тип оборудования"), new("StepKind", "Вид режимов")],
        CatalogKind.Fixture or CatalogKind.CuttingTool or CatalogKind.AuxTool or CatalogKind.MeasuringTool =>
            [new("Designation", "Обозначение"), new("Standard", "ГОСТ")],
        CatalogKind.Material =>
        [
            new("Grade", "Марка"), new("Standard", "ГОСТ"), new("Density", "Плотность, г/см³"), new("Hardness", "Твёрдость"),
            new("Group", "Группа материала"),
        ],
        CatalogKind.Coolant => [new("Standard", "ГОСТ"), new("Unit", "Ед. изм."), new("Designation", "Обозначение")],
        CatalogKind.StepTemplate =>
            [new("Text", "Текст шаблона", Multiline: true), new("StepKind", "Вид режимов"), new("Keyword", "Ключевое слово")],
        CatalogKind.Signer => [new("Role", "Должность"), new("Organization", "Организация")],
        CatalogKind.Blank =>
            [new("Shape", "Вид заготовки"), new("Standard", "ГОСТ"), new("Sizes", "Ряд размеров, мм"), new("SizeLabel", "Размер")],
        CatalogKind.NextOperation =>
            [new("After", "После операций"), new("Suggest", "Советовать"), new("SuggestCode", "Код операции"), new("Why", "Почему")],
        _ => [],
    };
}
