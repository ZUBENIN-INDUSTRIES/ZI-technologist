using ZiTech.App.Shell;
using ZiTech.App.UI.Autocomplete;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Editors;
using ZiTech.Catalogs;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;
using ZiTech.Core.Validation;
using ICommand = System.Windows.Input.ICommand;

namespace ZiTech.App.Views.Attributes;

/// <summary>
/// Строки атрибутов поверх модели ТП. Каждая правка — одна отменяемая команда через
/// <see cref="DocumentViewModel.Execute"/>; значение, которое модель не приняла, остаётся прежним
/// (сетка перечитывает строку).
/// </summary>
internal static class AttributeRows
{
    public static AttributeRow Text(DocumentViewModel doc, object target, string key, string label, string property, bool catalog = false, bool required = false)
    {
        var info = target.GetType().GetProperty(property)!;
        return new AttributeRow(key, label, () => (string?)info.GetValue(target), v => Write(doc, target, property, (v ?? "").Trim()), HasCatalog: catalog, Target: target)
        {
            Required = required,
        };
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
        // Заготовка ресурса (пустой раздел карточки операции) добавляется в операцию тем же шагом отмены.
        PendingResources.Execute(doc, target, ProcessOps.SetProperty(target, property, value));
    }

    // ── группы ресурсов ──

    public static AttributeGroup EquipmentGroup(DocumentViewModel doc, Equipment e, string title = "Оборудование", bool required = true) => new(title,
    [
        Text(doc, e, FieldKeys.EquipmentCode, "Код оборудования", nameof(Equipment.Code), true),
        Text(doc, e, FieldKeys.EquipmentName, "Наименование", nameof(Equipment.Name), true, required),
        Text(doc, e, FieldKeys.EquipmentModel, "Модель", nameof(Equipment.Model), true),
        Text(doc, e, FieldKeys.EquipmentCncDevice, "Устройство ЧПУ", nameof(Equipment.CncDevice), true),
        Text(doc, e, FieldKeys.EquipmentInventoryNo, "Инвентарный номер", nameof(Equipment.InventoryNo)),
        Number(doc, e, "equipment.maxSpindleRpm", "Макс. частота вращения", nameof(Equipment.MaxSpindleRpm), "об/мин"),
        Number(doc, e, "equipment.maxPowerKw", "Макс. мощность", nameof(Equipment.MaxPowerKw), "кВт"),
        Number(doc, e, "equipment.serviceAllowancePct", "Обслуживание рабочего места (а обс)", nameof(Equipment.ServiceAllowancePct), "%"),
    ]) { Key = "equipment", Summary = EquipmentSummary(e), IsComplete = !string.IsNullOrWhiteSpace(e.Name) };

    public static string EquipmentSummary(Equipment e) =>
        Summary(e.Model, e.Name, Prefix("код ", e.Code), Prefix("инв. № ", e.InventoryNo)) ?? "станок не указан";

    public static string WorkerSummary(Worker w) =>
        Summary(Join(w.Profession, w.ProfessionCode), Prefix("разряд ", w.Grade), $"КР {w.Kr}") ?? "исполнитель не указан";

    /// <summary>Непустые части через « · »; все пусты — null.</summary>
    public static string? Summary(params string?[] parts)
    {
        var list = parts.Select(p => (p ?? "").Trim()).Where(p => p.Length > 0).ToList();
        return list.Count == 0 ? null : string.Join(" · ", list);
    }

    private static string? Prefix(string prefix, string? value) => string.IsNullOrWhiteSpace(value) ? null : prefix + value.Trim();
    private static string? Join(string? a, string? b) => Summary(a, b)?.Replace(" · ", " ");

