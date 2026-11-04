using System.Globalization;
using System.Runtime.CompilerServices;
using ZiTech.App.ViewModels;
using ZiTech.Catalogs;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;

namespace ZiTech.App.UI.Autocomplete;

/// <summary>
/// Выбор строки списка заполняет связанные поля объекта одной командой (одна отмена). Строка без записи справочника
/// (из ТП, из истории) связанных полей не имеет — такой выбор только вставляет текст в поле.
/// </summary>
public interface ISuggestionApplier
{
    bool CanApply(string fieldKey);
    void Apply(string fieldKey, object target, Suggestion s, DocumentViewModel doc);
}

/// <summary>Общие приёмы заполнения: список правок собирается, затем исполняется одним <c>Composite</c>.</summary>
internal static class ApplierKit
{
    public static string Field(CatalogItem item, string key) =>
        item.Fields.TryGetValue(key, out var v) ? (v ?? "").Trim() : "";

    public static double? Number(CatalogItem item, string key) =>
        double.TryParse(Field(item, key).Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;

    /// <summary>Правка свойства, только если значение меняется и непусто (пустое поле записи не стирает введённое).</summary>
    public static void Set(List<IEditCommand> parts, object target, string property, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        var current = target.GetType().GetProperty(property)?.GetValue(target) as string;
        if (current != value.Trim()) parts.Add(ProcessOps.SetProperty(target, property, value.Trim()));
    }

    public static void Set(List<IEditCommand> parts, object target, string property, double? value)
    {
        if (value is null) return;
        var current = target.GetType().GetProperty(property)?.GetValue(target) as double?;
        if (current != value) parts.Add(ProcessOps.SetProperty(target, property, value));
    }

    /// <summary>Исполнить правки одной командой; заготовка ресурса (<see cref="PendingResources"/>) добавляется в модель ею же.</summary>
    public static void Run(DocumentViewModel doc, string title, List<IEditCommand> parts, object target)
    {
        if (parts.Count == 0) return;
        if (PendingResources.AttachCommand(target) is { } attach) parts.Insert(0, attach);
        doc.Execute(ProcessOps.Composite(title, [.. parts]));
    }
}

/// <summary>
/// Ресурс, которого ещё нет в модели: пустой раздел «Исполнитель» или «Оборудование» карточки операции держит заготовку
/// (<see cref="Worker"/>, <see cref="Equipment"/>, <see cref="Tooling"/>). Первая правка заготовки — ввод, выбор из
/// подсказки или справочника — добавляет её в операцию тем же шагом отмены.
/// </summary>
public static class PendingResources
{
    private static readonly ConditionalWeakTable<object, Func<IEditCommand?>> Attach = new();

    /// <summary>Пометить <paramref name="item"/> заготовкой; <paramref name="attach"/> — команда добавления в модель или null, если уже добавлен.</summary>
    public static T Register<T>(T item, Func<IEditCommand?> attach) where T : class
    {
        Attach.AddOrUpdate(item, attach);
        return item;
    }

    /// <summary>Команда добавления заготовки в модель; null — объект уже в модели или не заготовка.</summary>
    public static IEditCommand? AttachCommand(object? target) =>
        target is not null && Attach.TryGetValue(target, out var attach) ? attach() : null;

    /// <summary>Правка свойства объекта одной командой; у заготовки — вместе с её добавлением в модель.</summary>
    public static void Execute(DocumentViewModel doc, object target, IEditCommand edit)
    {
        if (AttachCommand(target) is { } attach) doc.Execute(ProcessOps.Composite(edit.Title, attach, edit));
        else doc.Execute(edit);
    }
}

/// <summary>Операция → название и код; типовая профессия операции встаёт первой в списке исполнителей.</summary>
public sealed class OperationApplier(ICatalogStore? mine, IStandardCatalog? standard) : ISuggestionApplier
{
    public bool CanApply(string fieldKey) => fieldKey is FieldKeys.OperationName or FieldKeys.OperationCode;

    public void Apply(string fieldKey, object target, Suggestion s, DocumentViewModel doc)
    {
        if (target is not Operation op || s.Item is not { } item) return;
        var parts = new List<IEditCommand>();
        ApplierKit.Set(parts, op, nameof(Operation.Name), item.Name);
        ApplierKit.Set(parts, op, nameof(Operation.Code), item.Code);
        AddProfession(parts, op, item);
        ApplierKit.Run(doc, "Операция из справочника", parts, target);
    }

    private void AddProfession(List<IEditCommand> parts, Operation op, CatalogItem item)
    {
        var code = ApplierKit.Field(item, "ProfessionCodes")
            .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (code is null || op.Workers.Any(w => w.ProfessionCode == code)) return;
        var profession = (standard?.Search(CatalogKind.Profession, code, 20) ?? []).Concat(mine?.Search(CatalogKind.Profession, code, 20) ?? [])
            .FirstOrDefault(p => p.Code.Trim() == code);
        if (profession is null) return;
        // Первая карточка исполнителя ещё пуста — занять её, иначе новая встаёт первой.
        if (op.Workers.Count > 0 && op.Workers[0] is { Profession.Length: 0, ProfessionCode.Length: 0 } empty)
        {
            parts.Add(ProcessOps.SetProperty(empty, nameof(Worker.ProfessionCode), code));
            parts.Add(ProcessOps.SetProperty(empty, nameof(Worker.Profession), profession.Name));
            if (SingleGrade(profession) is { } g) parts.Add(ProcessOps.SetProperty(empty, nameof(Worker.Grade), g));
            return;
        }
        var worker = new Worker { ProfessionCode = code, Profession = profession.Name, Grade = SingleGrade(profession) ?? "" };
        parts.Add(ProcessOps.SetProperty(op, nameof(Operation.Workers), op.Workers.Prepend(worker).ToList()));
    }

