using System.IO;
using System.Windows;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.UI.Autocomplete;
using ZiTech.App.UI.Hints;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Attributes;
using ZiTech.App.Views.Catalogs;
using ZiTech.App.Views.Editors;
using ZiTech.Catalogs;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Tests.Attributes;

/// <summary>Источники атрибутов: ключи, поля прежних редакторов, одна команда на правку.</summary>
public sealed class AttributeSourceTests : IDisposable
{
    private readonly DocumentViewModel _doc = new(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
    public void Dispose() => _doc.Dispose();

    private Operation AddOp()
    {
        var op = new Operation();
        _doc.Execute(ProcessOps.AddOperation(op));
        return op;
    }

    private IReadOnlyList<AttributeGroup> Build(IAttributeSource source, object target) =>
        source.Build(new EditorContext(_doc, target, new FakeShellStub()));

    private static AttributeRow Row(IReadOnlyList<AttributeGroup> groups, string key, string? group = null) =>
        groups.Where(g => group is null || g.Title == group).SelectMany(g => g.Rows).First(r => r.Key == key);

    [Fact]
    public void Operation_fields_and_manual_number_are_undoable_edits()
    {
        var op = AddOp();
        var groups = Build(new OperationAttributeSource(), op);
        Row(groups, FieldKeys.OperationName).Set!("  Токарная ");
        Row(groups, "operation.koid").Set!("2");
        Row(groups, "operation.number").Set!("020/1");
        Assert.Equal(("Токарная", 2, "020/1", true), (op.Name, op.Koid, op.Number, op.ManualNumber));

        Row(groups, "operation.koid").Set!("abc");               // неверное число не принимается
        Row(groups, "operation.koid").Set!("0");                 // КОИД не меньше 1
        Assert.Equal(2, op.Koid);
        Assert.Equal("2", Row(groups, "operation.koid").Get!());

        _doc.Undo();
        Assert.Equal(("005", false), (op.Number, op.ManualNumber));
        _doc.Undo(); _doc.Undo();
        Assert.Equal("", op.Name);
    }

    [Fact]
    public void Operation_exposes_every_old_field_under_field_keys_and_catalog_flags_match_catalogs()
    {
        var op = AddOp();
        var groups = Build(new OperationAttributeSource(), op);
        var keys = groups.SelectMany(g => g.Rows).Select(r => r.Key).ToList();
        // Разделы: Операция → Оборудование (заготовка станка) → Исполнитель (заготовка, КОИД) → Оснастка (пустая строка) → Размещение.
        Assert.Equal(
            ["operation.number", FieldKeys.OperationCode, FieldKeys.OperationName, FieldKeys.OperationIotNumber,
             FieldKeys.EquipmentCode, FieldKeys.EquipmentName, FieldKeys.EquipmentModel, FieldKeys.EquipmentCncDevice, FieldKeys.EquipmentInventoryNo,
             "equipment.maxSpindleRpm", "equipment.maxPowerKw", "equipment.serviceAllowancePct",
             FieldKeys.WorkerProfessionCode, FieldKeys.WorkerProfession, FieldKeys.WorkerGrade, FieldKeys.WorkerSm, FieldKeys.WorkerUt, "worker.kr", "operation.koid", "worker.kpc",
             FieldKeys.ToolingName, FieldKeys.ToolingDesignation, "tooling.quantity",
             FieldKeys.OperationWorkshop, FieldKeys.OperationSection, FieldKeys.OperationWorkplace], keys);
        Assert.Empty(op.Equipment.Concat<object>(op.Workers).Concat(op.Tooling));     // заготовки — не в модели
        foreach (var row in groups.SelectMany(g => g.Rows).Where(r => r.HasCatalog))
            Assert.NotNull(FieldKeys.KindOf(row.Key));
        Assert.True(Row(groups, FieldKeys.OperationName).HasCatalog);
        Assert.False(Row(groups, FieldKeys.OperationWorkshop).HasCatalog);
    }

    [Fact]
    public void Process_info_and_letters_are_edited_by_attributes()
    {
        var info = _doc.Process.Info;
        var groups = Build(new ProcessAttributeSource(), _doc.Process);
        Row(groups, FieldKeys.ProcessProductName).Set!("Вал");
        Row(groups, FieldKeys.ProcessNote).Set!("Строка 1\nСтрока 2  ");
        Row(groups, "process.letter2").Set!("О1");
        Assert.Equal(("Вал", "Строка 1\nСтрока 2", "О1"), (info.ProductName, info.Note, info.Letters[1]));
        _doc.Undo();
        Assert.Equal("", info.Letters[1]);
        _doc.Undo(); _doc.Undo();
        Assert.Equal("", info.ProductName);
    }

    /// <summary>
    /// Новый ТП: поле «Обозначение тех. документации» пустое и помечено «обязательно» — в согласии с проверкой
    /// («Не заполнено обозначение ТД»), а не заполнено заглушкой «Новая технология».
    /// </summary>
    [Fact]
    public void New_process_document_designation_is_an_empty_required_field_not_a_placeholder()
    {
        var info = _doc.Process.Info;
        Assert.Equal(TechProcess.NewDesignation, info.DocumentDesignation);
        Assert.Contains(ZiTech.Core.Validation.ProcessValidator.Validate(_doc.Process), i => i.Message == "Не заполнено обозначение ТД.");
        var row = Row(Build(new ProcessAttributeSource(), _doc.Process), FieldKeys.ProcessDocumentDesignation);
        Assert.True(row.Required);
        Assert.Equal("", row.Get());

        row.Set!("АБВГ.10101.00001");
        Assert.Equal("АБВГ.10101.00001", row.Get());
        Assert.DoesNotContain(ZiTech.Core.Validation.ProcessValidator.Validate(_doc.Process), i => i.Message == "Не заполнено обозначение ТД.");
    }

    [Fact]
    public void Operation_attributes_include_a_group_for_each_resource_and_edit_it()
    {
        var op = AddOp();
        op.Equipment.Add(new Equipment { Name = "Станок" });
        op.Workers.Add(new Worker { Profession = "Токарь" });
        op.Tooling.Add(new Tooling { Kind = ToolingKind.CuttingTool, Name = "Резец" });
        op.Tooling.Add(new Tooling { Kind = ToolingKind.Material, Name = "Масло" });
        var groups = Build(new OperationAttributeSource(), op);

        Assert.Equal(["Операция", "Оборудование", "Исполнитель", "Оснастка", "Размещение"], groups.Select(g => g.Title));
        Row(groups, FieldKeys.EquipmentModel, "Оборудование").Set!("16К20");
        Row(groups, "equipment.maxSpindleRpm", "Оборудование").Set!("1600");
        Row(groups, "worker.kr", "Исполнитель").Set!("2");
        Row(groups, "worker.kpc", "Исполнитель").Set!("0,5");
        var table = groups.Single(g => g.Key == "tooling").Table!;
        Assert.Equal(["РИ", "ВМ"], table.Select(r => r.KindGlyph));
        table[0].Cells.Single(c => c.Key == "tooling.quantity").Set!("3");
        table[1].Cells.Single(c => c.Key == "tooling.quantity").Set!("2");
        Assert.Equal(("16К20", 1600.0), (op.Equipment[0].Model, op.Equipment[0].MaxSpindleRpm));
        Assert.Equal((2, 0.5), (op.Workers[0].Kr, op.Workers[0].Kpc));
        Assert.Equal((3.0, 2.0), (op.Tooling[0].Quantity, op.Tooling[1].Quantity));

        _doc.Undo();
        Assert.Equal(1.0, op.Tooling[1].Quantity);
        Row(groups, "worker.kpc", "Исполнитель").Set!("");        // Кшт. обязателен — пусто не принимается
        Assert.Equal(0.5, op.Workers[0].Kpc);
    }

    [Fact]
    public void Resource_sources_cover_all_fields_and_tooling_kind_switches_by_code()
    {
        var tool = new Tooling { Kind = ToolingKind.CuttingTool };
        var groups = Build(new ToolingAttributeSource(), tool);
        Assert.Equal(["tooling.kind", FieldKeys.ToolingName, FieldKeys.ToolingDesignation, FieldKeys.ToolingStandard, "tooling.quantity"],
            groups.Single().Rows.Select(r => r.Key));
        Row(groups, "tooling.kind").Set!("си");
        Assert.Equal(ToolingKind.MeasuringTool, tool.Kind);
        Row(groups, "tooling.kind").Set!("чепуха");
        Assert.Equal(ToolingKind.MeasuringTool, tool.Kind);
        _doc.Undo();
        Assert.Equal(ToolingKind.CuttingTool, tool.Kind);

        var coolant = new Tooling { Kind = ToolingKind.Material };
        var material = Build(new ToolingAttributeSource(), coolant);
        Assert.Equal(["tooling.kind", FieldKeys.ToolingName, FieldKeys.ToolingStandard, "tooling.unit", "tooling.consumptionRate", FieldKeys.ToolingConsumptionUnit],
            material.Single().Rows.Select(r => r.Key));
        Row(material, "tooling.kind").Set!("СОЖ");
        Assert.Equal(ToolingKind.Coolant, coolant.Kind);

        Assert.Equal(8, Build(new EquipmentAttributeSource(), new Equipment()).Single().Rows.Count);
        Assert.Equal(7, Build(new WorkerAttributeSource(), new Worker()).Single().Rows.Count);
    }

    [Fact]
    public void Step_attributes_have_number_and_tooling()
    {
        var op = AddOp();
        var step = new Step();
        _doc.Execute(ProcessOps.AddStep(op.Id, step));
        step.Tooling.Add(new Tooling { Kind = ToolingKind.MeasuringTool, Name = "Штангенциркуль" });
        var groups = Build(new StepAttributeSource(), step);
        Assert.Equal(["Переход", "Оснастка 1: Инструмент"], groups.Select(g => g.Title));
        Row(groups, "step.number").Set!("1а");
        Assert.Equal(("1а", true), (step.Number, step.ManualNumber));
        _doc.Undo();
        Assert.False(step.ManualNumber);
    }
}

/// <summary>Сетка и вкладка «Атрибуты» на WPF.</summary>
[Collection(WpfCollection.Name)]
public sealed class AttributeGridTests(WpfApp wpf) : IDisposable
{
    private readonly DocumentViewModel _doc = new(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
    public void Dispose() => _doc.Dispose();

    private Operation AddOp()
    {
        var op = new Operation();
        _doc.Execute(ProcessOps.AddOperation(op));
        return op;
    }

    private AttributesViewModel Create(object target, ICatalogPicker? catalog = null, IResourceCatalogPicker? resources = null) =>
        new(new EditorContext(_doc, target, new FakeShellStub()),
            new IAttributeSource[] { new ProcessAttributeSource(), new OperationAttributeSource(), new StepAttributeSource(),
                new EquipmentAttributeSource(), new WorkerAttributeSource(), new ToolingAttributeSource() }.Where(s => s.AppliesTo(target)).ToList(),
            catalog, resources);

    private static void Enter(System.Windows.Controls.TextBox box, string text)
    {
        box.Text = text;
        Press(box, Key.Enter);
    }

    private static void Press(UIElement box, Key key) =>
        box.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(box), 0, key) { RoutedEvent = UIElement.PreviewKeyDownEvent });

