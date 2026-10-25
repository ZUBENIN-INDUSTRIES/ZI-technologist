using ZiTech.Core.Model;

namespace ZiTech.Catalogs;

/// <summary>
/// Ключи полей ввода: <c>&lt;объект&gt;.&lt;свойство&gt;</c>. Один ключ — это и <c>Hint.Key</c> подсказки, и ключ автодополнения.
/// Для каждого ключа известен справочник (<see cref="KindOf(string)"/>) или «история значений» (<see cref="UsesHistory"/>),
/// а также откуда брать уже введённые в ТП значения.
/// </summary>
public static class FieldKeys
{
    // ТП и деталь
    public const string ProcessProductDesignation = "process.productDesignation";
    public const string ProcessProductName = "process.productName";
    public const string ProcessDocumentDesignation = "process.documentDesignation";
    public const string ProcessOrganization = "process.organization";
    public const string ProcessNote = "process.note";
    public const string PartName = "part.name";
    public const string PartDesignation = "part.designation";
    public const string PartLength = "part.length";
    public const string PartWidth = "part.width";
    public const string PartHeight = "part.height";
    public const string PartMass = "part.mass";
    // операция
    public const string OperationName = "operation.name";
    public const string OperationCode = "operation.code";
    public const string OperationWorkshop = "operation.workshop";
    public const string OperationSection = "operation.section";
    public const string OperationWorkplace = "operation.workplace";
    public const string OperationIotNumber = "operation.iotNumber";
    // профессия
    public const string WorkerProfession = "worker.profession";
    public const string WorkerProfessionCode = "worker.professionCode";
    public const string WorkerGrade = "worker.grade";
    public const string WorkerSm = "worker.sm";
    public const string WorkerUt = "worker.ut";
    // оборудование
    public const string EquipmentName = "equipment.name";
    public const string EquipmentModel = "equipment.model";
    public const string EquipmentCode = "equipment.code";
    public const string EquipmentCncDevice = "equipment.cncDevice";
    public const string EquipmentInventoryNo = "equipment.inventoryNo";
    // оснастка всех видов (вид справочника — по Tooling.Kind цели), СОЖ — оснастка вида Coolant
    public const string ToolingName = "tooling.name";
    public const string ToolingDesignation = "tooling.designation";
    public const string ToolingStandard = "tooling.standard";
    public const string ToolingConsumptionUnit = "tooling.consumptionUnit";
    // материал и заготовка
    public const string MaterialName = "material.name";
    public const string MaterialGrade = "material.grade";
    public const string MaterialStandard = "material.standard";
    public const string MaterialHardness = "material.hardness";
    public const string MaterialUnit = "material.unit";
    public const string MaterialKd = "material.kd";
    public const string BlankCode = "blank.code";
    public const string BlankStandard = "blank.standard";
    public const string BlankSize = "blank.size";
    public const string BlankLength = "blank.length";
    // переход и подписанты
    public const string StepText = "step.text";
    public const string SignerName = "signer.name";
    public const string SignerRole = "signer.role";

    /// <summary>Значение «поле справочника = код записи» для <see cref="CatalogField"/>.</summary>
    public const string CodeField = "Code";

    internal sealed record Spec(CatalogKind? Kind, string? CatalogField, Func<TechProcess, object?, IEnumerable<ProcessValue>> FromProcess,
        IReadOnlyList<string>? Series = null, string? SeriesDetail = null);

    /// <summary>Значение из ТП: текст поля, код, пояснение, уточнение для дублей (модель, обозначение).</summary>
    internal sealed record ProcessValue(string Text, string? Code = null, string? Detail = null, string? Variant = null);