    internal static string? SingleGrade(CatalogItem profession) =>
        ApplierKit.Field(profession, "Grade") is { Length: 1 } g && char.IsDigit(g[0]) ? g : null;
}

/// <summary>Станок → наименование, модель, код, УЧПУ, пределы (nmax, Nmax).</summary>
public sealed class EquipmentApplier : ISuggestionApplier
{
    public bool CanApply(string fieldKey) => fieldKey is FieldKeys.EquipmentName or FieldKeys.EquipmentModel or FieldKeys.EquipmentCode;

    public void Apply(string fieldKey, object target, Suggestion s, DocumentViewModel doc)
    {
        if (target is not Equipment e || s.Item is not { } item) return;
        var parts = new List<IEditCommand>();
        ApplierKit.Set(parts, e, nameof(Equipment.Name), item.Name);
        ApplierKit.Set(parts, e, nameof(Equipment.Model), ApplierKit.Field(item, "Model"));
        ApplierKit.Set(parts, e, nameof(Equipment.Code), item.Code);
        ApplierKit.Set(parts, e, nameof(Equipment.CncDevice), ApplierKit.Field(item, "CncDevice"));
        ApplierKit.Set(parts, e, nameof(Equipment.MaxSpindleRpm), ApplierKit.Number(item, "MaxRpm"));
        ApplierKit.Set(parts, e, nameof(Equipment.MaxPowerKw), ApplierKit.Number(item, "MaxPowerKw"));
        ApplierKit.Run(doc, "Станок из справочника", parts, target);
    }
}

/// <summary>Профессия → наименование, код, разряд (если в записи он один).</summary>
public sealed class WorkerApplier : ISuggestionApplier
{
    public bool CanApply(string fieldKey) => fieldKey is FieldKeys.WorkerProfession or FieldKeys.WorkerProfessionCode;

    public void Apply(string fieldKey, object target, Suggestion s, DocumentViewModel doc)
    {
        if (target is not Worker w || s.Item is not { } item) return;
        var parts = new List<IEditCommand>();
        ApplierKit.Set(parts, w, nameof(Worker.Profession), item.Name);
        ApplierKit.Set(parts, w, nameof(Worker.ProfessionCode), item.Code);
        ApplierKit.Set(parts, w, nameof(Worker.Grade), OperationApplier.SingleGrade(item));
        ApplierKit.Set(parts, w, nameof(Worker.Sm), ApplierKit.Field(item, "Sm"));
        ApplierKit.Set(parts, w, nameof(Worker.Ut), ApplierKit.Field(item, "Ut"));
        ApplierKit.Run(doc, "Профессия из справочника", parts, target);
    }
}

/// <summary>Оснастка → наименование, обозначение, ГОСТ.</summary>
public sealed class ToolingApplier : ISuggestionApplier
{
    public bool CanApply(string fieldKey) => fieldKey is FieldKeys.ToolingName or FieldKeys.ToolingDesignation or FieldKeys.ToolingStandard;

    public void Apply(string fieldKey, object target, Suggestion s, DocumentViewModel doc)
    {
        if (target is not Tooling t || s.Item is not { } item) return;
        var parts = new List<IEditCommand>();
        ApplierKit.Set(parts, t, nameof(Tooling.Name), item.Name);
        var designation = ApplierKit.Field(item, "Designation");
        if (designation.Length == 0 && item.Kind is CatalogKind.CuttingTool or CatalogKind.AuxTool or CatalogKind.MeasuringTool or CatalogKind.Fixture)
            designation = item.Code;
        ApplierKit.Set(parts, t, nameof(Tooling.Designation), designation);
        ApplierKit.Set(parts, t, nameof(Tooling.Standard), ApplierKit.Field(item, "Standard"));
        if (item.Kind == CatalogKind.Coolant) ApplierKit.Set(parts, t, nameof(Tooling.ConsumptionUnit), ApplierKit.Field(item, "Unit"));
        ApplierKit.Run(doc, "Оснастка из справочника", parts, target);
    }
}

/// <summary>Материал → наименование (если пусто), марка, ГОСТ, твёрдость, плотность.</summary>
public sealed class MaterialApplier : ISuggestionApplier
{
    public bool CanApply(string fieldKey) => fieldKey is FieldKeys.MaterialName or FieldKeys.MaterialGrade or FieldKeys.MaterialStandard;

    public void Apply(string fieldKey, object target, Suggestion s, DocumentViewModel doc)
    {
        if (target is not MaterialRow m || s.Item is not { } item) return;
        var parts = new List<IEditCommand>();
        var grade = ApplierKit.Field(item, "Grade");
        ApplierKit.Set(parts, m, nameof(MaterialRow.Grade), grade.Length > 0 ? grade : item.Name);
        ApplierKit.Set(parts, m, nameof(MaterialRow.Standard), ApplierKit.Field(item, "Standard"));
        ApplierKit.Set(parts, m, nameof(MaterialRow.Hardness), ApplierKit.Field(item, "Hardness"));
        if (string.IsNullOrWhiteSpace(m.Name)) ApplierKit.Set(parts, m, nameof(MaterialRow.Name), item.Name);
        ApplierKit.Set(parts, m, nameof(MaterialRow.Density), ApplierKit.Number(item, "Density"));
        ApplierKit.Run(doc, "Материал из справочника", parts, target);
    }
}