    public static AttributeGroup WorkerGroup(DocumentViewModel doc, Worker w, string title = "Профессия") => new(title,
    [
        Text(doc, w, FieldKeys.WorkerProfessionCode, "Код профессии", nameof(Worker.ProfessionCode), true),
        Text(doc, w, FieldKeys.WorkerProfession, "Профессия", nameof(Worker.Profession), true, required: true),
        Text(doc, w, FieldKeys.WorkerGrade, "Разряд работы", nameof(Worker.Grade)),
        Text(doc, w, FieldKeys.WorkerSm, "Условия труда (СМ)", nameof(Worker.Sm)),
        Text(doc, w, FieldKeys.WorkerUt, "Уровень труда (УТ)", nameof(Worker.Ut)),
        Int(doc, w, "worker.kr", "Количество рабочих (КР)", nameof(Worker.Kr)),
        Number(doc, w, "worker.kpc", "Количество одновременно обрабатываемых деталей (Кшт.)", nameof(Worker.Kpc), required: true),
    ]) { Key = "worker", Summary = WorkerSummary(w), IsComplete = !string.IsNullOrWhiteSpace(w.Profession) };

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
            KindRow(doc, t),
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

    /// <summary>
    /// «Вид оснастки» — выпадающий список сокращений из <see cref="ToolingKinds.Allowed"/>, у пункта подсказка — расшифровка
    /// (<see cref="ToolingKinds.Title"/>). Та же строка — значок вида в таблице оснастки операции.
    /// </summary>
    public static AttributeRow KindRow(DocumentViewModel doc, Tooling t) =>
        new("tooling.kind", "Вид оснастки", () => ToolingKinds.Code(t.Kind), v => SetKind(doc, t, v), Target: t)
        {
            Choices = ToolingKinds.Allowed(t).Select(k => new AttributeChoice(ToolingKinds.Code(k), ToolingKinds.Code(k), ToolingKinds.Title(k))).ToList(),
        };

    /// <summary>Вид оснастки: код (РИ, ВИ…) или название; материал переключается только между «ВМ» и «СОЖ».</summary>
    private static void SetKind(DocumentViewModel doc, Tooling t, string? text)
    {
        var s = (text ?? "").Trim();
        foreach (var k in ToolingKinds.Allowed(t))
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
        // Двойной щелчок по заголовку раздела открывает карточку самого ресурса.
        for (var i = 0; i < equipment.Count; i++) yield return EquipmentGroup(doc, equipment[i], Numbered("Оборудование", i, equipment.Count)) with { Resource = equipment[i] };
        for (var i = 0; i < workers.Count; i++) yield return WorkerGroup(doc, workers[i], Numbered("Профессия", i, workers.Count)) with { Resource = workers[i] };
        for (var i = 0; i < tooling.Count; i++) yield return ToolingGroup(doc, tooling[i], Numbered(ToolingTitle(tooling[i]), i, tooling.Count, "Оснастка")) with { Resource = tooling[i] };
    }

    private static string Numbered(string title, int index, int count, string? prefix = null) =>
        count == 1 && prefix is null ? title : $"{prefix ?? title} {index + 1}" + (prefix is null ? "" : $": {title}");
}

/// <summary>
/// Атрибуты корня ТП: «Информация о ТП» и «Стадия проектирования». Новый ТП (ни операций, ни материала) начинается с раздела
/// «Начните с детали»: обозначение, наименование, материал (заготовка строки материала, <see cref="PendingResources"/>) и
/// «Взять из чертежа КОМПАС» / «Выбрать файл…» — существующие команды КОМПАС из <see cref="RibbonRegistry"/>.
/// </summary>
public sealed class ProcessAttributeSource(RibbonRegistry? ribbon = null) : IAttributeSource
{
    /// <summary>Ключ раздела-приглашения нового ТП.</summary>
    public const string StartGroupKey = "start";

    public bool AppliesTo(object? target) => target is TechProcess;