    private static readonly Dictionary<string, Spec> Specs = new(StringComparer.Ordinal)
    {
        [ProcessProductDesignation] = new(null, null, (p, _) => [new(p.Info.ProductDesignation)]),
        [ProcessProductName] = new(null, null, (p, _) => [new(p.Info.ProductName)]),
        [ProcessDocumentDesignation] = new(null, null, (p, _) => [new(p.Info.DocumentDesignation)]),
        [ProcessOrganization] = new(null, null, (p, _) => [new(p.Info.Organization)]),
        [ProcessNote] = new(null, null, (p, _) => [new(p.Info.Note)]),
        [PartName] = new(null, null, (p, _) => [new(p.Source.Part.Name)]),
        [PartDesignation] = new(null, null, (p, _) => [new(p.Source.Part.Designation)]),
        [PartLength] = new(null, null, (p, _) => [Num(p.Source.Part.Length)]),
        [PartWidth] = new(null, null, (p, _) => [Num(p.Source.Part.Width)]),
        [PartHeight] = new(null, null, (p, _) => [Num(p.Source.Part.Height)]),
        [PartMass] = new(null, null, (p, _) => [Num(p.Source.Part.Mass)]),

        [OperationName] = new(CatalogKind.Operation, null, (p, _) => p.Operations().Select(o => new ProcessValue(o.Name, o.Code))),
        [OperationCode] = new(CatalogKind.Operation, CodeField, (p, _) => p.Operations().Select(o => new ProcessValue(o.Code, o.Code, o.Name))),
        [OperationWorkshop] = new(null, null, (p, _) => p.Operations().Select(o => new ProcessValue(o.Workshop))),
        [OperationSection] = new(null, null, (p, _) => p.Operations().Select(o => new ProcessValue(o.Section))),
        [OperationWorkplace] = new(null, null, (p, _) => p.Operations().Select(o => new ProcessValue(o.Workplace))),
        [OperationIotNumber] = new(null, null, (p, _) => p.Operations().Select(o => new ProcessValue(o.IotNumber))),

        [WorkerProfession] = new(CatalogKind.Profession, null, (p, _) => Workers(p).Select(w => new ProcessValue(w.Profession, w.ProfessionCode))),
        [WorkerProfessionCode] = new(CatalogKind.Profession, CodeField, (p, _) => Workers(p).Select(w => new ProcessValue(w.ProfessionCode, w.ProfessionCode, w.Profession))),
        [WorkerGrade] = new(null, null, (p, _) => Workers(p).Select(w => new ProcessValue(w.Grade)), ["1", "2", "3", "4", "5", "6", "7", "8"], "разряд"),
        [WorkerSm] = new(null, null, (p, _) => Workers(p).Select(w => new ProcessValue(w.Sm))),
        [WorkerUt] = new(null, null, (p, _) => Workers(p).Select(w => new ProcessValue(w.Ut))),

        [EquipmentName] = new(CatalogKind.Equipment, null, (p, _) => Machines(p).Select(e => new ProcessValue(e.Name, e.Code, e.Model, e.Model))),
        [EquipmentModel] = new(CatalogKind.Equipment, "Model", (p, _) => Machines(p).Select(e => new ProcessValue(e.Model, e.Code, e.Name))),
        [EquipmentCode] = new(CatalogKind.Equipment, CodeField, (p, _) => Machines(p).Select(e => new ProcessValue(e.Code, e.Code, e.Name, e.Model))),
        [EquipmentCncDevice] = new(CatalogKind.Equipment, "CncDevice", (p, _) => Machines(p).Select(e => new ProcessValue(e.CncDevice))),
        [EquipmentInventoryNo] = new(null, null, (p, _) => Machines(p).Select(e => new ProcessValue(e.InventoryNo))),

        [ToolingName] = new(CatalogKind.CuttingTool, null, (p, t) => Tools(p, t).Select(x => new ProcessValue(x.Name, null, x.Designation, x.Designation))),
        [ToolingDesignation] = new(CatalogKind.CuttingTool, "Designation", (p, t) => Tools(p, t).Select(x => new ProcessValue(x.Designation, null, x.Name))),
        [ToolingStandard] = new(CatalogKind.CuttingTool, "Standard", (p, t) => Tools(p, t).Select(x => new ProcessValue(x.Standard))),
        [ToolingConsumptionUnit] = new(null, null, (p, t) => Tools(p, t).Select(x => new ProcessValue(x.ConsumptionUnit))),

        [MaterialName] = new(CatalogKind.Material, null, (p, _) => p.Source.Materials.Select(m => new ProcessValue(m.Name, null, m.Standard))),
        [MaterialGrade] = new(CatalogKind.Material, "Grade", (p, _) => p.Source.Materials.Select(m => new ProcessValue(m.Grade, null, m.Standard))),
        [MaterialStandard] = new(CatalogKind.Material, "Standard", (p, _) => p.Source.Materials.Select(m => new ProcessValue(m.Standard))),
        [MaterialHardness] = new(CatalogKind.Material, "Hardness", (p, _) => p.Source.Materials.Select(m => new ProcessValue(m.Hardness))),
        [MaterialUnit] = new(null, null, (p, _) => p.Source.Materials.Select(m => new ProcessValue(m.Unit)), ["1", "10", "100", "1000"], "единица нормирования"),
        [MaterialKd] = new(null, null, (p, _) => p.Source.Materials.Select(m => new ProcessValue(m.Kd))),
        [BlankCode] = new(CatalogKind.Blank, null, (p, _) => p.Source.Materials.Select(m => new ProcessValue(m.BlankCode))),
        [BlankStandard] = new(CatalogKind.Blank, "Standard", (_, _) => []),
        [BlankSize] = new(CatalogKind.Blank, "Sizes", (p, _) => p.Source.Materials.Select(m => new ProcessValue(m.BlankSize))),
        [BlankLength] = new(null, null, (p, _) => p.Source.Materials.Select(m => Num(m.BlankLength))),

        [StepText] = new(CatalogKind.StepTemplate, "Text", (_, _) => []),
        [SignerName] = new(CatalogKind.Signer, null, (p, _) => Signatures(p).Select(s => new ProcessValue(s.Name, null, s.Role))),
        [SignerRole] = new(CatalogKind.Signer, "Role", (p, _) => Signatures(p).Select(s => new ProcessValue(s.Role))),
    };

