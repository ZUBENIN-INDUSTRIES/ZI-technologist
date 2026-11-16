using ZiTech.Core.Drawings;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using static ZiTech.Tests.Drawings.LinkedDimensionFactoryTests;

namespace ZiTech.Tests.Drawings;

/// <summary>
/// Сверка ссылок с чертежом на синтетических снимках, повторяющих прогон исследования (п. 4, sync_check.py):
/// «Ø30k6 → Ø32h8» и «50±0,2 → 50 +0,3/−0,1» — изменены, «150» удалён — потерян,
/// «30 +0,1/−0,05» удалён и поставлен заново — перепривязан, остальные — без изменений.
/// </summary>
public sealed class DimensionSyncTests
{
    private const string Cdw = @"C:\d\shaft.cdw";
    private static readonly DateTime T0 = new(2026, 11, 16, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime T1 = T0.AddMinutes(5);
    private static readonly RectMm A3 = new(0, 0, 420, 297);

    private const long IdD30 = 8589934629, Id50 = 8589934625, Id150 = 8589934626, Id30 = 8589934623, Id40 = 8589934630, IdNew = 8589934640;

    private static DrawingDimension[] Before() =>
    [
        Dim(IdD30, sign: 1, nominal: 30, tol: "k6", up: 0.015, low: 0.002, anchor: "0;15;0;-15;-10;0;1"),
        Dim(Id50, nominal: 50, up: 0.2, low: -0.2, anchor: "0;0;50;0;25;-30;0"),
        Dim(Id150, nominal: 150, anchor: "0;0;150;0;75;-45;0"),
        Dim(Id30, nominal: 30, up: 0.1, low: -0.05, anchor: "50;0;80;0;65;-30;0"),
        Dim(Id40, sign: 1, nominal: 40, tol: "h7", up: 0, low: -0.025, anchor: "80;20;80;-20;95;0;1"),
    ];

    private static DrawingDimension[] After() =>
    [
        Dim(IdD30, sign: 1, nominal: 32, tol: "h8", up: 0, low: -0.039, anchor: "0;16;0;-16;-10;0;1"),   // геометрия + квалитет
        Dim(Id50, nominal: 50, up: 0.3, low: -0.1, anchor: "0;0;50;0;25;-30;0"),                          // только отклонения
        Dim(IdNew, nominal: 30, up: 0.2, low: 0, anchor: "50;0;80;0;65;-30;0"),                           // поставлен заново
        Dim(Id40, sign: 1, nominal: 40, tol: "h7", up: 0, low: -0.025, anchor: "80;20;80;-20;95;0;1"),
    ];

    private static DrawingSnapshot Snap(DrawingDimension[] dims, DateTime at) => new(Cdw, A3, dims, at);

    private sealed record Fixture(TechProcess P, EditHistory H, Operation Op, Step Step, Dictionary<long, DimensionObj> ById);

    /// <summary>ТП: переход с четырьмя ссылками, комментарий к переходу и ТИ — ещё по одной.</summary>
    private static Fixture Build()
    {
        var by = Before().ToDictionary(d => d.Id, d => LinkedDimensionFactory.Create(d, Cdw, null, T0)!);
        var p = TechProcess.CreateNew();
        var op = new Operation { Number = "010", Name = "Токарная" };
        var step = new Step
        {
            Number = "2",
            Text = new RichText { Segments = { new TextRun { Text = "Точить " }, by[IdD30], new TextRun { Text = " на длину " }, by[Id50], new TextRun { Text = ", " }, by[Id30] } },
        };
        step.Children.Add(new Comment { Text = new RichText { Segments = { new TextRun { Text = "Длина " }, by[Id150] } } });
        op.Children.Add(step);
        p.Children.Add(new TechInstruction { Text = new RichText { Segments = { new TextRun { Text = "Контроль " }, by[Id40] } } });
        p.Children.Add(op);
        return new Fixture(p, new EditHistory(p), op, step, by);
    }

    private static string StepText(Fixture f) => f.Step.Text.ToPlain();

    [Fact]
    public void Links_are_found_in_steps_comments_and_instructions()
    {
        var f = Build();
        var links = DimensionSync.FindLinks(f.P);
        Assert.Equal(5, links.Count);
        var d30 = links.Single(l => l.Dimension == f.ById[IdD30]);
        Assert.Equal((f.Step.Id, f.Op.Id, 1, "Операция 010, переход 2"), (d30.NodeId, d30.OperationId!.Value, d30.SegmentIndex, d30.Where));
        Assert.Equal("Операция 010, переход 2, комментарий", links.Single(l => l.Dimension == f.ById[Id150]).Where);
        var ti = links.Single(l => l.Dimension == f.ById[Id40]);
        Assert.Equal((null, "Технологическая инструкция"), (ti.OperationId, ti.Where));
    }

    [Fact]
    public void Same_drawing_gives_no_changes_and_no_command()
    {
        var f = Build();
        var plan = DimensionSync.Plan(f.P, _ => Snap(Before(), T1));
        Assert.Equal(5, plan.Changes.Count);
        Assert.All(plan.Changes, c => Assert.Equal(SyncStatus.Unchanged, c.Status));
        Assert.Null(plan.Command);
        Assert.False(plan.HasChanges);
    }

    [Fact]
    public void Research_run_changed_lost_relinked_unchanged()
    {
        var f = Build();
        var paths = new List<string>();
        var plan = DimensionSync.Plan(f.P, path => { paths.Add(path); return Snap(After(), T1); });
        Assert.Equal([Cdw], paths);                                   // один файл читается один раз
        Assert.Equal("Точить ⌀30k6(+0,015/+0,002) на длину 50±0,2, 30+0,1/−0,05", StepText(f));   // план модель не трогает

        SyncChange Of(long id) => plan.Changes.Single(c => c.Place.Dimension == f.ById[id]);
        Assert.Equal((SyncStatus.Changed, "⌀30k6(+0,015/+0,002)", "⌀32h8(−0,039)"), (Of(IdD30).Status, Of(IdD30).OldText, Of(IdD30).NewText));
        Assert.Equal((SyncStatus.Changed, "50±0,2", "50+0,3/−0,1"), (Of(Id50).Status, Of(Id50).OldText, Of(Id50).NewText));
        Assert.Equal((SyncStatus.Lost, "150", ""), (Of(Id150).Status, Of(Id150).OldText, Of(Id150).NewText));
        Assert.Equal((SyncStatus.Relinked, "30+0,1/−0,05", "30+0,2"), (Of(Id30).Status, Of(Id30).OldText, Of(Id30).NewText));
        Assert.Equal(SyncStatus.Unchanged, Of(Id40).Status);
        Assert.Equal("Операция 010, переход 2", Of(Id50).Place.Where);

        Assert.NotNull(plan.Command);
        f.H.Execute(plan.Command!);

        Assert.Equal("Точить ⌀32h8(−0,039) на длину 50+0,3/−0,1, 30+0,2", StepText(f));
        Assert.Equal((DrawingLinkStatus.Changed, IdD30, "0;16;0;-16;-10;0;1", T1),
            (f.ById[IdD30].Link!.Status, f.ById[IdD30].Link!.ObjectId, f.ById[IdD30].Link!.Anchor, f.ById[IdD30].Link!.CheckedAtUtc!.Value));
        Assert.Equal(DrawingLinkStatus.Changed, f.ById[Id50].Link!.Status);
        // Потерян: значение остаётся последним.
        Assert.Equal((DrawingLinkStatus.Lost, Id150, 150d), (f.ById[Id150].Link!.Status, f.ById[Id150].Link!.ObjectId, f.ById[Id150].Nominal));
        // Перепривязан: новый Id.
        Assert.Equal((DrawingLinkStatus.Changed, IdNew), (f.ById[Id30].Link!.Status, f.ById[Id30].Link!.ObjectId));
        Assert.Equal((DrawingLinkStatus.Ok, T0), (f.ById[Id40].Link!.Status, f.ById[Id40].Link!.CheckedAtUtc!.Value));
    }

    [Fact]
    public void All_changes_are_one_undo_step_restoring_values_statuses_and_ids()
    {
        var f = Build();
        f.H.Execute(DimensionSync.Plan(f.P, _ => Snap(After(), T1)).Command!);
        Assert.True(f.H.CanUndo);

        f.H.Undo();
        Assert.False(f.H.CanUndo);                                    // один шаг
        Assert.Equal("Точить ⌀30k6(+0,015/+0,002) на длину 50±0,2, 30+0,1/−0,05", StepText(f));
        Assert.All(f.ById.Values, d => Assert.Equal((DrawingLinkStatus.Ok, T0), (d.Link!.Status, d.Link!.CheckedAtUtc!.Value)));
        Assert.Equal((Id30, IdD30, "0;15;0;-15;-10;0;1"), (f.ById[Id30].Link!.ObjectId, f.ById[IdD30].Link!.ObjectId, f.ById[IdD30].Link!.Anchor));
        Assert.Equal(("k", 6), (f.ById[IdD30].Deviation, f.ById[IdD30].Grade!.Value));

        f.H.Redo();
        Assert.Equal("Точить ⌀32h8(−0,039) на длину 50+0,3/−0,1, 30+0,2", StepText(f));
        Assert.Equal((DrawingLinkStatus.Lost, IdNew), (f.ById[Id150].Link!.Status, f.ById[Id30].Link!.ObjectId));
    }

    [Fact]
    public void Second_plan_after_apply_has_no_changes()
    {
        var f = Build();
        f.H.Execute(DimensionSync.Plan(f.P, _ => Snap(After(), T1)).Command!);

        var again = DimensionSync.Plan(f.P, _ => Snap(After(), T1.AddMinutes(1)));
        Assert.Null(again.Command);
        Assert.Equal(SyncStatus.Lost, again.Changes.Single(c => c.Place.Dimension == f.ById[Id150]).Status);   // потерянный так и числится
        Assert.All(again.Changes.Where(c => c.Place.Dimension != f.ById[Id150]), c => Assert.Equal(SyncStatus.Unchanged, c.Status));
        Assert.Equal(DrawingLinkStatus.Changed, f.ById[IdD30].Link!.Status);     // пометка «изменён» держится до подтверждения
    }

    [Fact]
    public void Nominal_edit_only()
    {
        var f = Build();
        var dims = Before();
        dims[2] = dims[2] with { Nominal = 152, NominalText = "152" };
        var plan = DimensionSync.Plan(f.P, _ => Snap(dims, T1));
        var c = Assert.Single(plan.Changes, x => x.Status != SyncStatus.Unchanged);
        Assert.Equal((SyncStatus.Changed, "150", "152"), (c.Status, c.OldText, c.NewText));
        f.H.Execute(plan.Command!);
        Assert.Equal(152, f.ById[Id150].Nominal);
    }

    /// <summary>Правка сохраняет то, что задал технолог: маркер, флажки, имя параметра.</summary>
    [Fact]
    public void Grade_edit_keeps_user_settings_of_the_object()
    {
        var f = Build();
        var d = f.ById[IdD30];
        (d.Marker, d.ShowDeviations, d.ParamName, d.Framed) = (3, false, "D1", true);
        var id = d.Id;
        var dims = Before();
        dims[0] = dims[0] with { Tolerance = "h6", Upper = 0, Lower = -0.013 };
        var plan = DimensionSync.Plan(f.P, _ => Snap(dims, T1));
        Assert.Equal(("⌀30k6", "⌀30h6"), (plan.Changes[1].OldText, plan.Changes[1].NewText));
        f.H.Execute(plan.Command!);
        Assert.Equal((3, false, "D1", true, id), (d.Marker!.Value, d.ShowDeviations, d.ParamName!, d.Framed, d.Id));
        Assert.Equal(("h", 6, 0d, -0.013), (d.Deviation, d.Grade!.Value, d.Upper!.Value, d.Lower!.Value));
    }

    [Fact]
    public void Unavailable_file_is_reported_and_model_is_untouched()
    {
        var f = Build();
        var other = LinkedDimensionFactory.Create(Dim(7, nominal: 12, anchor: "z"), @"C:\d\other.cdw", null, T0)!;
        f.Step.Text.Segments.Add(other);
        var otherDims = new[] { Dim(7, nominal: 13, anchor: "z") };
        var plan = DimensionSync.Plan(f.P, path => path == Cdw ? null : new DrawingSnapshot(path, A3, otherDims, T1));

        Assert.Equal(5, plan.Changes.Count(c => c.Status == SyncStatus.FileUnavailable));
        Assert.All(plan.Changes.Where(c => c.Status == SyncStatus.FileUnavailable), c => Assert.Equal(c.OldText, c.NewText));
        Assert.Equal(SyncStatus.Changed, plan.Changes.Single(c => c.Place.Dimension == other).Status);
        f.H.Execute(plan.Command!);
        Assert.Equal(13, other.Nominal);
        Assert.All(f.ById.Values, d => Assert.Equal((DrawingLinkStatus.Ok, T0), (d.Link!.Status, d.Link!.CheckedAtUtc!.Value)));

        var allDown = DimensionSync.Plan(f.P, _ => null);
        Assert.Null(allDown.Command);
        Assert.All(allDown.Changes, c => Assert.Equal(SyncStatus.FileUnavailable, c.Status));
    }

    [Fact]
    public void Fallback_needs_exactly_one_candidate()
    {
        var f = Build();
        var dims = After().Append(Dim(IdNew + 1, nominal: 31, anchor: "50;0;80;0;65;-30;0")).ToArray();   // два кандидата на одну привязку
        var plan = DimensionSync.Plan(f.P, _ => Snap(dims, T1));
        Assert.Equal(SyncStatus.Lost, plan.Changes.Single(c => c.Place.Dimension == f.ById[Id30]).Status);
    }

    [Theory]
    [InlineData(2, DrawingDimensionKind.Linear, "50;0;80;0;65;-30;0")]      // другой вид
    [InlineData(1, DrawingDimensionKind.Radial, "50;0;80;0;65;-30;0")]      // другой тип размера
    [InlineData(1, DrawingDimensionKind.Linear, "50;0;81;0;65;-30;0")]      // другая геометрия
    public void Fallback_requires_same_view_kind_and_anchor(int view, DrawingDimensionKind kind, string anchor)
    {
        var f = Build();
        var dims = After();
        dims[2] = dims[2] with { ViewNumber = view, Kind = kind, Anchor = anchor };
        var plan = DimensionSync.Plan(f.P, _ => Snap(dims, T1));
        Assert.Equal(SyncStatus.Lost, plan.Changes.Single(c => c.Place.Dimension == f.ById[Id30]).Status);
    }

    /// <summary>Размер, на который уже ссылается другая ссылка, в запасное сопоставление не идёт.</summary>
    [Fact]
    public void Fallback_does_not_steal_a_dimension_linked_by_id()
    {
        var p = TechProcess.CreateNew();
        var a = LinkedDimensionFactory.Create(Dim(1, nominal: 10, anchor: "same"), Cdw, null, T0)!;
        var b = LinkedDimensionFactory.Create(Dim(2, nominal: 10, anchor: "same"), Cdw, null, T0)!;
        p.Children.Add(new Comment { Text = new RichText { Segments = { a, b } } });
        var plan = DimensionSync.Plan(p, _ => Snap([Dim(2, nominal: 10, anchor: "same")], T1));
        Assert.Equal([SyncStatus.Lost, SyncStatus.Unchanged], plan.Changes.Select(c => c.Status));
    }

    /// <summary>Две ссылки на один и тот же размер перепривязываются вместе.</summary>
    [Fact]
    public void Two_links_to_one_dimension_relink_together()
    {
        var p = TechProcess.CreateNew();
        var a = LinkedDimensionFactory.Create(Dim(1, nominal: 10, anchor: "same"), Cdw, null, T0)!;
        var b = LinkedDimensionFactory.Create(Dim(1, nominal: 10, anchor: "same"), Cdw, null, T0)!;
        p.Children.Add(new Comment { Text = new RichText { Segments = { a } } });
        p.Children.Add(new Comment { Text = new RichText { Segments = { b } } });
        var plan = DimensionSync.Plan(p, _ => Snap([Dim(9, nominal: 10, anchor: "same")], T1));
        Assert.Equal([SyncStatus.Relinked, SyncStatus.Relinked], plan.Changes.Select(c => c.Status));
        plan.Command!.Do(p);
        Assert.Equal((9L, 9L, DrawingLinkStatus.Ok), (a.Link!.ObjectId, b.Link!.ObjectId, a.Link!.Status));
    }

    /// <summary>Id занят объектом другого типа (подменили файл) — не наш размер.</summary>
    [Fact]
    public void Same_id_of_another_kind_is_not_a_match()
    {
        var f = Build();
        var dims = Before();
        dims[2] = dims[2] with { Kind = DrawingDimensionKind.Angular, Nominal = 45, NominalText = "45°" };
        var plan = DimensionSync.Plan(f.P, _ => Snap(dims, T1));
        Assert.Equal(SyncStatus.Lost, plan.Changes.Single(c => c.Place.Dimension == f.ById[Id150]).Status);
    }

    /// <summary>Потерянный размер вернули в чертёж — ссылка оживает сама при следующей сверке.</summary>
    [Fact]
    public void Lost_link_comes_back_when_dimension_returns()
    {
        var f = Build();
        f.H.Execute(DimensionSync.Plan(f.P, _ => Snap(After(), T1)).Command!);
        var back = After().Append(Dim(Id150, nominal: 150, anchor: "0;0;150;0;75;-45;0")).ToArray();
        var plan = DimensionSync.Plan(f.P, _ => Snap(back, T1.AddMinutes(1)));
        Assert.Equal(SyncStatus.Relinked, plan.Changes.Single(c => c.Place.Dimension == f.ById[Id150]).Status);
        f.H.Execute(plan.Command!);
        Assert.Equal(DrawingLinkStatus.Ok, f.ById[Id150].Link!.Status);
    }

    [Fact]
    public void Paths_are_compared_ignoring_case()
    {
        var f = Build();
        f.ById[Id50].Link!.CdwPath = Cdw.ToUpperInvariant();
        var calls = 0;
        DimensionSync.Plan(f.P, _ => { calls++; return Snap(Before(), T1); });
        Assert.Equal(1, calls);
    }

    [Fact]
    public void Relink_command_binds_lost_link_to_chosen_dimension()
    {
        var f = Build();
        f.H.Execute(DimensionSync.Plan(f.P, _ => Snap(After(), T1)).Command!);
        var d = f.ById[Id150];
        var target = Dim(777, sign: 1, nominal: 148, tol: "h9", up: 0, low: -0.1, anchor: "new", view: 2);

        var cmd = DimensionSync.Relink(d, target, T1.AddMinutes(2));
        Assert.NotNull(cmd);
        f.H.Execute(cmd!);
        var l = d.Link!;
        Assert.Equal((777L, 2, "new", DrawingLinkStatus.Ok, Cdw, T1.AddMinutes(2)), (l.ObjectId, l.ViewNumber, l.Anchor, l.Status, l.CdwPath, l.CheckedAtUtc!.Value));
        Assert.Equal("⌀148h9(−0,1)", d.ValueText());

        f.H.Undo();
        Assert.Equal((Id150, 1, DrawingLinkStatus.Lost, "150"), (d.Link!.ObjectId, d.Link!.ViewNumber, d.Link!.Status, d.ValueText()));
        f.H.Undo();                                                   // и сама сверка
        Assert.Equal(DrawingLinkStatus.Ok, d.Link!.Status);
    }

    [Fact]
    public void Relink_to_another_file_and_sketch_and_rejects_unsupported()
    {
        var p = TechProcess.CreateNew();
        var d = LinkedDimensionFactory.Create(Dim(1, nominal: 10), Cdw, null, T0)!;
        p.Children.Add(new Comment { Text = new RichText { Segments = { d } } });
        var sketch = Guid.NewGuid();
        DimensionSync.Relink(d, Dim(5, nominal: 11), T1, @"C:\d\b.cdw", sketch)!.Do(p);
        Assert.Equal((@"C:\d\b.cdw", sketch, 5L), (d.Link!.CdwPath, d.Link!.SketchId!.Value, d.Link!.ObjectId));

        Assert.Null(DimensionSync.Relink(d, Dim(6, kind: DrawingDimensionKind.Angular), T1));
        Assert.Null(DimensionSync.Relink(new DimensionObj { Nominal = 1 }, Dim(6), T1));    // размер без ссылки
    }

    [Fact]
    public void Acknowledge_clears_changed_marks_in_one_step()
    {
        var f = Build();
        f.H.Execute(DimensionSync.Plan(f.P, _ => Snap(After(), T1)).Command!);
        var cmd = DimensionSync.Acknowledge(f.P);
        Assert.NotNull(cmd);
        f.H.Execute(cmd!);
        Assert.Equal(DrawingLinkStatus.Ok, f.ById[IdD30].Link!.Status);
        Assert.Equal(DrawingLinkStatus.Lost, f.ById[Id150].Link!.Status);   // потерянные остаются
        Assert.Null(DimensionSync.Acknowledge(f.P));
        f.H.Undo();
        Assert.Equal(DrawingLinkStatus.Changed, f.ById[IdD30].Link!.Status);
    }
}
