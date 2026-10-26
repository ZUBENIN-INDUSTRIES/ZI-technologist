using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Editors;
using ZiTech.Catalogs;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;

namespace ZiTech.App.Views.Attributes;

/// <summary>
/// Строки атрибутов поверх модели ТП. Каждая правка — одна отменяемая команда через
/// <see cref="DocumentViewModel.Execute"/>; значение, которое модель не приняла, остаётся прежним
/// (сетка перечитывает строку).
/// </summary>
internal static class AttributeRows
{
    public static AttributeRow Text(DocumentViewModel doc, object target, string key, string label, string property, bool catalog = false)
    {
        var info = target.GetType().GetProperty(property)!;
        return new AttributeRow(key, label, () => (string?)info.GetValue(target), v => Write(doc, target, property, (v ?? "").Trim()), HasCatalog: catalog, Target: target);
    }

    /// <summary>Число (<c>double?</c> — пусто допустимо) с единицей измерения.</summary>
    public static AttributeRow Number(DocumentViewModel doc, object target, string key, string label, string property, string? unit = null, bool required = false)
    {
        var info = target.GetType().GetProperty(property)!;
        return new AttributeRow(key, label, () => Numbers.Format((double?)info.GetValue(target)),
            v =>
            {
                if (!Numbers.TryParse(v, out var n) || (required && n is null)) return;
                Write(doc, target, property, required ? n!.Value : n);
            }, unit, Target: target);
    }

    /// <summary>Целое не меньше <paramref name="min"/>.</summary>
    public static AttributeRow Int(DocumentViewModel doc, object target, string key, string label, string property, int min = 0)
    {
        var info = target.GetType().GetProperty(property)!;
        return new AttributeRow(key, label, () => ((int)info.GetValue(target)!).ToString(),
            v => { if (int.TryParse((v ?? "").Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var n) && n >= min) Write(doc, target, property, n); }, Target: target);
    }

    /// <summary>Номер операции или перехода: ручной сохраняется автонумерацией, пустой — снова автоматический.</summary>
    public static AttributeRow Number(DocumentViewModel doc, Guid nodeId, string key, string label, Func<string> get) =>
        new(key, label, get, v => doc.Execute(NumberingOps.SetNumber(nodeId, (v ?? "").Trim())));

    public static void Write(DocumentViewModel doc, object target, string property, object? value)
    {
        var current = target.GetType().GetProperty(property)!.GetValue(target);
        if (Equals(current, value)) return;
        doc.Execute(ProcessOps.SetProperty(target, property, value));
    }

    // ── группы ресурсов ──

    public static AttributeGroup EquipmentGroup(DocumentViewModel doc, Equipment e, string title = "Оборудование") => new(title,
    [
        Text(doc, e, FieldKeys.EquipmentCode, "Код оборудования", nameof(Equipment.Code), true),
        Text(doc, e, FieldKeys.EquipmentName, "Наименование", nameof(Equipment.Name), true),
        Text(doc, e, FieldKeys.EquipmentModel, "Модель", nameof(Equipment.Model), true),
        Text(doc, e, FieldKeys.EquipmentCncDevice, "Устройство ЧПУ", nameof(Equipment.CncDevice), true),
        Text(doc, e, FieldKeys.EquipmentInventoryNo, "Инвентарный номер", nameof(Equipment.InventoryNo)),
        Number(doc, e, "equipment.maxSpindleRpm", "Макс. частота вращения", nameof(Equipment.MaxSpindleRpm), "об/мин"),
        Number(doc, e, "equipment.maxPowerKw", "Макс. мощность", nameof(Equipment.MaxPowerKw), "кВт"),
        Number(doc, e, "equipment.serviceAllowancePct", "Обслуживание рабочего места (а обс)", nameof(Equipment.ServiceAllowancePct), "%"),
    ]);

    public static AttributeGroup WorkerGroup(DocumentViewModel doc, Worker w, string title = "Профессия") => new(title,
    [
        Text(doc, w, FieldKeys.WorkerProfessionCode, "Код профессии", nameof(Worker.ProfessionCode), true),
        Text(doc, w, FieldKeys.WorkerProfession, "Профессия", nameof(Worker.Profession), true),
        Text(doc, w, FieldKeys.WorkerGrade, "Разряд работы", nameof(Worker.Grade)),
        Text(doc, w, FieldKeys.WorkerSm, "Условия труда (СМ)", nameof(Worker.Sm)),
        Text(doc, w, FieldKeys.WorkerUt, "Уровень труда (УТ)", nameof(Worker.Ut)),
        Int(doc, w, "worker.kr", "Количество рабочих (КР)", nameof(Worker.Kr)),
        Number(doc, w, "worker.kpc", "Количество одновременно обрабатываемых деталей (Кшт.)", nameof(Worker.Kpc), required: true),
    ]);

