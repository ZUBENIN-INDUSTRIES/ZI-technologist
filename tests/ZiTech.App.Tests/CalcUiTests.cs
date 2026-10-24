using System.IO;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Calc;
using ZiTech.App.Views.Catalogs;
using ZiTech.App.Views.Editors;
using ZiTech.App.Views.SourceData;
using ZiTech.Catalogs;
using ZiTech.Core.Calc;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Tests;

internal sealed class FakeCatalogPicker(CatalogItem? result) : ICatalogPicker
{
    public CatalogKind? LastKind { get; private set; }
    public string? LastSearch { get; private set; }

    public CatalogItem? Pick(CatalogKind kind, string? initialSearch = null)
    {
        LastKind = kind;
        LastSearch = initialSearch;
        return result;
    }

    public CatalogItem? AddFrom(CatalogKind kind, IReadOnlyDictionary<string, string> fields) => null;
}

[Collection(WpfCollection.Name)]
public sealed class CalcUiTests(WpfApp wpf) : IDisposable
{
    private readonly DocumentViewModel _doc = new(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
    public void Dispose() => _doc.Dispose();

    private (Operation Op, Step Step) AddOpWithStep()
    {
        var op = new Operation();
        var step = new Step();
        _doc.Execute(ProcessOps.AddOperation(op));
        _doc.Execute(ProcessOps.AddStep(op.Id, step));
        return (op, step);
    }

    // ── F2 из справочников ──

    [Fact]
    public void Equipment_pick_brings_passport_limits_and_service_allowance()
    {
        var item = new CatalogItem(1, CatalogKind.Equipment, null, "16К20", "Станок токарный",
            new Dictionary<string, string> { ["Model"] = "16К20Ф3", ["MaxRpm"] = "2000", ["MaxPowerKw"] = "7,5", ["ServicePct"] = "4" });
        var card = new Equipment { Name = "ток" };
        var picked = (Equipment)new ResourceCatalogPicker(new FakeCatalogPicker(item)).Pick(card, new FakeShellStub())!;
        Assert.Equal((card.Id, "16К20", "Станок токарный", "16К20Ф3", 2000.0, 7.5, 4.0),
            (picked.Id, picked.Code, picked.Name, picked.Model, picked.MaxSpindleRpm, picked.MaxPowerKw, picked.ServiceAllowancePct));
    }

    [Fact]
    public void Picker_searches_by_card_text_and_cancel_returns_null()
    {
        var fake = new FakeCatalogPicker(null);
        var picker = new ResourceCatalogPicker(fake);
        Assert.Null(picker.Pick(new Worker { Profession = "Токарь" }, new FakeShellStub()));
        Assert.Equal((CatalogKind.Profession, "Токарь"), (fake.LastKind, fake.LastSearch));
        Assert.Null(picker.Pick(new Tooling { Kind = ToolingKind.MeasuringTool, Name = "Штангенциркуль" }, new FakeShellStub()));
        Assert.Equal((CatalogKind.MeasuringTool, "Штангенциркуль"), (fake.LastKind, fake.LastSearch));
    }

    [Fact]
    public void Worker_and_tooling_pick_fill_fields_and_keep_quantities()
    {
        var worker = new CatalogItem(1, CatalogKind.Profession, null, "19149", "Токарь",
            new Dictionary<string, string> { ["Grade"] = "4", ["Sm"] = "1", ["Ut"] = "2" });
        var w = (Worker)new ResourceCatalogPicker(new FakeCatalogPicker(worker)).Pick(new Worker { Kr = 2 }, new FakeShellStub())!;
        Assert.Equal(("19149", "Токарь", "4", "1", "2", 2), (w.ProfessionCode, w.Profession, w.Grade, w.Sm, w.Ut, w.Kr));

        var tool = new CatalogItem(2, CatalogKind.CuttingTool, null, "2102-0005", "Резец проходной",
            new Dictionary<string, string> { ["Designation"] = "2102-0005", ["Standard"] = "ГОСТ 18878" });
        var t = (Tooling)new ResourceCatalogPicker(new FakeCatalogPicker(tool))
            .Pick(new Tooling { Kind = ToolingKind.CuttingTool, Quantity = 3 }, new FakeShellStub())!;
        Assert.Equal(("Резец проходной", "2102-0005", "ГОСТ 18878", 3.0), (t.Name, t.Designation, t.Standard, t.Quantity));
    }

    [Fact]
    public void Picked_equipment_limits_drive_the_modes_warning()
    {
        var (op, step) = AddOpWithStep();
        var item = new CatalogItem(1, CatalogKind.Equipment, null, "", "Станок", new Dictionary<string, string> { ["MaxRpm"] = "800" });
        using (var list = ResourceListViewModel.ForEquipment(_doc, op, new ResourceCatalogPicker(new FakeCatalogPicker(item)), new FakeShellStub()))
        {
            list.AddMenu()[0].Run!();
            list.PickCommand.Execute(null);
        }
        Assert.Equal(800, op.Equipment[0].MaxSpindleRpm);

        using var vm = new ModesViewModel(_doc, step) { KindId = ModeKinds.Turning };
        vm.EditParam("D", "34");
        vm.EditParam("n", "1000");
        Assert.True(vm.HasWarnings);
        Assert.Contains("800", vm.WarningsText);
    }

    // ── Режимы ──

    [Fact]
    public void Modes_edit_calculates_values_mode_line_and_is_one_undoable_step()
    {
        var (_, step) = AddOpWithStep();
        using var vm = new ModesViewModel(_doc, step);
        vm.KindId = ModeKinds.Turning;
        Assert.Contains(vm.Rows, r => r.Key == "D");
        Assert.DoesNotContain(vm.Rows, r => r.Key == "P");   // осевая сила — только у отверстий

        vm.Rows.Single(r => r.Key == "D").Text = "34";
        vm.Rows.Single(r => r.Key == "L").Text = "140";
        vm.Rows.Single(r => r.Key == "l1").Text = "2";
        vm.Rows.Single(r => r.Key == "i").Text = "4";
        vm.Rows.Single(r => r.Key == "So").Text = "0,2";
        vm.Rows.Single(r => r.Key == "n").Text = "1000";

        Assert.Equal("106,8", vm.Rows.Single(r => r.Key == "V").Text);
        Assert.Equal("200", vm.Rows.Single(r => r.Key == "Sm").Text);
        Assert.Equal("2,84", vm.ToText);
        Assert.Equal(2.84, NormCalculator.Compute(step).To, 6);
        Assert.StartsWith("D=34 мм; L=140 мм; l1=2 мм; i=4;", vm.ModeLine);
        Assert.Contains("So=0,2 мм/об;", vm.ModeLine);
        Assert.EndsWith("n=1000 об/мин.", vm.ModeLine);

        _doc.Undo();                                      // одна правка — ввод n целиком
        Assert.Null(CuttingCalculator.Get(step.Mode, "n"));
        Assert.Null(CuttingCalculator.Get(step.Mode, "V"));
    }

    [Fact]
    public void Modes_speed_edit_gives_rpm_and_manual_line_is_not_overwritten()
    {
        var (_, step) = AddOpWithStep();
        using var vm = new ModesViewModel(_doc, step) { KindId = ModeKinds.Drilling };
        vm.Rows.Single(r => r.Key == "D").Text = "34";
        vm.Rows.Single(r => r.Key == "V").Text = "106.8";
        Assert.Equal("1000", vm.Rows.Single(r => r.Key == "n").Text);
        Assert.Contains(vm.Rows, r => r.Key == "P");

        vm.ModeLine = "моя строка";
        Assert.True(step.Mode.ModeLineManual);
        vm.Rows.Single(r => r.Key == "t").Text = "5";
        Assert.Equal("моя строка", step.Mode.ModeLine);
        vm.ModeLineManual = false;
        Assert.StartsWith("D=34 мм;", step.Mode.ModeLine);
    }

    [Fact]
    public void Non_cutting_kind_keeps_only_a_hand_typed_line_and_manual_main_time_wins()
    {
        var (_, step) = AddOpWithStep();
        using var vm = new ModesViewModel(_doc, step) { KindId = "weld.arc" };
        Assert.Empty(vm.Rows);
        vm.ModeLine = "I=120 А; U=22 В";
        vm.ToText = "3,5";
        Assert.Equal(("I=120 А; U=22 В", 3.5), (step.Mode.ModeLine, step.Norm.To));
        vm.KindId = ModeKinds.None;
        Assert.Equal("", step.Mode.ModeLine);
    }

    // ── Нормирование ──

    [Fact]
    public void Norm_table_calculates_edits_manual_values_and_clearing_restores_calculation()
    {
        var (op, step) = AddOpWithStep();
        step.Norm.To = 1;
        using var vm = new NormViewModel(_doc, _doc.Process);
        Assert.Equal(3, vm.Rows.Count);
        Assert.True(vm.Rows[0].IsRoot);

        var opRow = vm.Rows.Single(r => ReferenceEquals(r.Node, op));
        opRow.ServicePct = "4";
        opRow.RestPct = "4";
        Assert.Equal("1,08", opRow.Tsht);
        opRow.Tpz = "12";
        opRow.BatchSize = "4";
        opRow.RestPct = "10";
        Assert.Equal("1,14", opRow.Tsht);
        Assert.Equal("4,14", opRow.Tshtk);

        opRow.Tsht = "5.5";                                // ручное значение важнее; точка тоже принимается
        Assert.Equal("5,5", opRow.Tsht);
        opRow.Tsht = "5";
        Assert.Equal("5", opRow.Tsht);
        Assert.True(opRow.TshtManual);
        opRow.Tsht = "";                                   // очистка возвращает расчёт
        Assert.Equal("1,14", opRow.Tsht);
        Assert.False(opRow.TshtManual);

        var root = vm.Rows[0];
        Assert.Equal("1,14", root.Tsht);
        Assert.Contains("Тшт = 1,14", vm.Summary);
    }

    [Fact]
    public void Norm_scope_follows_selected_node_and_step_rows_edit_only_time()
    {
        var (op, step) = AddOpWithStep();
        using var onOp = new NormViewModel(_doc, op);
        Assert.Equal([op, step], onOp.Rows.Select(r => r.Node));
        using var onStep = new NormViewModel(_doc, step);
        Assert.Equal([op, step], onStep.Rows.Select(r => r.Node));

        var stepRow = onStep.Rows[1];
        stepRow.To = "2,5";
        stepRow.Tpz = "99";                               // у перехода нет Тпз
        Assert.Equal(2.5, step.Norm.To);
        Assert.Null(op.Norm.Tpz);
        Assert.Equal("", stepRow.Tpz);
    }

    [Fact]
    public void Norm_total_text_is_trimmed()
    {
        Assert.Equal("1,14", NormTotalStatusItem.TotalText(1.14));
        Assert.Equal("0", NormTotalStatusItem.TotalText(0));
        Assert.Equal("12,346", NormTotalStatusItem.TotalText(12.3456));
    }

    // ── Исходные данные ──

    [Fact]
    public void Density_typed_below_100_is_grams_per_cm3_like_catalog()
    {
        using var vm = new SourceDataViewModel(_doc, null, new FakeShellStub());
        vm.AddMaterial();
        var row = vm.Selected!;
        row.Shape = BlankShapeOption.All.Single(o => o.Shape == BlankShape.Round);
        row.BlankSize = "100";
        row.BlankLength = "500";
        row.Density = "7,85";   // г/см³, как в справочнике
        Assert.Equal(7850.0, _doc.Process.Source.Materials[0].Density);
        Assert.Equal(Numbers.Format(Math.Round(Math.PI * 0.05 * 0.05 * 0.5 * 7850, 6)), row.BlankMass);
        row.Density = "2700";   // кг/м³ — как есть
        Assert.Equal(2700.0, _doc.Process.Source.Materials[0].Density);
    }

    [Fact]
    public void Material_rows_are_added_removed_and_blank_values_follow_edits()
    {
        using var vm = new SourceDataViewModel(_doc, null, new FakeShellStub());
        Assert.True(vm.IsEmpty);
        vm.AddMaterial();
        var row = vm.Selected!;
        row.Shape = BlankShapeOption.All.Single(o => o.Shape == BlankShape.Round);
        row.BlankSize = "100";
        row.BlankLength = "500";
        row.Density = "7850";
        vm.Part.Mass = "20";
        var mass = Math.PI * 0.05 * 0.05 * 0.5 * 7850;
        Assert.Equal(Numbers.Format(Math.Round(mass, 6)), row.BlankMass);
        Assert.Equal(Numbers.Format(Math.Round(mass, 6)), row.Rate);
        Assert.Equal(Numbers.Format(Math.Round(20 / mass, 6)), row.Kim);

        row.BlankLength = "1000";
        Assert.Equal(Numbers.Format(Math.Round(2 * mass, 6)), row.BlankMass);
        _doc.Undo();
        Assert.Equal("500", row.BlankLength);
        Assert.Equal(Numbers.Format(Math.Round(mass, 6)), row.BlankMass);

        vm.RemoveMaterial();
        Assert.Empty(vm.Materials);
        Assert.Empty(_doc.Process.Source.Materials);
        _doc.Undo();
        Assert.Single(vm.Materials);
    }

    [Fact]
    public void Material_pick_takes_catalog_record_and_converts_density_to_kg_per_m3()
    {
        var item = new CatalogItem(1, CatalogKind.Material, null, "", "Сталь 45",
            new Dictionary<string, string> { ["Grade"] = "45", ["Standard"] = "ГОСТ 1050", ["Density"] = "7,85", ["Hardness"] = "HB 200" });
        var picker = new FakeCatalogPicker(item);
        using var vm = new SourceDataViewModel(_doc, picker, new FakeShellStub());
        vm.AddMaterial();
        vm.PickCommand.Execute(null);
        var row = _doc.Process.Source.Materials[0];
        Assert.Equal(("Сталь 45", "45", "ГОСТ 1050", "HB 200", 7850.0), (row.Name, row.Grade, row.Standard, row.Hardness, row.Density));
        Assert.Equal(CatalogKind.Material, picker.LastKind);
        _doc.Undo();
        Assert.Equal("", row.Name);
    }

    [Fact]
    public void Attachment_is_stored_in_document_archive_and_undo_removes_it()
    {
        var file = Path.Combine(Path.GetTempPath(), "zitech-att-" + Guid.NewGuid().ToString("N") + ".bin");
        File.WriteAllBytes(file, [1, 2, 3]);
        try
        {
            string? opened = null;
            using var vm = new SourceDataViewModel(_doc, null, new FakeShellStub(), pickDrawing: () => file, openExternal: p => opened = p);
            vm.Drawings.Add();
            var a = Assert.Single(_doc.Process.Source.Drawings);
            Assert.Equal(Path.GetFileName(file), a.Title);
            Assert.StartsWith("attachments/", a.FileName);
            Assert.Equal([1, 2, 3], _doc.Assets.Get(a.FileName));
            Assert.False(vm.Drawings.HasPreview);            // не картинка: открывается внешней программой
            Assert.NotEmpty(vm.Drawings.PreviewText);

            vm.Drawings.OpenExternal();
            Assert.Equal([1, 2, 3], File.ReadAllBytes(opened!));

            vm.Drawings.Remove();
            Assert.Empty(_doc.Process.Source.Drawings);
            Assert.False(_doc.Assets.Contains(a.FileName));
            _doc.Undo();
            Assert.True(_doc.Assets.Contains(a.FileName));
            _doc.Undo();
            Assert.Empty(_doc.Process.Source.Drawings);
            Assert.False(_doc.Assets.Contains(a.FileName));
        }
        finally { File.Delete(file); }
    }

    // ── Подключение ──

    [Fact]
    public void Module_registers_tabs_picker_and_status_item()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IShell>(new FakeShellStub());
        services.AddSingleton<ICatalogPicker>(new FakeCatalogPicker(null));
        services.AddSingleton<ICatalogSuggest>(new NoSuggest());
        services.AddCalcUi();
        using var sp = services.BuildServiceProvider();
        var tabs = sp.GetServices<IEditorTabProvider>().ToList();
        Assert.Equal(["source.data", "norm"], ProviderSet.EditorTabs(tabs, new TechProcess()).Select(t => t.Id));
        Assert.Equal(["operation.info", "source.data", "norm"], ProviderSet.EditorTabs(tabs, new Operation()).Select(t => t.Id));
        Assert.Equal(["step.modes", "source.data", "norm"], ProviderSet.EditorTabs(tabs, new Step()).Select(t => t.Id));
        Assert.Empty(ProviderSet.EditorTabs(tabs, new Comment()));
        Assert.IsType<ResourceCatalogPicker>(sp.GetRequiredService<IResourceCatalogPicker>());
        Assert.Contains(sp.GetServices<IStatusBarItemProvider>(), s => s.Id == "norm.total");
    }