    private static void Show(AttributeGrid grid, Action body)
    {
        var host = new Window { Content = grid, Width = 900, Height = 700 };
        host.Show();
        try { host.UpdateLayout(); body(); }
        finally { host.Close(); }
    }

    private static List<string?> Visible(AttributeGrid grid) =>
        grid.Editors.Where(e => e.Visibility == Visibility.Visible).Select(e => Hint.GetKey(e)).ToList();

    [Fact]
    public void Every_editor_carries_row_key_as_hint_key_and_autocomplete_field()
    {
        var op = AddOp();
        op.Equipment.Add(new Equipment());
        wpf.Run(() =>
        {
            using var vm = Create(op);
            Show(vm.Grid, () =>
            {
                var keys = vm.Grid.Groups.SelectMany(g => g.Rows).Select(r => r.Key).ToList();
                Assert.Equal(keys, vm.Grid.Editors.Select(e => Hint.GetKey(e)!).ToList());
                Assert.Equal(keys, vm.Grid.Editors.Select(e => Autocomplete.GetField(e)!).ToList());
            });
        });
    }

    [Fact]
    public void Entering_a_value_writes_one_command_and_invalid_value_comes_back()
    {
        var op = AddOp();
        wpf.Run(() =>
        {
            using var vm = Create(op);
            Show(vm.Grid, () =>
            {
                Enter(vm.Grid.Editor(FieldKeys.OperationName)!, "Фрезерная");
                Assert.Equal("Фрезерная", op.Name);
                Enter(vm.Grid.Editor("operation.koid")!, "x");
                Assert.Equal("1", vm.Grid.Editor("operation.koid")!.Text);
                _doc.Undo();
                Assert.Equal("", op.Name);
                Assert.Equal("", vm.Grid.Editor(FieldKeys.OperationName)!.Text);   // отмена обновляет поле
            });
        });
    }