    public static string ToolingTitle(Tooling t) => t.Kind switch
    {
        ToolingKind.Fixture => "Приспособление",
        ToolingKind.Material => "Материал",
        ToolingKind.Coolant => "Материал (СОЖ)",
        _ => "Инструмент",
    };

    public static AttributeGroup ToolingGroup(DocumentViewModel doc, Tooling t, string? title = null)
    {
        var rows = new List<AttributeRow>
        {
            new("tooling.kind", "Вид оснастки", () => ToolingKinds.Code(t.Kind), v => SetKind(doc, t, v)),
            Text(doc, t, FieldKeys.ToolingName, "Наименование", nameof(Tooling.Name), true),
        };
        if (ToolingKinds.IsMaterial(t.Kind))
        {
            rows.Add(Text(doc, t, FieldKeys.ToolingStandard, "ГОСТ или ТУ", nameof(Tooling.Standard), true));
            rows.Add(Number(doc, t, "tooling.unit", "ЕН", nameof(Tooling.Unit)));
            rows.Add(Number(doc, t, "tooling.consumptionRate", "Норма расхода", nameof(Tooling.ConsumptionRate)));
            rows.Add(Text(doc, t, FieldKeys.ToolingConsumptionUnit, "Единица расхода", nameof(Tooling.ConsumptionUnit)));
        }
        else
        {
            rows.Add(Text(doc, t, FieldKeys.ToolingDesignation, "Обозначение", nameof(Tooling.Designation), true));
            rows.Add(Text(doc, t, FieldKeys.ToolingStandard, "ГОСТ или ТУ", nameof(Tooling.Standard), true));
            rows.Add(Number(doc, t, "tooling.quantity", "Количество", nameof(Tooling.Quantity), required: true));
        }
        return new AttributeGroup(title ?? ToolingTitle(t), rows);
    }

    /// <summary>Вид оснастки: код (РИ, ВИ…) или название; материал переключается только между «ВМ» и «СОЖ».</summary>
    private static void SetKind(DocumentViewModel doc, Tooling t, string? text)
    {
        var s = (text ?? "").Trim();
        var allowed = ToolingKinds.IsMaterial(t.Kind)
            ? new[] { ToolingKind.Material, ToolingKind.Coolant }
            : new[] { ToolingKind.CuttingTool, ToolingKind.AuxTool, ToolingKind.MeasuringTool, ToolingKind.Special, ToolingKind.Fixture, ToolingKind.Locksmith };
        foreach (var k in allowed)
            if (string.Equals(s, ToolingKinds.Code(k), StringComparison.CurrentCultureIgnoreCase)
                || string.Equals(s, ToolingKinds.Title(k), StringComparison.CurrentCultureIgnoreCase))
            {
                Write(doc, t, nameof(Tooling.Kind), k);
                return;
            }
    }

    /// <summary>Группы ресурсов: заголовок с порядковым номером, если ресурсов этого вида несколько.</summary>
    public static IEnumerable<AttributeGroup> ResourceGroups(DocumentViewModel doc, IReadOnlyList<Equipment> equipment,
        IReadOnlyList<Worker> workers, IReadOnlyList<Tooling> tooling)
    {
        for (var i = 0; i < equipment.Count; i++) yield return EquipmentGroup(doc, equipment[i], Numbered("Оборудование", i, equipment.Count));
        for (var i = 0; i < workers.Count; i++) yield return WorkerGroup(doc, workers[i], Numbered("Профессия", i, workers.Count));
        for (var i = 0; i < tooling.Count; i++) yield return ToolingGroup(doc, tooling[i], Numbered(ToolingTitle(tooling[i]), i, tooling.Count, "Оснастка"));
    }

    private static string Numbered(string title, int index, int count, string? prefix = null) =>
        count == 1 && prefix is null ? title : $"{prefix ?? title} {index + 1}" + (prefix is null ? "" : $": {title}");
}

/// <summary>Атрибуты корня ТП: «Информация о ТП» и «Стадия проектирования».</summary>
public sealed class ProcessAttributeSource : IAttributeSource
{
    public bool AppliesTo(object? target) => target is TechProcess;

