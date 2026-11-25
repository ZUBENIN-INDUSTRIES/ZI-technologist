using ZiTech.Core.Calc;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Core.Workflow;

namespace ZiTech.Tests.Workflow;

/// <summary>Правила «Подсказочного маршрута» (spec, «Правила маршрута»): по одному тесту на правило таблицы.</summary>
public class WorkflowGuideTests
{
    private static readonly string[] Titles =
        ["Деталь и исходные данные", "Заготовка", "Маршрут", "Операция", "Переходы", "Режимы", "Нормирование", "Карты"];

    private static Step TurningStep(string number, string text, double? to = 0.4)
    {
        var s = new Step { Number = number, Text = new RichText(text) };
        s.Mode.Kind = ModeKinds.Turning;
        if (to is { } t) s.Mode.Values[ModeKeys.To] = new ModeValue { Value = t, Unit = "мин" };
        return s;
    }

    /// <summary>ТП, где заполнено всё: деталь, материал с размером, одна токарная операция со станком, токарем без разряда и режимом.</summary>
    private static (TechProcess P, Operation Op) Complete()
    {
        var p = TechProcess.CreateNew();
        p.Info.ProductDesignation = "АБВГ.715311.001";
        p.Info.ProductName = "Вал";
        p.Info.DocumentDesignation = "АБВГ.10101.00001";
        p.Source.Materials.Add(new MaterialRow { Name = "Круг", Grade = "Сталь 45", Standard = "ГОСТ 1050-2013", BlankSize = "Ø45×205" });
        var op = new Operation
        {
            Number = "005", Name = "Токарная",
            Equipment = { new Equipment { Name = "Токарно-винторезный станок", Model = "16К20" } },
            Workers = { new Worker { Profession = "Токарь", ProfessionCode = "19149", Grade = "" } },
            Children = { TurningStep("1", "Точить поверхность") },
        };
        p.Children.Add(op);
        return (p, op);
    }

    private static WorkflowStepState Step(WorkflowState s, WorkflowStepKind kind) => s.Steps[(int)kind];

    [Fact]
    public void New_empty_process_has_eight_steps_not_started_and_starts_with_the_part_designation()
    {
        var s = WorkflowGuide.Evaluate(TechProcess.CreateNew());

        Assert.Equal(Titles, s.Steps.Select(x => x.Title));
        Assert.Equal(Enum.GetValues<WorkflowStepKind>(), s.Steps.Select(x => x.Kind));
        Assert.All(s.Steps, x => Assert.Equal(WorkflowStatus.NotStarted, x.Status));
        Assert.Equal(0, s.Current);
        Assert.Equal("Введите обозначение детали", s.Now);
        Assert.Equal(new WorkflowTarget(null, "attributes", "process.productDesignation"), s.Steps[0].Target);
    }

    [Fact]
    public void Shaft_like_process_marks_part_blank_route_done_and_leads_to_the_first_operation_without_a_machine()
    {
        var p = TechProcess.CreateNew();
        p.Info.ProductDesignation = "АБВГ.715311.001";
        p.Info.ProductName = "Вал";
        p.Info.DocumentDesignation = "АБВГ.10101.00001";
        p.Source.Materials.Add(new MaterialRow { Name = "Круг", Grade = "Сталь 45", Standard = "ГОСТ 1050-2013", BlankSize = "Ø45×205" });
        var op5 = new Operation { Number = "005", Name = "Заготовительная" };
        var op10 = new Operation
        {
            Number = "010", Name = "Токарная",
            Equipment = { new Equipment { Name = "Токарно-винторезный станок", Model = "16К20" } },
            Workers = { new Worker { Profession = "Токарь", Grade = "4" } },
            Children = { TurningStep("1", "Точить поверхность Ø40h7"), new Step { Number = "2", Text = new RichText("Подрезать торец") } },
        };
        var op15 = new Operation { Number = "015", Name = "Контрольная", Children = { new Step { Number = "1", Text = new RichText("Контролировать размеры") } } };
        p.Children.AddRange([op5, op10, op15]);

        var s = WorkflowGuide.Evaluate(p);

        Assert.Equal(
            [WorkflowStatus.Done, WorkflowStatus.Done, WorkflowStatus.Done, WorkflowStatus.Incomplete,
             WorkflowStatus.Incomplete, WorkflowStatus.Incomplete, WorkflowStatus.Incomplete, WorkflowStatus.NotStarted],
            s.Steps.Select(x => x.Status));
        Assert.Equal((int)WorkflowStepKind.Operation, s.Current);
        Assert.Equal("Выберите станок для 005 Заготовительная", s.Now);
        Assert.Equal(new WorkflowTarget(op5.Id, "attributes", "equipment.name"), Step(s, WorkflowStepKind.Operation).Target);
        Assert.Equal(new WorkflowTarget(op5.Id, "attributes", null), Step(s, WorkflowStepKind.Steps).Target);
        Assert.Equal(new WorkflowTarget(op10.Children[1].Id, "step.modes", null), Step(s, WorkflowStepKind.Modes).Target);
        Assert.Equal(new WorkflowTarget(op5.Id, "norm", null), Step(s, WorkflowStepKind.Norm).Target);
    }