    [Fact]
    public void Search_filters_rows_by_label_without_case()
    {
        var op = AddOp();
        wpf.Run(() =>
        {
            using var vm = Create(op);
            Show(vm.Grid, () =>
            {
                vm.Grid.SearchText = "ЦЕХ";
                Assert.Equal([FieldKeys.OperationWorkshop], Visible(vm.Grid));
                vm.Grid.SearchText = "рабочее";
                Assert.Equal([FieldKeys.OperationWorkplace], Visible(vm.Grid));
                vm.Grid.SearchText = "";
                Assert.Equal(vm.Grid.Editors.Count, Visible(vm.Grid).Count);
            });
        });
    }

    [Fact]
    public void F2_asks_for_the_catalog_and_applies_name_with_code_in_one_edit()
    {
        var op = AddOp();
        var catalog = new FakeCatalogPicker(new CatalogItem(1, CatalogKind.Operation, null, "4110", "Токарная", new()));
        wpf.Run(() =>
        {
            using var vm = Create(op, catalog);
            Show(vm.Grid, () =>
            {
                Assert.NotNull(vm.Grid.CatalogButton(FieldKeys.OperationName));
                Assert.Null(vm.Grid.CatalogButton(FieldKeys.OperationWorkshop));
                var box = vm.Grid.Editor(FieldKeys.OperationName)!;
                box.Text = "Ток";
                Press(box, Key.F2);
                // F2 принимает набранное, а справочник получает его начальным поиском
                Assert.Equal((CatalogKind.Operation, "Ток"), (catalog.LastKind, catalog.LastSearch));
                Assert.Equal(("Токарная", "4110"), (op.Name, op.Code));
                _doc.Undo();                              // выбор — одна правка
                Assert.Equal(("Ток", ""), (op.Name, op.Code));
            });
        });
    }

