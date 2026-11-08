using System.IO;
using System.Windows;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.UI.Autocomplete;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Attributes;
using ZiTech.Catalogs;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Storage;
using TextBox = System.Windows.Controls.TextBox;

namespace ZiTech.App.Tests.Attributes;

/// <summary>
/// Карточка операции (R10): станок, исполнитель и оснастка назначаются прямо в ней; выбор из подсказки в пустом поле
/// создаёт ресурс одним шагом отмены. Ввод — настоящими событиями клавиатуры, службы — как в программе.
/// </summary>
[Collection(WpfCollection.Name)]
public sealed class OperationCardTests(WpfApp wpf) : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zi-card-" + Guid.NewGuid().ToString("N"));
    private readonly DocumentViewModel _doc = new(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
    private ServiceProvider? _sp;

    public void Dispose()
    {
        Autocomplete.Use(null);
        _doc.Dispose();
        _sp?.Dispose();
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private IReadOnlyList<IAttributeSource> Services()
    {
        if (_sp is null)
        {
            Directory.CreateDirectory(_dir);
            var services = new ServiceCollection();
            App.ConfigureServices(services, Path.Combine(_dir, "settings.json"));
            _sp = services.BuildServiceProvider();
        }
        Autocomplete.Use(_sp);
        return _sp.GetServices<IAttributeSource>().ToList();
    }

    private static void Type(TextBox box, string text)
    {
        foreach (var ch in text)
            TextCompositionManager.StartComposition(new TextComposition(InputManager.Current, box, ch.ToString()));
    }

    private static void Press(TextBox box, Key key)
    {
        var source = PresentationSource.FromVisual(box)!;
        foreach (var e in new[] { Keyboard.PreviewKeyDownEvent, Keyboard.KeyDownEvent })
        {
            var args = new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = e };
            if (!InputManager.Current.ProcessInput(args)) break;
        }
    }

    private void InCard(Operation op, double width, Action<AttributesViewModel> body)
    {
        var sources = Services();
        wpf.Run(() =>
        {
            using var vm = new AttributesViewModel(new EditorContext(_doc, op, new FakeShellStub()), sources.Where(s => s.AppliesTo(op)).ToList(),
                _sp!.GetService<ZiTech.App.Views.Catalogs.ICatalogPicker>(), null);
            var window = new Window { Content = vm.Grid, Left = -20000, Width = width, Height = 800 };
            window.Show();
            try
            {
                window.Activate();
                window.UpdateLayout();
                body(vm);
            }
            finally { window.Close(); }
        });
    }

    private static TextBox Focus(AttributesViewModel vm, string key)
    {
        var box = vm.Grid.Editor(key);
        Assert.NotNull(box);
        Assert.True(WpfApp.PumpUntil(() => box!.Focus() && box.IsKeyboardFocused, TimeSpan.FromSeconds(2)), "поле не получило фокус: " + key);
        return box!;
    }

    private IReadOnlyList<AttributeGroup> Build(Operation op) =>
        new OperationAttributeSource().Build(new EditorContext(_doc, op, new FakeShellStub()));

    [Fact]
    public void Fields_with_catalog_button_keep_the_same_left_text_padding_as_plain_fields()
    {
        var op = new Operation { Name = "Токарная", Workers = { new Worker { Profession = "Токарь", ProfessionCode = "19149", Grade = "4" } } };
        _doc.Execute(ProcessOps.AddOperation(op));
        InCard(op, 900, vm =>
        {
            var plain = vm.Grid.Editor(FieldKeys.WorkerGrade)!;
            foreach (var key in new[] { FieldKeys.WorkerProfession, FieldKeys.WorkerProfessionCode })
            {
                var box = vm.Grid.Editor(key)!;
                Assert.Equal(plain.Padding.Left, box.Padding.Left);
                Assert.True(box.Padding.Right >= 24 + 4, key + ": текст не должен заходить под кнопку справочника");
            }
        });
    }

    [Fact]
    public void Tok_in_empty_profession_creates_the_worker_Tokar_19149_in_one_undo_step()
    {
        var op = new Operation { Name = "Фрезерная" };
        _doc.Execute(ProcessOps.AddOperation(op));
        InCard(op, 900, vm =>
        {
            Assert.Contains(vm.Grid.Groups, g => g.Key == "worker");             // раздел есть и без исполнителя
            var box = Focus(vm, FieldKeys.WorkerProfession);
            Type(box, "Ток");
            var c = Autocomplete.ControllerOf(box)!;
            Assert.True(c.IsOpen);
            Assert.Equal("Токарь", c.Selected?.Text);
            Press(box, Key.Enter);
            var w = Assert.Single(op.Workers);
            Assert.Equal(("Токарь", "19149"), (w.Profession, w.ProfessionCode));
            _doc.Undo();                                                          // один шаг отмены убирает исполнителя целиком
            Assert.Empty(op.Workers);
            Assert.Equal("", vm.Grid.Editor(FieldKeys.WorkerProfession)!.Text);
        });
    }

    [Fact]
    public void Machine_chosen_in_empty_equipment_section_creates_the_machine_with_catalog_fields()
    {
        var op = new Operation { Name = "Токарная" };
        _doc.Execute(ProcessOps.AddOperation(op));
        InCard(op, 900, vm =>
        {
            var box = Focus(vm, FieldKeys.EquipmentModel);
            Type(box, "16К2");
            var c = Autocomplete.ControllerOf(box)!;
            Assert.True(c.IsOpen);
            c.Accept(c.Items.First(s => s.Text == "16К20" && s.Item is not null));
            var e = Assert.Single(op.Equipment);
            Assert.Equal(("16К20", 1600.0), (e.Model, e.MaxSpindleRpm));
            Assert.Contains("16К20", e.Name);
            _doc.Undo();
            Assert.Empty(op.Equipment);
        });
    }

    [Fact]
    public void Typed_value_in_empty_section_creates_the_resource_and_one_undo_removes_it()
    {
        var op = new Operation { Name = "Токарная" };
        _doc.Execute(ProcessOps.AddOperation(op));
        InCard(op, 900, vm =>
        {
            var box = vm.Grid.Editor(FieldKeys.WorkerGrade)!;
            box.Text = "4";
            box.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(box), 0, Key.Enter) { RoutedEvent = UIElement.PreviewKeyDownEvent });
            Assert.Equal("4", Assert.Single(op.Workers).Grade);
            _doc.Undo();
            Assert.Empty(op.Workers);
        });
    }

    [Fact]
    public void Section_buttons_add_machine_worker_and_tooling_and_remove_a_tooling_row_with_undo()
    {
        var op = new Operation { Name = "Токарная" };
        op.Equipment.Add(new Equipment { Name = "Станок" });
        op.Workers.Add(new Worker { Profession = "Токарь" });
        op.Tooling.Add(new Tooling { Kind = ToolingKind.Fixture, Name = "Патрон" });
        var other = new Operation { Name = "Фрезерная", Tooling = { new Tooling { Kind = ToolingKind.Fixture, Name = "Патрон", Designation = "7100-0005" } } };
        _doc.Execute(ProcessOps.AddOperation(other));
        _doc.Execute(ProcessOps.AddOperation(op));
        var groups = Build(op);
        Assert.Equal(["operation", "equipment", "worker", "tooling", "placement"], groups.Select(g => g.Key));
        Assert.Equal(["Операция", "Оборудование", "Исполнитель", "Оснастка", "Размещение"], groups.Select(g => g.Title));

        GroupAction Action(string key) => groups.SelectMany(g => g.Actions).Single(a => a.Key == key);
        Action("operation.equipment.add").Command.Execute(null);
        Action("operation.worker.add").Command.Execute(null);
        Assert.Equal((2, 2), (op.Equipment.Count, op.Workers.Count));
        var add = Action("operation.tooling.add");
        Assert.Equal(["Приспособление", "Инструмент", "Материал", "Из ТП"], add.Menu!.Select(m => m.Label));
        add.Menu!.Single(m => m.Label == "Инструмент").Command.Execute(null);
        Assert.Equal(ToolingKind.CuttingTool, op.Tooling[1].Kind);
        add.Menu!.Single(m => m.Label == "Из ТП").Menu!.First(m => m.Label.Contains("Патрон")).Command.Execute(null);
        Assert.Equal(3, op.Tooling.Count);
        Assert.Equal("7100-0005", op.Tooling[2].Designation);
        Assert.NotEqual(other.Tooling[0].Id, op.Tooling[2].Id);                   // копия, а не тот же объект

        var first = op.Tooling[0];
        var row = groups.Single(g => g.Key == "tooling").Table!.Single();
        row.Remove!.Command.Execute(null);
        Assert.DoesNotContain(first, op.Tooling);
        _doc.Undo();
        Assert.Same(first, op.Tooling[0]);
        _doc.Undo(); _doc.Undo(); _doc.Undo(); _doc.Undo();
        Assert.Equal((1, 1, 1), (op.Equipment.Count, op.Workers.Count, op.Tooling.Count));
    }

    [Fact]
    public void From_process_lists_only_tooling_of_other_operations()
    {
        var other = new Operation
        {
            Name = "Фрезерная",
            Equipment = { new Equipment { Name = "Вертикально-фрезерный станок", Model = "6Р12" } },
            Workers = { new Worker { Profession = "Фрезеровщик", ProfessionCode = "19479" } },
            Tooling = { new Tooling { Kind = ToolingKind.CuttingTool, Name = "Фреза торцовая", Designation = "2214-0001" } },
        };
        var op = new Operation { Name = "Токарная", Tooling = { new Tooling { Kind = ToolingKind.Fixture, Name = "Патрон" } } };
        _doc.Execute(ProcessOps.AddOperation(other));
        _doc.Execute(ProcessOps.AddOperation(op));

        var add = Build(op).Single(g => g.Key == "tooling").Actions.Single(a => a.Key == "operation.tooling.add");
        var fromProcess = add.Menu!.Single(m => m.Label == "Из ТП").Menu!;
        var label = Assert.Single(fromProcess).Label;
        Assert.Contains("Фреза торцовая", label);

        fromProcess[0].Command.Execute(null);
        Assert.Equal(["Патрон", "Фреза торцовая"], op.Tooling.Select(t => t.Name));
        Assert.Empty(op.Equipment);
        Assert.Empty(op.Workers);
    }

    [Fact]
    public void Renaming_operation_to_control_clears_equipment_required_mark_in_place()
    {
        var op = new Operation { Name = "Токарная" };
        _doc.Execute(ProcessOps.AddOperation(op));
        InCard(op, 900, vm =>
        {
            var machine = vm.Grid.Editor(FieldKeys.EquipmentName)!;
            Assert.True(ZiTech.App.UI.Controls.Required.GetIsMissing(machine));

            _doc.Execute(ProcessOps.SetProperty(op, nameof(Operation.Name), "Контрольная"));
            WpfApp.PumpUntil(() => !ZiTech.App.UI.Controls.Required.GetIsMissing(machine), TimeSpan.FromSeconds(2));

            Assert.Same(machine, vm.Grid.Editor(FieldKeys.EquipmentName));   // поле то же, без пересборки
            Assert.False(ZiTech.App.UI.Controls.Required.GetIsMissing(machine));

            _doc.Execute(ProcessOps.SetProperty(op, nameof(Operation.Name), "Токарная"));
            WpfApp.PumpUntil(() => ZiTech.App.UI.Controls.Required.GetIsMissing(machine), TimeSpan.FromSeconds(2));
            Assert.True(ZiTech.App.UI.Controls.Required.GetIsMissing(machine));
        });
    }

    [Fact]
    public void Material_grade_row_is_required()
    {
        var row = new MaterialRow();
        var group = ZiTech.App.Views.SourceData.SourceRows.MaterialGroup(_doc, row, "Материал", null);
        Assert.True(group.Rows.Single(r => r.Key == FieldKeys.MaterialGrade).Required);
        Assert.False(group.Rows.Single(r => r.Key == FieldKeys.MaterialStandard).Required);
    }

    [Fact]
    public void Required_rows_are_marked_and_grade_is_not()
    {
        var op = new Operation();
        _doc.Execute(ProcessOps.AddOperation(op));
        var rows = Build(op).SelectMany(g => g.Rows).ToList();
        Assert.True(rows.Single(r => r.Key == FieldKeys.OperationName).Required);
        Assert.True(rows.Single(r => r.Key == FieldKeys.WorkerProfession).Required);
        Assert.True(rows.Single(r => r.Key == FieldKeys.EquipmentName).Required);
        Assert.False(rows.Single(r => r.Key == FieldKeys.WorkerGrade).Required);
        op.Name = "Контрольная";
        rows = Build(op).SelectMany(g => g.Rows).ToList();
        Assert.False(rows.Single(r => r.Key == FieldKeys.EquipmentName).Required);   // контрольной станок не обязателен

        InCard(new Operation(), 900, vm =>
        {
            Assert.True(ZiTech.App.UI.Controls.Required.GetIsMissing(vm.Grid.Editor(FieldKeys.WorkerProfession)!));
            Assert.False(ZiTech.App.UI.Controls.Required.GetIsMissing(vm.Grid.Editor(FieldKeys.WorkerGrade)!));
        });
    }

    [Fact]
    public void Wide_card_has_two_columns_and_narrow_card_folds_complete_sections_into_a_summary()
    {
        var op = new Operation { Name = "Токарная", Code = "4110" };
        op.Equipment.Add(new Equipment { Name = "Токарно-винторезный станок", Model = "16К20", Code = "381161", InventoryNo = "1042" });
        _doc.Execute(ProcessOps.AddOperation(op));
        InCard(op, 1400, vm =>
        {
            Assert.Equal(2, vm.Grid.ColumnCount);
            Assert.All(vm.Grid.Groups, g => Assert.False(vm.Grid.IsCollapsed(g)));   // на широкой карточке всё раскрыто
        });
        InCard(op, 900, vm =>
        {
            Assert.Equal(1, vm.Grid.ColumnCount);
            var eq = vm.Grid.Groups.Single(g => g.Key == "equipment");
            Assert.True(eq.IsComplete);
            Assert.True(vm.Grid.IsCollapsed(eq));
            Assert.Equal("16К20 · Токарно-винторезный станок · код 381161 · инв. № 1042", eq.Summary);
            Assert.False(vm.Grid.IsCollapsed(vm.Grid.Groups.Single(g => g.Key == "worker")));   // незаполненный — раскрыт
            vm.Grid.Toggle(eq);
            Assert.False(vm.Grid.IsCollapsed(eq));
            // Фокус в поле свёрнутого раздела раскрывает его (маршрут ставит курсор в поле).
            vm.Grid.Toggle(eq);
            Assert.True(vm.Grid.IsCollapsed(eq));
            Assert.True(vm.Grid.Editor(FieldKeys.EquipmentModel)!.Focus());
            Assert.False(vm.Grid.IsCollapsed(eq));
        });
    }

    [Fact]
    public void Catalog_button_sits_inside_the_field_and_cards_stretch()
    {
        var op = new Operation();
        _doc.Execute(ProcessOps.AddOperation(op));
        InCard(op, 900, vm =>
        {
            var box = vm.Grid.Editor(FieldKeys.OperationName)!;
            var pick = vm.Grid.CatalogButton(FieldKeys.OperationName)!;
            var b = box.TransformToAncestor(vm.Grid).TransformBounds(new Rect(box.RenderSize));
            var p = pick.TransformToAncestor(vm.Grid).TransformBounds(new Rect(pick.RenderSize));
            Assert.True(b.Contains(p), $"кнопка {p} вне поля {b}");
            Assert.Equal((24.0, 24.0), (pick.ActualWidth, pick.ActualHeight));
            // Поле тянется: правый край поля — у правого края сетки (без пустой половины).
            Assert.True(vm.Grid.ActualWidth - b.Right < 80, $"поле кончается на {b.Right} из {vm.Grid.ActualWidth}");
        });
    }
}