    /// <summary>ТП только начат: операций и материала ещё нет — карточка приглашает начать с детали.</summary>
    public static bool IsNew(TechProcess p) => !p.Operations().Any() && p.Source.Materials.Count == 0;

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
        var designation = AttributeRows.Text(doc, info, FieldKeys.ProcessProductDesignation, "Обозначение изделия", nameof(ProcessInfo.ProductDesignation), required: true);
        var name = AttributeRows.Text(doc, info, FieldKeys.ProcessProductName, "Наименование изделия", nameof(ProcessInfo.ProductName), required: true);
        var rest = new List<AttributeRow>
        {
            // «Новая технология» — подпись нового ТП, а не обозначение: поле пустое с пометкой «обязательно», как и в проверке ТП.
            AttributeRows.Text(doc, info, FieldKeys.ProcessDocumentDesignation, "Обозначение тех. документации", nameof(ProcessInfo.DocumentDesignation), required: true) with
            {
                Get = () => info.DocumentDesignation == TechProcess.NewDesignation ? "" : info.DocumentDesignation,
            },
            AttributeRows.Text(doc, info, FieldKeys.ProcessOrganization, "Организация", nameof(ProcessInfo.Organization)),
            new(FieldKeys.ProcessNote, "Примечание", () => info.Note, v => AttributeRows.Write(doc, info, nameof(ProcessInfo.Note), (v ?? "").TrimEnd())),
        };
        var groups = new List<AttributeGroup>();
        if (IsNew(doc.Process))
            groups.Add(StartGroup(doc, designation, name));
        else
            rest.InsertRange(0, [designation, name]);
        groups.Add(new("Технологический процесс", rest));
        groups.Add(new("Стадия проектирования", [LetterRow(0), LetterRow(1), LetterRow(2)]));
        return groups;
    }

    /// <summary>«Начните с детали»: обозначение и наименование — в основную надпись карт, материал — в расчёт заготовки.</summary>
    private AttributeGroup StartGroup(DocumentViewModel doc, AttributeRow designation, AttributeRow name)
    {
        var materials = doc.Process.Source.Materials;
        var row = new MaterialRow();
        PendingResources.Register(row, () => materials.Contains(row) ? null : ResourceOps.Add(materials, row));
        return new AttributeGroup("Начните с детали",
        [
            designation,
            name,
            AttributeRows.Text(doc, row, FieldKeys.MaterialGrade, "Материал", nameof(MaterialRow.Grade), catalog: true, required: true),
        ])
        {
            Key = StartGroupKey,
            Summary = "обозначение, наименование и материал попадут в основную надпись карт и расчёт заготовки",
            Actions =
            [
                new("process.start.kompas", "Взять из чертежа КОМПАС", Command("kompas.takeActive")),
                new("process.start.file", "Выбрать файл…", Command("kompas.takeFile")),
            ],
        };
    }

    /// <summary>Кнопка раздела — команда ленты по Id; без КОМПАС (команды нет) — недоступна.</summary>
    private ICommand Command(string ribbonId) =>
        new ShellCommand(() => ribbon?.Execute(ribbonId), () => ribbon?.Find(ribbonId) is { } item && item.Command.CanExecute(null));
}
/// <summary>
/// Карточка операции: Операция → Оборудование (раздел на каждый станок) → Исполнитель → Оснастка (таблица) → Размещение.
/// Станок и исполнитель назначаются тут же: у операции без них раздел показывает заготовку (<see cref="PendingResources"/>),
/// и первая правка её полей добавляет ресурс в операцию тем же шагом отмены. Добавление и удаление — <see cref="ResourceOps"/>.
/// </summary>
public sealed class OperationAttributeSource : IAttributeSource
{
    public bool AppliesTo(object? target) => target is Operation;

    public IReadOnlyList<AttributeGroup> Build(EditorContext ctx)
    {
        var doc = ctx.Document;
        var op = (Operation)ctx.Target;
        var groups = new List<AttributeGroup> { OperationGroup(doc, op) };
        groups.AddRange(EquipmentGroups(doc, op));
        groups.AddRange(WorkerGroups(doc, op));
        groups.Add(ToolingGroup(doc, op));
        groups.Add(PlacementGroup(doc, op));
        return groups;
    }

    private static AttributeGroup OperationGroup(DocumentViewModel doc, Operation op) => new("Операция",
    [
        AttributeRows.Number(doc, op.Id, "operation.number", "Номер операции", () => op.Number),
        AttributeRows.Text(doc, op, FieldKeys.OperationCode, "Код операции", nameof(Operation.Code), true),
        AttributeRows.Text(doc, op, FieldKeys.OperationName, "Операция", nameof(Operation.Name), true, required: true),
        AttributeRows.Text(doc, op, FieldKeys.OperationIotNumber, "Номер ИОТ", nameof(Operation.IotNumber)),
    ])
    {
        Key = "operation",
        Summary = AttributeRows.Summary(op.Number, op.Code, op.Name, string.IsNullOrWhiteSpace(op.IotNumber) ? "ИОТ не указан" : "ИОТ " + op.IotNumber.Trim()),
        IsComplete = !string.IsNullOrWhiteSpace(op.Name),
    };