    [Fact]
    public void Row_button_requests_the_catalog_for_its_row()
    {
        var op = AddOp();
        wpf.Run(() =>
        {
            using var vm = Create(op, new FakeCatalogPicker(null));
            Show(vm.Grid, () =>
            {
                var asked = new List<string>();
                vm.Grid.CatalogRequested += (_, row) => asked.Add(row.Key);
                vm.Grid.CatalogButton(FieldKeys.OperationCode)!.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Assert.Equal([FieldKeys.OperationCode], asked);
            });
        });
    }

    [Fact]
    public void Catalog_row_pick_fills_the_field_and_the_related_fields_of_the_record()
    {
        var op = AddOp();
        op.Equipment.Add(new Equipment { Name = "Станок" });
        var item = new CatalogItem(2, CatalogKind.Equipment, null, "16К20", "Станок токарно-винторезный",
            new Dictionary<string, string> { ["Model"] = "16К20П" });
        wpf.Run(() =>
        {
            using var vm = Create(op, new FakeCatalogPicker(item));
            var rows = vm.Grid.Groups.SelectMany(g => g.Rows).ToList();
            vm.PickRow(rows.First(r => r.Key == FieldKeys.EquipmentModel));
            vm.PickRow(rows.First(r => r.Key == FieldKeys.EquipmentCode));
            Assert.Equal(("16К20П", "16К20", "Станок токарно-винторезный"), (op.Equipment[0].Model, op.Equipment[0].Code, op.Equipment[0].Name));
        });
    }