    [Fact]
    public void Part_step_is_incomplete_when_a_designation_or_name_is_missing_in_a_started_process()
    {
        var (p, _) = Complete();
        p.Info.ProductName = "";
        var s = WorkflowGuide.Evaluate(p);
        Assert.Equal(WorkflowStatus.Incomplete, s.Steps[0].Status);
        Assert.Equal(0, s.Current);
        Assert.Equal(new WorkflowTarget(null, "attributes", "process.productName"), s.Steps[0].Target);

        p.Info.ProductName = "Вал";
        p.Info.DocumentDesignation = TechProcess.NewDesignation;
        s = WorkflowGuide.Evaluate(p);
        Assert.Equal(WorkflowStatus.Incomplete, s.Steps[0].Status);
        Assert.Equal("process.documentDesignation", s.Steps[0].Target.FieldKey);
    }

    [Fact]
    public void Blank_step_needs_a_material_row_with_grade_and_blank_size()
    {
        var (p, _) = Complete();
        var row = p.Source.Materials[0];
        row.BlankSize = "";
        var s = WorkflowGuide.Evaluate(p);
        Assert.Equal(WorkflowStatus.Incomplete, Step(s, WorkflowStepKind.Blank).Status);
        Assert.Equal(new WorkflowTarget(row.Id, "attributes", "blank.size"), Step(s, WorkflowStepKind.Blank).Target);

        p.Source.Materials.Clear();
        s = WorkflowGuide.Evaluate(p);
        Assert.Equal(WorkflowStatus.Incomplete, Step(s, WorkflowStepKind.Blank).Status);
        Assert.Equal(new WorkflowTarget(null, "source.data", null), Step(s, WorkflowStepKind.Blank).Target);
        Assert.Equal((int)WorkflowStepKind.Blank, s.Current);
    }

    [Fact]
    public void Route_step_is_not_started_without_operations_and_incomplete_with_broken_numbers()
    {
        var (p, op) = Complete();
        p.Children.Clear();
        var s = WorkflowGuide.Evaluate(p);
        Assert.Equal(WorkflowStatus.NotStarted, Step(s, WorkflowStepKind.Route).Status);
        Assert.Equal((int)WorkflowStepKind.Route, s.Current);
        Assert.Equal("Добавьте первую операцию", s.Now);
        Assert.All(s.Steps.Skip(3).Take(4), x => Assert.Equal(WorkflowStatus.NotStarted, x.Status));

        p.Children.Add(op);
        var second = new Operation { Number = "020", Name = "Контрольная", Children = { new Step { Number = "1", Text = new RichText("Контролировать") } } };
        p.Children.Add(second);
        s = WorkflowGuide.Evaluate(p);
        Assert.Equal(WorkflowStatus.Incomplete, Step(s, WorkflowStepKind.Route).Status);
        Assert.Equal(second.Id, Step(s, WorkflowStepKind.Route).Target.NodeId);
    }

    [Fact]
    public void Operation_without_profession_leads_to_the_profession_field_and_grade_does_not_matter()
    {
        var (p, op) = Complete();
        op.Number = "010";
        p.Numbering.Op.Enabled = false;
        op.Workers.Clear();
        var s = WorkflowGuide.Evaluate(p);
        Assert.Equal(WorkflowStatus.Incomplete, Step(s, WorkflowStepKind.Operation).Status);
        Assert.Equal("Выберите исполнителя для 010 Токарная", s.Now);
        Assert.Equal(new WorkflowTarget(op.Id, "attributes", "worker.profession"), Step(s, WorkflowStepKind.Operation).Target);

        op.Workers.Add(new Worker { Profession = "Токарь", Grade = "" });   // разряд пуст — шаг всё равно готов
        s = WorkflowGuide.Evaluate(p);
        Assert.Equal(WorkflowStatus.Done, Step(s, WorkflowStepKind.Operation).Status);
    }

    [Fact]
    public void Control_operation_needs_no_machine_but_needs_a_name()
    {
        var (p, op) = Complete();
        op.Name = "Контрольная";
        op.Equipment.Clear();
        Assert.Equal(WorkflowStatus.Done, Step(WorkflowGuide.Evaluate(p), WorkflowStepKind.Operation).Status);

        op.Name = "";
        var s = WorkflowGuide.Evaluate(p);
        Assert.Equal(WorkflowStatus.Incomplete, Step(s, WorkflowStepKind.Operation).Status);
        Assert.Equal("operation.name", Step(s, WorkflowStepKind.Operation).Target.FieldKey);
    }

    [Fact]
    public void Steps_step_needs_a_step_with_text_in_every_operation()
    {
        var (p, op) = Complete();
        var empty = new Step { Number = "2" };
        op.Children.Add(empty);
        var s = WorkflowGuide.Evaluate(p);
        Assert.Equal(WorkflowStatus.Incomplete, Step(s, WorkflowStepKind.Steps).Status);
        Assert.Equal(new WorkflowTarget(empty.Id, "step.text", null), Step(s, WorkflowStepKind.Steps).Target);
    }