    public IReadOnlyList<AttributeGroup> Build(EditorContext ctx)
    {
        var doc = ctx.Document;
        var info = doc.Process.Info;
        string Letter(int i) => i < info.Letters.Length ? info.Letters[i] : "";
        AttributeRow LetterRow(int i) => new($"process.letter{i + 1}", $"Литера {i + 1}", () => Letter(i), v =>
        {
            var value = (v ?? "").Trim();
            if (Letter(i) == value) return;
            var next = new string[3];
            for (var k = 0; k < 3; k++) next[k] = Letter(k);
            next[i] = value;
            doc.Execute(ProcessOps.SetProperty(info, nameof(ProcessInfo.Letters), next));
        });
        return
        [
            new("Технологический процесс",
            [
                AttributeRows.Text(doc, info, FieldKeys.ProcessProductDesignation, "Обозначение изделия", nameof(ProcessInfo.ProductDesignation)),
                AttributeRows.Text(doc, info, FieldKeys.ProcessProductName, "Наименование изделия", nameof(ProcessInfo.ProductName)),
                AttributeRows.Text(doc, info, FieldKeys.ProcessDocumentDesignation, "Обозначение тех. документации", nameof(ProcessInfo.DocumentDesignation)),
                AttributeRows.Text(doc, info, FieldKeys.ProcessOrganization, "Организация", nameof(ProcessInfo.Organization)),
                new(FieldKeys.ProcessNote, "Примечание", () => info.Note, v => AttributeRows.Write(doc, info, nameof(ProcessInfo.Note), (v ?? "").TrimEnd())),
            ]),
            new("Стадия проектирования", [LetterRow(0), LetterRow(1), LetterRow(2)]),
        ];
    }
}

/// <summary>Атрибуты операции (номер, код, наименование, размещение) и всех её ресурсов.</summary>
public sealed class OperationAttributeSource : IAttributeSource
{
    public bool AppliesTo(object? target) => target is Operation;

    public IReadOnlyList<AttributeGroup> Build(EditorContext ctx)
    {
        var doc = ctx.Document;
        var op = (Operation)ctx.Target;
        var groups = new List<AttributeGroup>
        {
            new("Операция",
            [
                AttributeRows.Number(doc, op.Id, "operation.number", "Номер операции", () => op.Number),
                AttributeRows.Text(doc, op, FieldKeys.OperationCode, "Код операции", nameof(Operation.Code), true),
                AttributeRows.Text(doc, op, FieldKeys.OperationName, "Операция", nameof(Operation.Name), true),
                AttributeRows.Text(doc, op, FieldKeys.OperationIotNumber, "Номер ИОТ", nameof(Operation.IotNumber)),
            ]),
            new("Размещение",
            [
                AttributeRows.Text(doc, op, FieldKeys.OperationWorkshop, "Номер цеха", nameof(Operation.Workshop)),
                AttributeRows.Text(doc, op, FieldKeys.OperationSection, "Номер участка", nameof(Operation.Section)),
                AttributeRows.Text(doc, op, FieldKeys.OperationWorkplace, "Рабочее место", nameof(Operation.Workplace)),
                AttributeRows.Int(doc, op, "operation.koid", "КОИД", nameof(Operation.Koid), 1),
            ]),
        };
        groups.AddRange(AttributeRows.ResourceGroups(doc, op.Equipment, op.Workers, op.Tooling));
        return groups;
    }
}

/// <summary>Атрибуты перехода: номер и оснащение.</summary>
public sealed class StepAttributeSource : IAttributeSource
{
    public bool AppliesTo(object? target) => target is Step;

    public IReadOnlyList<AttributeGroup> Build(EditorContext ctx)
    {
        var doc = ctx.Document;
        var step = (Step)ctx.Target;
        var groups = new List<AttributeGroup>
        {
            new("Переход", [AttributeRows.Number(doc, step.Id, "step.number", "Номер перехода", () => step.Number)]),
        };
        groups.AddRange(AttributeRows.ResourceGroups(doc, [], [], step.Tooling));
        return groups;
    }
}

/// <summary>Атрибуты выбранного оборудования.</summary>
public sealed class EquipmentAttributeSource : IAttributeSource
{
    public bool AppliesTo(object? target) => target is Equipment;
    public IReadOnlyList<AttributeGroup> Build(EditorContext ctx) => [AttributeRows.EquipmentGroup(ctx.Document, (Equipment)ctx.Target)];
}

/// <summary>Атрибуты выбранной профессии.</summary>
public sealed class WorkerAttributeSource : IAttributeSource
{
    public bool AppliesTo(object? target) => target is Worker;
    public IReadOnlyList<AttributeGroup> Build(EditorContext ctx) => [AttributeRows.WorkerGroup(ctx.Document, (Worker)ctx.Target)];
}

/// <summary>Атрибуты выбранной оснастки.</summary>
public sealed class ToolingAttributeSource : IAttributeSource
{
    public bool AppliesTo(object? target) => target is Tooling;
    public IReadOnlyList<AttributeGroup> Build(EditorContext ctx) => [AttributeRows.ToolingGroup(ctx.Document, (Tooling)ctx.Target)];
}