    [Fact]
    public void Fill_from_catalog_fills_resource_in_one_undoable_edit_and_keeps_id()
    {
        var worker = new Worker();
        var op = AddOp();
        op.Workers.Add(worker);
        var id = worker.Id;
        var picked = new Worker { Profession = "Токарь", ProfessionCode = "19149", Grade = "4" };
        wpf.Run(() =>
        {
            using var vm = Create(worker, new FakeCatalogPicker(null), new FakePicker(picked));
            Show(vm.Grid, () =>
            {
                Assert.True(vm.Grid.FillButton!.IsVisible);
                vm.Grid.FillButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Assert.Equal(("Токарь", "19149", "4", id), (worker.Profession, worker.ProfessionCode, worker.Grade, worker.Id));
                Assert.Equal("Токарь", vm.Grid.Editor(FieldKeys.WorkerProfession)!.Text);
                _doc.Undo();
                Assert.Equal(("", ""), (worker.Profession, worker.ProfessionCode));
            });

            using var process = Create(_doc.Process, new FakeCatalogPicker(null));
            Assert.False(process.Grid.CanFill);     // у ТП справочника для заполнения нет
        });
    }

    [Fact]
    public void Resources_added_or_reordered_rebuild_the_grid_and_undo_refreshes_values()
    {
        var op = AddOp();
        var first = new Equipment { Name = "Первый" };
        var second = new Equipment { Name = "Второй" };
        op.Equipment.Add(first);
        wpf.Run(() =>
        {
            using var vm = Create(op);
            Show(vm.Grid, () =>
            {
                Assert.Single(vm.Grid.Groups, g => g.Title.StartsWith("Оборудование"));
                _doc.Execute(ZiTech.Core.Ops.ResourceOps.Add(op.Equipment, second));
                Assert.Equal(["Оборудование 1", "Оборудование 2"], vm.Grid.Groups.Where(g => g.Title.StartsWith("Оборудование")).Select(g => g.Title));
                _doc.Execute(ZiTech.Core.Ops.ResourceOps.Move(op.Equipment, second, -1));
                Assert.Equal("Второй", vm.Grid.Editors.First(e => Hint.GetKey(e) == FieldKeys.EquipmentName).Text);   // ссылки на объекты обновились
                _doc.Undo(); _doc.Undo();
                Assert.Single(vm.Grid.Groups, g => g.Title.StartsWith("Оборудование"));
            });
        });
    }

    [Fact]
    public void Read_only_grid_blocks_editing()
    {
        var op = AddOp();
        wpf.Run(() =>
        {
            using var vm = Create(op, new FakeCatalogPicker(null));
            Show(vm.Grid, () =>
            {
                vm.Grid.IsReadOnly = true;
                Assert.All(vm.Grid.Editors, e => Assert.True(e.IsReadOnly));
                Enter(vm.Grid.Editor(FieldKeys.OperationName)!, "Не должно записаться");
                Assert.Equal("", op.Name);
            });
        });
    }

