using System.Globalization;
using ZiTech.Core.Calc;
using ZiTech.Core.Model;
using ZiTech.Core.Validation;

namespace ZiTech.Core.Workflow;

/// <summary>Шаги разработки ТП по ГОСТ 14.301-83 в порядке «Подсказочного маршрута».</summary>
public enum WorkflowStepKind { Part, Blank, Route, Operation, Steps, Modes, Norm, Cards }

/// <summary>Состояние шага: не начато (нечего проверять), неполно, готово.</summary>
public enum WorkflowStatus { NotStarted, Incomplete, Done }

/// <summary>
/// Куда ведёт шаг: узел или ресурс ТП (<paramref name="NodeId"/> null — корень ТП), вкладка редактора (Id провайдера)
/// и поле (ключ строки карточки или AutomationId кнопки); null — не менять.
/// </summary>
public sealed record WorkflowTarget(Guid? NodeId, string? EditorTabId, string? FieldKey);

/// <summary>Шаг маршрута: что это, готов ли, почему (для подсказки) и куда вести.</summary>
public sealed record WorkflowStepState(WorkflowStepKind Kind, string Title, WorkflowStatus Status, string? Why, WorkflowTarget Target);

/// <summary>Маршрут целиком. <paramref name="Current"/> — индекс первого неготового шага, -1 — всё готово; <paramref name="Now"/> — что сделать сейчас.</summary>
public sealed record WorkflowState(IReadOnlyList<WorkflowStepState> Steps, int Current, string Now);

/// <summary>
/// Подсказочный маршрут (ГОСТ 14.301-83, Р 50-54-93-88): деталь → заготовка → маршрут → операции → переходы → режимы →
/// нормирование → карты. Чистая функция ТП → состояние восьми шагов; ничего не запрещает, только подсказывает.
/// Строгость — как у <see cref="ProcessValidator"/>: станок не нужен контрольным и слесарным операциям, разряд не проверяется.
/// </summary>
public static class WorkflowGuide
{
    /// <summary>Id вкладок редактора, к которым ведут шаги.</summary>
    public const string CardTab = "attributes", SourceTab = "source.data", StepTextTab = "step.text",
        ModesTab = "step.modes", NormTab = "norm", CardSetTab = "process.cards";

    /// <summary>AutomationId кнопки «+ Операция» пустого дерева.</summary>
    public const string AddOperationButton = "navigator.empty.addOperation";

    /// <summary>Операции механической обработки по началу наименования: их переходам нужен режим резания.</summary>
    private static readonly string[] MachiningPrefixes =
    [
        "Токарн", "Фрезерн", "Сверлильн", "Расточн", "Шлифовальн", "Зубо", "Резьбо", "Протяжн", "Строгальн",
        "Долбёжн", "Долбежн", "Хонинговальн", "Полировальн", "Агрегатн", "Координатно", "Комплексная",
    ];

    public static WorkflowState Evaluate(TechProcess p)
    {
        var ops = p.Operations().ToList();
        var started = ops.Count > 0 || p.Source.Materials.Count > 0
            || !string.IsNullOrWhiteSpace(p.Info.ProductDesignation) || !string.IsNullOrWhiteSpace(p.Info.ProductName);

        var steps = new List<(WorkflowStepState State, string Now)>
        {
            Part(p, started),
            Blank(p, started),
            Route(p, ops),
            Operation(ops),
            Steps(ops),
            Modes(ops),
            Norm(p, ops),
        };
        steps.Add(Cards(p, ops, steps.All(s => s.State.Status == WorkflowStatus.Done)));

        var current = steps.FindIndex(s => s.State.Status != WorkflowStatus.Done);
        var now = current < 0 ? "Всё заполнено — можно формировать карты" : steps[current].Now;
        return new WorkflowState(steps.Select(s => s.State).ToList(), current, now);
    }

    /// <summary>Состояние шага и что сделать, если он станет текущим.</summary>
    private static (WorkflowStepState State, string Now) Make(WorkflowStepKind kind, WorkflowStatus status, string? why, WorkflowTarget target, string now) =>
        (new WorkflowStepState(kind, Title(kind), status, why, target), now);