    [Fact]
    public void Modes_step_is_done_when_the_process_has_no_machining_steps()
    {
        var (p, op) = Complete();
        op.Name = "Контрольная";
        op.Children.Clear();
        op.Children.Add(new Step { Number = "1", Text = new RichText("Контролировать размеры") });
        op.Norm.TshtManual = 2;
        var s = WorkflowGuide.Evaluate(p);
        Assert.Equal(WorkflowStatus.Done, Step(s, WorkflowStepKind.Modes).Status);
    }

    [Fact]
    public void Modes_step_needs_a_mode_and_main_time_for_each_machining_step()
    {
        var (p, op) = Complete();
        var noMode = new Step { Number = "2", Text = new RichText("Подрезать торец") };
        op.Children.Add(noMode);
        var s = WorkflowGuide.Evaluate(p);
        Assert.Equal(WorkflowStatus.Incomplete, Step(s, WorkflowStepKind.Modes).Status);
        Assert.Equal(new WorkflowTarget(noMode.Id, "step.modes", null), Step(s, WorkflowStepKind.Modes).Target);

        noMode.Mode.Kind = ModeKinds.Turning;          // режим выбран, но То нет
        Assert.Equal(WorkflowStatus.Incomplete, Step(WorkflowGuide.Evaluate(p), WorkflowStepKind.Modes).Status);
        noMode.Mode.Values[ModeKeys.To] = new ModeValue { Value = 0.2 };
        Assert.Equal(WorkflowStatus.Done, Step(WorkflowGuide.Evaluate(p), WorkflowStepKind.Modes).Status);
    }

    [Fact]
    public void Auxiliary_steps_of_a_machining_operation_need_no_mode_and_main_time()
    {
        var (p, op) = Complete();
        op.Children.Insert(0, new Step { Number = "1", Text = new RichText("Установить заготовку в патрон и закрепить") });
        op.Children.Add(new Step { Number = "3", Text = new RichText("Переустановить заготовку") });
        op.Children.Add(new Step { Number = "4", Text = new RichText("Снять деталь") });
        Assert.Equal(WorkflowStatus.Done, Step(WorkflowGuide.Evaluate(p), WorkflowStepKind.Modes).Status);

        var cut = new Step { Number = "5", Text = new RichText("Подрезать торец") };   // основной переход — по-прежнему нужен режим
        op.Children.Add(cut);
        var s = WorkflowGuide.Evaluate(p);
        Assert.Equal(WorkflowStatus.Incomplete, Step(s, WorkflowStepKind.Modes).Status);
        Assert.Equal(new WorkflowTarget(cut.Id, "step.modes", null), Step(s, WorkflowStepKind.Modes).Target);
    }

    [Theory]
    [InlineData("Установить заготовку в центры", true)]
    [InlineData("  закрепить", true)]
    [InlineData("Переустановить заготовку", true)]
    [InlineData("Выверить заготовку по наружному диаметру", true)]
    [InlineData("Снять деталь", true)]
    [InlineData("Снять фаску 2×45°", false)]
    [InlineData("Раскрепить, повернуть на 180°", true)]
    [InlineData("Снятие фаски", false)]
    [InlineData("Точить поверхность", false)]
    [InlineData("Установочный переход", false)]
    [InlineData("", false)]
    public void Auxiliary_step_is_recognized_by_its_first_verb(string text, bool expected) =>
        Assert.Equal(expected, AuxiliaryStep.IsText(text));

    [Fact]
    public void Norm_step_needs_piece_time_of_every_operation()
    {
        var (p, op) = Complete();
        Assert.Equal(WorkflowStatus.Done, Step(WorkflowGuide.Evaluate(p), WorkflowStepKind.Norm).Status);
        op.Children.Clear();
        op.Children.Add(new Step { Number = "1", Text = new RichText("Точить") });
        op.Name = "Слесарная";
        var s = WorkflowGuide.Evaluate(p);
        Assert.Equal(WorkflowStatus.Incomplete, Step(s, WorkflowStepKind.Norm).Status);
        Assert.Equal(new WorkflowTarget(op.Id, "norm", null), Step(s, WorkflowStepKind.Norm).Target);
    }

    [Fact]
    public void Cards_step_is_done_with_a_card_and_all_previous_steps_done()
    {
        var (p, _) = Complete();
        var s = WorkflowGuide.Evaluate(p);
        Assert.All(s.Steps, x => Assert.Equal(WorkflowStatus.Done, x.Status));
        Assert.Equal(-1, s.Current);

        p.Cards.Cards.Clear();
        s = WorkflowGuide.Evaluate(p);
        Assert.Equal(WorkflowStatus.Incomplete, Step(s, WorkflowStepKind.Cards).Status);
        Assert.Equal((int)WorkflowStepKind.Cards, s.Current);
        Assert.Equal(new WorkflowTarget(null, "process.cards", null), Step(s, WorkflowStepKind.Cards).Target);

        p.Cards = CardSet.CreateDefault();
        p.Info.ProductName = "";
        Assert.Equal(WorkflowStatus.NotStarted, Step(WorkflowGuide.Evaluate(p), WorkflowStepKind.Cards).Status);
    }
}