    /// <summary>Все известные ключи.</summary>
    public static IReadOnlyCollection<string> All => Specs.Keys;

    /// <summary>Справочник поля; null — справочника нет, значения из ТП и истории.</summary>
    public static CatalogKind? KindOf(string key) => Specs.TryGetValue(key, out var s) ? s.Kind : null;

    /// <summary>То же с учётом объекта: для оснастки вид берётся из <see cref="Tooling.Kind"/> (СОЖ, СИ, …).</summary>
    public static CatalogKind? KindOf(string key, object? target)
    {
        var k = KindOf(key);
        if (k is null || target is not Tooling t || !key.StartsWith("tooling.", StringComparison.Ordinal)) return k;
        return ToolingCatalog(t.Kind);
    }

    /// <summary>
    /// Какое поле записи справочника встаёт в поле ввода: null — наименование, <see cref="CodeField"/> — код,
    /// иначе ключ <see cref="CatalogItem.Fields"/> («Model», «Grade», «Standard», «Sizes» — ряд размеров).
    /// </summary>
    public static string? CatalogField(string key) => Specs.TryGetValue(key, out var s) ? s.CatalogField : null;

    /// <summary>Поле без справочника: подсказки — из ТП и последних значений поля (<see cref="IFieldHistory"/>).</summary>
    public static bool UsesHistory(string key) => KindOf(key) is null;

    /// <summary>Вид справочника для вида оснастки.</summary>
    public static CatalogKind ToolingCatalog(ToolingKind kind) => kind switch
    {
        ToolingKind.Fixture => CatalogKind.Fixture,
        ToolingKind.AuxTool => CatalogKind.AuxTool,
        ToolingKind.MeasuringTool => CatalogKind.MeasuringTool,
        ToolingKind.Material => CatalogKind.Material,
        ToolingKind.Coolant => CatalogKind.Coolant,
        _ => CatalogKind.CuttingTool,
    };

    internal static Spec? SpecOf(string key) => Specs.GetValueOrDefault(key);

    private static ProcessValue Num(double? v) =>
        new(v is { } d ? d.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') : "");

    private static IEnumerable<Worker> Workers(TechProcess p) => p.Operations().SelectMany(o => o.Workers);

    private static IEnumerable<Equipment> Machines(TechProcess p) => p.Operations().SelectMany(o => o.Equipment);

    private static IEnumerable<Tooling> Tools(TechProcess p, object? target)
    {
        var all = p.Operations().SelectMany(o => o.Tooling)
            .Concat(p.AllNodes().OfType<Step>().SelectMany(s => s.Tooling));
        return target is Tooling t ? all.Where(x => x.Kind == t.Kind) : all;
    }

    private static IEnumerable<Signature> Signatures(TechProcess p) =>
        p.Approvals.Default.Concat(p.Approvals.PerOperation.Values.SelectMany(v => v));
}