    /// <summary>Подпись шага в полосе.</summary>
    public static string Title(WorkflowStepKind kind) => kind switch
    {
        WorkflowStepKind.Part => "Деталь и исходные данные",
        WorkflowStepKind.Blank => "Заготовка",
        WorkflowStepKind.Route => "Маршрут",
        WorkflowStepKind.Operation => "Операция",
        WorkflowStepKind.Steps => "Переходы",
        WorkflowStepKind.Modes => "Режимы",
        WorkflowStepKind.Norm => "Нормирование",
        _ => "Карты",
    };

    private static (WorkflowStepState State, string Now) Part(TechProcess p, bool started)
    {
        var info = p.Info;
        var doc = info.DocumentDesignation;
        var missing = new List<(string Key, string What, string Now)>();
        if (string.IsNullOrWhiteSpace(info.ProductDesignation)) missing.Add(("process.productDesignation", "обозначение", "Введите обозначение детали"));
        if (string.IsNullOrWhiteSpace(info.ProductName)) missing.Add(("process.productName", "наименование", "Введите наименование детали"));
        if (string.IsNullOrWhiteSpace(doc) || doc == TechProcess.NewDesignation) missing.Add(("process.documentDesignation", "обозначение ТД", "Введите обозначение ТД"));

        if (missing.Count == 0)
            return Make(WorkflowStepKind.Part, WorkflowStatus.Done, "Обозначение, наименование и обозначение ТД заполнены",
                new(null, CardTab, null), "Проверьте обозначение и наименование детали");
        var first = missing[0];
        return Make(WorkflowStepKind.Part, started ? WorkflowStatus.Incomplete : WorkflowStatus.NotStarted,
            "Пусто: " + string.Join(", ", missing.Select(m => m.What)), new(null, CardTab, first.Key), first.Now);
    }

    private static (WorkflowStepState State, string Now) Blank(TechProcess p, bool started)
    {
        var rows = p.Source.Materials;
        if (rows.FirstOrDefault(IsBlankDone) is { } done)
            return Make(WorkflowStepKind.Blank, WorkflowStatus.Done, $"{MaterialLabel(done)}: {done.BlankSize.Trim()}",
                new(done.Id, CardTab, null), $"Проверьте заготовку «{MaterialLabel(done)}»");
        if (rows.Count == 0)
            return Make(WorkflowStepKind.Blank, started ? WorkflowStatus.Incomplete : WorkflowStatus.NotStarted,
                "Материал детали не указан", new(null, SourceTab, null),
                started ? "Укажите материал детали в исходных данных" : "Сначала заполните деталь и материал");
        var row = rows[0];
        if (string.IsNullOrWhiteSpace(row.Grade))
            return Make(WorkflowStepKind.Blank, WorkflowStatus.Incomplete, "У материала не указана марка",
                new(row.Id, CardTab, "material.grade"), "Укажите марку материала");
        return Make(WorkflowStepKind.Blank, WorkflowStatus.Incomplete, $"Не указан размер заготовки для «{MaterialLabel(row)}»",
            new(row.Id, CardTab, "blank.size"), $"Укажите сортамент и размер заготовки для «{MaterialLabel(row)}»");
    }

    private static bool IsBlankDone(MaterialRow r) => !string.IsNullOrWhiteSpace(r.Grade) && !string.IsNullOrWhiteSpace(r.BlankSize);