    /// <summary>Заготовка ресурса: первая правка добавляет её в <paramref name="list"/>.</summary>
    private static T Pending<T>(List<T> list, T item) where T : class =>
        PendingResources.Register(item, () => list.Contains(item) ? null : ResourceOps.Add(list, item));

    private static IEnumerable<AttributeGroup> EquipmentGroups(DocumentViewModel doc, Operation op)
    {
        var required = ProcessValidator.NeedsEquipment(op);
        if (op.Equipment.Count == 0)
        {
            var pending = Pending(op.Equipment, new Equipment());
            yield return AttributeRows.EquipmentGroup(doc, pending, required: required) with { IsComplete = false, Summary = "станок не указан" };
            yield break;
        }
        for (var i = 0; i < op.Equipment.Count; i++)
        {
            var e = op.Equipment[i];
            var actions = new List<GroupAction> { new("operation.equipment.remove", "Убрать станок", Run(doc, () => ResourceOps.Remove(op.Equipment, e))) };
            if (i == op.Equipment.Count - 1)
                actions.Insert(0, new("operation.equipment.add", "ещё станок", Run(doc, () => ResourceOps.Add(op.Equipment, new Equipment()))));
            var title = op.Equipment.Count == 1 ? "Оборудование" : $"Оборудование {i + 1}";
            yield return AttributeRows.EquipmentGroup(doc, e, title, required) with { Actions = actions };
        }
    }

    private static IEnumerable<AttributeGroup> WorkerGroups(DocumentViewModel doc, Operation op)
    {
        var koid = AttributeRows.Int(doc, op, "operation.koid", "КОИД", nameof(Operation.Koid), 1);
        if (op.Workers.Count == 0)
        {
            var pending = Pending(op.Workers, new Worker());
            yield return WorkerGroup(doc, pending, "Исполнитель", koid) with { IsComplete = false, Summary = "исполнитель не указан" };
            yield break;
        }
        for (var i = 0; i < op.Workers.Count; i++)
        {
            var w = op.Workers[i];
            var actions = new List<GroupAction> { new("operation.worker.remove", "Убрать исполнителя", Run(doc, () => ResourceOps.Remove(op.Workers, w))) };
            if (i == op.Workers.Count - 1)
                actions.Insert(0, new("operation.worker.add", "ещё исполнитель", Run(doc, () => ResourceOps.Add(op.Workers, new Worker()))));
            var title = op.Workers.Count == 1 ? "Исполнитель" : $"Исполнитель {i + 1}";
            yield return WorkerGroup(doc, w, title, i == 0 ? koid : null) with { Actions = actions };
        }
    }

    /// <summary>Поля исполнителя в карточке операции: профессия с кодом, разряд (не обязателен), КР, КОИД операции, условия.</summary>
    private static AttributeGroup WorkerGroup(DocumentViewModel doc, Worker w, string title, AttributeRow? koid)
    {
        var all = AttributeRows.WorkerGroup(doc, w, title);
        var rows = all.Rows.ToList();
        if (koid is not null) rows.Insert(rows.FindIndex(r => r.Key == "worker.kr") + 1, koid);
        return all with { Rows = rows };
    }