    [Fact]
    public void Calc_tabs_load_and_lay_out_without_exceptions()
    {
        var (op, step) = AddOpWithStep();
        op.Equipment.Add(new Equipment { Name = "Станок", MaxSpindleRpm = 800 });
        _doc.Process.Source.Materials.Add(new MaterialRow { Name = "Сталь 45", Shape = BlankShape.Round, BlankSize = "40", BlankLength = 100 });
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
        var name = _doc.Assets.Add(png, "png", ZitAssets.AttachmentsFolder);
        _doc.Process.Source.Drawings.Add(new Attachment { Title = "чертёж.png", FileName = name });

        var services = new ServiceCollection();
        services.AddSingleton<IShell>(new FakeShellStub());
        services.AddSingleton<ICatalogPicker>(new FakeCatalogPicker(null));
        services.AddSingleton<ICatalogSuggest>(new NoSuggest());
        services.AddCalcUi();
        using var sp = services.BuildServiceProvider();
        var tabs = sp.GetServices<IEditorTabProvider>().ToList();

        wpf.Run(() =>
        {
            foreach (var target in new object[] { _doc.Process, op, step })
                foreach (var tab in ProviderSet.EditorTabs(tabs, target))
                {
                    var view = tab.Create(new EditorContext(_doc, target, new FakeShellStub()));
                    var host = new System.Windows.Window { Content = view, Width = 1100, Height = 700 };
                    host.Show();
                    host.UpdateLayout();
                    if (view.DataContext is ModesViewModel modes)
                    {
                        foreach (var kind in ModeKinds.All) { modes.KindId = kind.Id; host.UpdateLayout(); }
                        modes.KindId = ModeKinds.Turning;
                        modes.Rows.Single(r => r.Key == "n").Text = "1000";
                        host.UpdateLayout();
                    }
                    if (view.DataContext is SourceDataViewModel src)
                    {
                        src.Selected = src.Materials[0];
                        src.Drawings.Selected = src.Drawings.Items[0];
                        Assert.True(src.Drawings.HasPreview);
                        host.UpdateLayout();
                    }
                    (view.DataContext as IDisposable)?.Dispose();
                    host.Close();
                }
        });
    }

    private sealed class NoSuggest : ICatalogSuggest
    {
        public IReadOnlyList<string> Suggest(CatalogKind kind, string text, IEnumerable<string>? fromProcess = null, int limit = 10) => [];
        public IDisposable Attach(System.Windows.Controls.TextBox box, CatalogKind kind, Func<IEnumerable<string>>? fromProcess = null, Action<CatalogItem>? picked = null) => new Nop();
        private sealed class Nop : IDisposable { public void Dispose() { } }
    }
}