    private static string MaterialLabel(MaterialRow r) =>
        string.Join(" ", new[] { r.Name, r.Grade }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim())) is { Length: > 0 } s ? s : "материал";

    private static (WorkflowStepState State, string Now) Route(TechProcess p, List<Operation> ops)
    {
        if (ops.Count == 0)
            return Make(WorkflowStepKind.Route, WorkflowStatus.NotStarted, "Операций пока нет",
                new(null, null, AddOperationButton), "Добавьте первую операцию");
        var route = string.Join(" → ", ops.Select(o => string.IsNullOrWhiteSpace(o.Number) ? "—" : o.Number.Trim()));
        if (BrokenNumber(p, ops) is { } broken)
            return Make(WorkflowStepKind.Route, WorkflowStatus.Incomplete, $"Нарушен порядок номеров: {route}",
                new(broken.Id, CardTab, "operation.number"), $"Перенумеруйте операции: номер {Label(broken)} не по порядку");
        return Make(WorkflowStepKind.Route, WorkflowStatus.Done, $"Операции {route}",
            new(null, null, null), $"Маршрут {route}: добавьте операцию или идите дальше");
    }

    /// <summary>Первая операция, номер которой нарушает порядок (правило то же, что у проверки ТП).</summary>
    private static Operation? BrokenNumber(TechProcess p, List<Operation> ops)
    {
        var on = p.Numbering.Op;
        if (!on.Enabled || on.Step <= 0) return null;
        int? prev = null;
        foreach (var op in ops)
        {
            if (!int.TryParse(op.Number?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n)) continue;
            if (prev is { } pr && n != pr + on.Step) return op;
            prev = n;
        }
        return null;
    }

    private static (WorkflowStepState State, string Now) Operation(List<Operation> ops)
    {
        if (ops.Count == 0)
            return Make(WorkflowStepKind.Operation, WorkflowStatus.NotStarted, null, new(null, null, null), "Сначала добавьте операцию");
        foreach (var op in ops)
        {
            if (string.IsNullOrWhiteSpace(op.Name))
                return Make(WorkflowStepKind.Operation, WorkflowStatus.Incomplete, $"{Label(op)}: нет наименования",
                    new(op.Id, CardTab, "operation.name"), $"Введите наименование операции {Label(op)}");
            if (op.Equipment.Count == 0 && ProcessValidator.NeedsEquipment(op))
                return Make(WorkflowStepKind.Operation, WorkflowStatus.Incomplete, $"{Label(op)}: нет оборудования",
                    new(op.Id, CardTab, "equipment.name"), $"Выберите станок для {Label(op)}");
            if (op.Workers.Count == 0)
                return Make(WorkflowStepKind.Operation, WorkflowStatus.Incomplete, $"{Label(op)}: нет исполнителя",
                    new(op.Id, CardTab, "worker.profession"), $"Выберите исполнителя для {Label(op)}");
        }
        return Make(WorkflowStepKind.Operation, WorkflowStatus.Done, "У каждой операции есть наименование, станок и исполнитель",
            new(ops[0].Id, CardTab, null), "Проверьте карточки операций");
    }

    private static (WorkflowStepState State, string Now) Steps(List<Operation> ops)
    {
        if (ops.Count == 0)
            return Make(WorkflowStepKind.Steps, WorkflowStatus.NotStarted, null, new(null, null, null), "Сначала добавьте операцию");
        foreach (var op in ops)
        {
            var steps = op.Children.OfType<Step>().ToList();
            if (steps.Count == 0)
                return Make(WorkflowStepKind.Steps, WorkflowStatus.Incomplete, $"{Label(op)}: нет переходов",
                    new(op.Id, CardTab, null), $"Добавьте переходы в {Label(op)}");
            if (steps.FirstOrDefault(s => s.Text.IsEmpty) is { } empty)
                return Make(WorkflowStepKind.Steps, WorkflowStatus.Incomplete, $"{Label(op)}, переход {StepLabel(empty)}: пустой текст",
                    new(empty.Id, StepTextTab, null), $"Введите текст перехода {StepLabel(empty)} в {Label(op)}");
        }
        return Make(WorkflowStepKind.Steps, WorkflowStatus.Done, "У каждой операции есть переходы с текстом",
            new(null, null, null), "Проверьте тексты переходов");
    }

    private static (WorkflowStepState State, string Now) Modes(List<Operation> ops)
    {
        if (ops.Count == 0)
            return Make(WorkflowStepKind.Modes, WorkflowStatus.NotStarted, null, new(null, null, null), "Сначала добавьте операцию");
        var any = false;
        foreach (var op in ops)
            foreach (var s in op.Children.OfType<Step>())
            {
                if (AuxiliaryStep.Is(s) || !IsMachining(op, s)) continue;
                any = true;
                if (s.Mode.Kind == ModeKinds.None || string.IsNullOrWhiteSpace(s.Mode.Kind))
                    return Make(WorkflowStepKind.Modes, WorkflowStatus.Incomplete, $"{Label(op)}, переход {StepLabel(s)}: режим не задан",
                        new(s.Id, ModesTab, null), $"Задайте режим перехода {StepLabel(s)} в {Label(op)}");
                if (NormCalculator.Compute(s).To <= 0)
                    return Make(WorkflowStepKind.Modes, WorkflowStatus.Incomplete, $"{Label(op)}, переход {StepLabel(s)}: не задано То",
                        new(s.Id, ModesTab, null), $"Рассчитайте То перехода {StepLabel(s)} в {Label(op)}");
            }
        return Make(WorkflowStepKind.Modes, WorkflowStatus.Done,
            any ? "У переходов механообработки заданы режим и То" : "Переходов механообработки нет — режимы не нужны",
            new(null, null, null), "Проверьте режимы переходов");
    }

    /// <summary>
    /// Переход механообработки: выбран режим резания или операция — механическая обработка. Вспомогательные
    /// переходы («Установить…», «Снять…» — <see cref="AuxiliaryStep"/>) режима и То не требуют.
    /// </summary>
    private static bool IsMachining(Operation op, Step s)
    {
        if (ModeKinds.IsCutting(s.Mode.Kind)) return true;
        var name = (op.Name ?? "").TrimStart();
        return MachiningPrefixes.Any(m => name.StartsWith(m, StringComparison.CurrentCultureIgnoreCase));
    }

    private static (WorkflowStepState State, string Now) Norm(TechProcess p, List<Operation> ops)
    {
        if (ops.Count == 0)
            return Make(WorkflowStepKind.Norm, WorkflowStatus.NotStarted, null, new(null, null, null), "Сначала добавьте операцию");
        if (ops.FirstOrDefault(o => NormCalculator.Compute(p, o).Tsht <= 0) is { } op)
            return Make(WorkflowStepKind.Norm, WorkflowStatus.Incomplete, $"{Label(op)}: Тшт не задано",
                new(op.Id, NormTab, null), $"Задайте нормы времени для {Label(op)}");
        return Make(WorkflowStepKind.Norm, WorkflowStatus.Done, "У каждой операции есть Тшт", new(null, NormTab, null), "Проверьте нормы времени");
    }

    private static (WorkflowStepState State, string Now) Cards(TechProcess p, List<Operation> ops, bool previousDone)
    {
        var target = new WorkflowTarget(null, CardSetTab, null);
        if (p.Cards.Cards.Count == 0)
            return Make(WorkflowStepKind.Cards, ops.Count == 0 ? WorkflowStatus.NotStarted : WorkflowStatus.Incomplete,
                "Комплект карт пуст", target, "Выберите карты комплекта: МК, ОК, КЭ");
        if (!previousDone)
            return Make(WorkflowStepKind.Cards, WorkflowStatus.NotStarted, "Сначала закончите предыдущие шаги",
                target, "Сформировать карты можно, когда заполнены предыдущие шаги");
        return Make(WorkflowStepKind.Cards, WorkflowStatus.Done, $"В комплекте карт: {p.Cards.Cards.Count}", target, "Сформируйте карты");
    }

    /// <summary>«010 Токарная»; без номера и имени — «операция без номера».</summary>
    private static string Label(Operation op)
    {
        var s = string.Join(" ", new[] { op.Number, op.Name }.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()));
        return s.Length == 0 ? "операции без номера" : s;
    }

    private static string StepLabel(Step s) => string.IsNullOrWhiteSpace(s.Number) ? "без номера" : s.Number.Trim();
}