    private static AttributeGroup ToolingGroup(DocumentViewModel doc, Operation op)
    {
        var items = op.Tooling.ToList();
        var table = new List<AttributeTableRow>();
        foreach (var t in items)
            table.Add(TableRow(doc, t, new("operation.tooling.remove", "Убрать из операции", Run(doc, () => ResourceOps.Remove(op.Tooling, t)))) with { Resource = t });
        // Пустая строка: выбор приспособления из подсказки добавляет его в операцию.
        if (items.Count == 0) table.Add(TableRow(doc, Pending(op.Tooling, new Tooling { Kind = ToolingKind.Fixture }), null));

        // Добавленное оснащение сразу открывается в своей «Карточке» (курсор в «Наименовании»).
        GroupAction AddKind(string label, ToolingKind kind) =>
            new("operation.tooling.add.item", label, AddAndOpen(doc, op, () => new Tooling { Kind = kind }));
        // «Из ТП» — только оснастка других операций: станок или профессия в списке оснастки — не тот вид ресурса.
        var fromProcess = doc.Process.Operations().Where(o => !ReferenceEquals(o, op))
            .SelectMany(o => o.Tooling)
            .Select(t => (Label: ProcessObjects.Label(t), Item: t))
            .Where(x => x.Label is not null)
            .DistinctBy(x => x.Label, StringComparer.Ordinal)
            .Select(x => new GroupAction("operation.tooling.add.item", x.Label!, AddAndOpen(doc, op, () => ResourceOps.Copy(x.Item))))
            .ToList();
        var add = new GroupAction("operation.tooling.add", "Добавить", Run(doc, () => null),
        [
            AddKind("Приспособление", ToolingKind.Fixture),
            AddKind("Инструмент", ToolingKind.CuttingTool),
            AddKind("Материал", ToolingKind.Material),
            new("operation.tooling.add.process", "Из ТП", Run(doc, () => null), fromProcess),
        ]);

        var names = items.Select(t => t.Name.Trim()).Where(n => n.Length > 0).ToList();
        return new AttributeGroup("Оснастка", table.SelectMany(r => r.Cells).ToList())
        {
            Key = "tooling",
            Table = table,
            Actions = [add],
            Summary = items.Count == 0 ? "оснастки нет" : $"{items.Count} поз." + (names.Count > 0 ? ": " + string.Join(", ", names) : ""),
            IsComplete = items.Count > 0 && names.Count == items.Count,
        };
    }

    private static ICommand AddAndOpen(DocumentViewModel doc, Operation op, Func<Tooling> create) =>
        new ShellCommand(() => { if (!doc.IsReadOnly) ResourceNavigator.AddAndOpen(doc, op.Tooling, create()); }, () => !doc.IsReadOnly);

    private static AttributeTableRow TableRow(DocumentViewModel doc, Tooling t, GroupAction? remove) => new(
        ToolingKinds.Code(t.Kind), ToolingKinds.Title(t.Kind),
        [
            AttributeRows.Text(doc, t, FieldKeys.ToolingName, "Наименование", nameof(Tooling.Name), true),
            AttributeRows.Text(doc, t, FieldKeys.ToolingDesignation, "Обозначение", nameof(Tooling.Designation), true),
            AttributeRows.Number(doc, t, "tooling.quantity", "Кол.", nameof(Tooling.Quantity), required: true),
        ],
        remove)
    {
        Kind = AttributeRows.KindRow(doc, t) with { Label = "Вид" },
    };

    private static AttributeGroup PlacementGroup(DocumentViewModel doc, Operation op) => new("Размещение",
    [
        AttributeRows.Text(doc, op, FieldKeys.OperationWorkshop, "Номер цеха", nameof(Operation.Workshop)),
        AttributeRows.Text(doc, op, FieldKeys.OperationSection, "Номер участка", nameof(Operation.Section)),
        AttributeRows.Text(doc, op, FieldKeys.OperationWorkplace, "Рабочее место", nameof(Operation.Workplace)),
    ])
    {
        Key = "placement",
        Summary = AttributeRows.Summary(Prefixed("цех ", op.Workshop), Prefixed("участок ", op.Section), Prefixed("РМ ", op.Workplace)) ?? "цех, участок, РМ не указаны",
        IsComplete = !string.IsNullOrWhiteSpace(op.Workshop) && !string.IsNullOrWhiteSpace(op.Section) && !string.IsNullOrWhiteSpace(op.Workplace),
    };

    private static string? Prefixed(string prefix, string value) => string.IsNullOrWhiteSpace(value) ? null : prefix + value.Trim();

    /// <summary>Кнопка раздела: правка — одна команда через документ (null — ничего); документ только для чтения — недоступна.</summary>
    private static ICommand Run(DocumentViewModel doc, Func<IEditCommand?> edit) =>
        new ShellCommand(() => { if (!doc.IsReadOnly && edit() is { } cmd) doc.Execute(cmd); }, () => !doc.IsReadOnly);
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