    [Fact]
    public void Section_header_highlight_spans_the_whole_card_width_with_the_card_radius()
    {
        var op = AddOp();
        op.Equipment.Add(new Equipment { Name = "Станок" });
        wpf.Run(() =>
        {
            using var vm = Create(op);
            Show(vm.Grid, () =>
            {
                var headers = Descendants(vm.Grid).OfType<System.Windows.Controls.Button>().Where(b => Hint.GetKey(b) == "attributes.section").ToList();
                Assert.True(headers.Count >= 2, "разделов: " + headers.Count);
                var r = ZiTech.App.UI.Effects.Theme.RadiusCard;
                foreach (var header in headers)
                {
                    var card = Ancestors(header).OfType<System.Windows.Controls.Border>().First(b => b.CornerRadius == r);
                    var title = System.Windows.Automation.AutomationProperties.GetName(header);
                    Assert.True(Math.Abs(header.ActualWidth - card.ActualWidth) < 1, $"«{title}»: подсветка {header.ActualWidth:0}, карточка {card.ActualWidth:0}");
                    var bd = (System.Windows.Controls.Border)header.Template.FindName("Bd", header);
                    var group = vm.Grid.Groups.First(g => title.StartsWith(g.Title, StringComparison.Ordinal));
                    var expected = vm.Grid.IsCollapsed(group) ? r : new CornerRadius(r.TopLeft, r.TopRight, 0, 0);
                    Assert.True(bd.CornerRadius == expected, $"«{title}»: скругление {bd.CornerRadius}, ожидалось {expected}");
                    vm.Grid.Toggle(group);
                    vm.Grid.UpdateLayout();
                    expected = vm.Grid.IsCollapsed(group) ? r : new CornerRadius(r.TopLeft, r.TopRight, 0, 0);
                    Assert.True(bd.CornerRadius == expected, $"«{title}» после переключения: скругление {bd.CornerRadius}, ожидалось {expected}");
                }
            });
        });
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var c = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            yield return c;
            foreach (var d in Descendants(c)) yield return d;
        }
    }

    private static IEnumerable<DependencyObject> Ancestors(DependencyObject d)
    {
        for (var p = System.Windows.Media.VisualTreeHelper.GetParent(d); p is not null; p = System.Windows.Media.VisualTreeHelper.GetParent(p)) yield return p;
    }
}

/// <summary>Состав как в программе: у каждого объекта первая вкладка — «Атрибуты», прежних вкладок нет.</summary>
[Collection(WpfCollection.Name)]
public sealed class AttributesCompositionTests(WpfApp wpf)
{
    [Fact]
    public void Attributes_is_the_first_tab_for_process_operation_step_and_resources_and_old_tabs_are_gone()
    {
        var dir = Path.Combine(Path.GetTempPath(), "zitech-attr-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            wpf.Run(() =>
            {
                var services = new ServiceCollection();
                App.ConfigureServices(services, Path.Combine(dir, "settings.json"));
                using var sp = services.BuildServiceProvider();
                var tabs = sp.GetServices<IEditorTabProvider>().ToList();
                foreach (object target in new object[] { new TechProcess(), new Operation(), new Step(), new Equipment(), new Worker(), new Tooling() })
                {
                    var ids = ProviderSet.EditorTabs(tabs, target).Select(t => t.Id).ToList();
                    Assert.Equal("attributes", ids.First());
                    Assert.DoesNotContain("process.info", ids);
                    Assert.DoesNotContain("operation.info", ids);
                }
                Assert.DoesNotContain("operation.resources", ProviderSet.EditorTabs(tabs, new Operation()).Select(t => t.Id));   // всё в карточке
                Assert.Equal("Карточка", ProviderSet.EditorTabs(tabs, new Operation()).First().Title);
                Assert.Equal(["attributes", "step.text", "step.tooling"], ProviderSet.EditorTabs(tabs, new Step()).Select(t => t.Id).Take(3));
            });
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }
}
