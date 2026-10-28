using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ZiTech.App.Shell;
using ZiTech.App.UI.Autocomplete;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Attributes;
using ZiTech.App.Views.Editors;
using ZiTech.App.Views.SourceData;
using ZiTech.Catalogs;
using ZiTech.Core.Calc;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Tests;

/// <summary>Выбор заготовки и материала в «Исходных данных»: подсказки заполняют поля, размер и длина считаются сами.</summary>
[Collection(WpfCollection.Name)]
public sealed class SourceDataBlankTests(WpfApp wpf) : IDisposable
{
    private readonly DocumentViewModel _doc = new(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
    private readonly EmbeddedStandardCatalog _standard = new();
    public void Dispose() => _doc.Dispose();

    private SourceDataViewModel Vm() => new(_doc, null, new FakeShellStub(), standard: _standard);

    private static Suggestion Pick(CatalogItem item, string text) =>
        new(text, item.Code, null, SuggestionSource.Standard, item);

    private CatalogItem Standard(CatalogKind kind, Func<CatalogItem, bool> match) =>
        _standard.Search(kind, "", int.MaxValue).First(match);

    [Fact]
    public void Material_suggestion_fills_grade_standard_density_and_recalculates_in_one_undo_step()
    {
        var vm = Vm();
        vm.Part.Height = "30"; vm.Part.Length = "100"; vm.Part.Mass = "0,5";
        vm.AddMaterial();
        var row = _doc.Process.Source.Materials[0];
        row.Shape = BlankShape.Round;
        vm.Selected!.BlankSize = "33";
        var steel = Standard(CatalogKind.Material, i => i.Name == "Сталь 45" || i.Fields.GetValueOrDefault("Grade") == "45");

        new MaterialRecalcApplier().Apply(FieldKeys.MaterialGrade, row, Pick(steel, "45"), _doc);

        Assert.Equal(("45", 7826.0), (row.Grade, row.Density));   // в данных 7,826 г/см³
        Assert.Equal(steel.Fields["Standard"], row.Standard);
        // длина 100 + 2·2 + 3 = 107 мм, масса круга Ø33
        var mass = Math.Round(Math.PI * 0.0165 * 0.0165 * 0.107 * 7826, 6);
        Assert.Equal(mass, row.BlankMass!.Value, 5);
        Assert.Equal(Math.Round(0.5 / mass, 6), row.Kim!.Value, 5);
        _doc.Undo();
        Assert.Equal(("", (double?)null), (row.Grade, row.Density));
    }

    [Fact]
    public void Blank_suggestion_sets_shape_and_standard_and_the_blank_line()
    {
        var vm = Vm();
        vm.AddMaterial();
        var row = _doc.Process.Source.Materials[0];
        var hexagon = Standard(CatalogKind.Blank, i => i.Fields.GetValueOrDefault("Shape") == "Hexagon");
        vm.Selected!.BlankSize = "24";

        new BlankApplier().Apply(FieldKeys.BlankCode, row, Pick(hexagon, hexagon.Name), _doc);

        Assert.Equal((BlankShape.Hexagon, "ГОСТ 2879-2006", hexagon.Name), (row.Shape, row.BlankStandard, row.BlankCode));
        Assert.Equal("Шестигранник 24 ГОСТ 2879-2006", BlankAdvisor.BlankLine(row));
        _doc.Undo();
        Assert.Equal((BlankShape.None, (string?)null), (row.Shape, row.BlankStandard));
    }

    [Fact]
    public void Shape_and_standard_show_the_series_with_the_suggested_size_first()
    {
        var vm = Vm();
        vm.Part.Height = "30";
        vm.AddMaterial();
        var item = vm.Selected!;

        item.Shape = BlankShapeOption.All.Single(o => o.Shape == BlankShape.Round);

        // стандарт подставился, диаметр 30 + 3 = 33 стоит первым, ряд полный
        Assert.Equal("ГОСТ 2590-2006", item.BlankStandard);
        Assert.Equal("33", item.SuggestedSize);
        Assert.Equal("33", item.SizeOptions[0]);
        Assert.Contains("34", item.SizeOptions);
        Assert.Contains("270", item.SizeOptions);
        Assert.Equal(1, item.SizeOptions.Count(s => s == "33"));

        item.BlankStandard = "ГОСТ 7417-75";   // калиброванный: свой ряд
        Assert.Equal("33", item.SizeOptions[0]);
        Assert.DoesNotContain("270", item.SizeOptions);
    }

    [Fact]
    public void Pipe_series_is_suggested_by_outer_diameter()
    {
        var vm = Vm();
        vm.Part.Height = "60";
        vm.AddMaterial();
        var item = vm.Selected!;
        item.Shape = BlankShapeOption.All.Single(o => o.Shape == BlankShape.Pipe);
        item.BlankStandard = "ГОСТ 8732-78";
        // 60 + 6 = 66 -> ближайший наружный диаметр ряда 68
        Assert.Equal("68×3", item.SuggestedSize);
    }

    [Fact]
    public void Suggest_size_command_sets_size_and_length_mass_kim_follow_part_edits_at_once()
    {
        var vm = Vm();
        vm.Part.Height = "30"; vm.Part.Length = "100"; vm.Part.Mass = "0,5";
        vm.AddMaterial();
        var item = vm.Selected!;
        item.Shape = BlankShapeOption.All.Single(o => o.Shape == BlankShape.Round);

        vm.SuggestSizeCommand.Execute(null);

        Assert.Equal(("33", "107"), (item.BlankSize, item.BlankLength));
        Assert.NotEqual("", item.BlankMass);
        var kim = item.Kim;
        vm.Part.Mass = "0,25";                       // масса детали -> КИМ сразу
        Assert.NotEqual(kim, item.Kim);
        vm.Part.Length = "200";                      // длина детали -> длина заготовки, масса, норма
        Assert.Equal("207", item.BlankLength);
        Assert.False(item.BlankLengthManual);
    }

    /// <summary>Масса круга Ø44 × 127 мм из стали 7850 кг/м³ (⌀40 + 4 по диаметру, 120 + 2·2 + 3 по длине — ADR 0012).</summary>
    private static readonly double Round44x127 = Math.PI * 0.044 * 0.044 / 4 * 0.127 * 7850;

    private void AssertAutoBlank(MaterialRow row)
    {
        Assert.Equal(("44", 127.0), (row.BlankSize, row.BlankLength));
        Assert.Equal(Round44x127, row.BlankMass!.Value, 4);
        Assert.Equal(Round44x127, row.Rate!.Value, 4);
    }

    [Fact]
    public void Round_GOST_2590_chosen_for_part_40x120_without_size_gets_size_mass_and_rate_at_once()
    {
        var vm = Vm();
        vm.Part.Height = "40"; vm.Part.Length = "120";
        vm.AddMaterial();
        var row = _doc.Process.Source.Materials[0];
        var round2590 = Standard(CatalogKind.Blank, i => i.Fields.GetValueOrDefault("Shape") == "Round" && i.Fields.GetValueOrDefault("Standard") == "ГОСТ 2590-2006");

        // подсказка «Стандарт сортамента» — без кнопки «Подобрать размер»
        new BlankApplier(_standard).Apply(FieldKeys.BlankStandard, row, Pick(round2590, "ГОСТ 2590-2006"), _doc);
        AssertAutoBlank(row);
        _doc.Undo();                                                  // одна правка
        Assert.Equal(("", BlankShape.None), (row.BlankSize, row.Shape));

        // вид в таблице «Исходных данных»
        vm.Selected!.Shape = BlankShapeOption.All.Single(o => o.Shape == BlankShape.Round);
        AssertAutoBlank(row);
        _doc.Undo();

        // вид во вкладке «Атрибуты» материала
        var rows = new MaterialAttributeSource(_standard).Build(new EditorContext(_doc, row, new FakeShellStub())).Single().Rows;
        rows.First(r => r.Key == "blank.shape").Set!("Прокат круглый");
        AssertAutoBlank(row);

        // заданный размер не перетирается сменой стандарта
        vm.Selected!.BlankSize = "50";
        vm.Selected!.BlankStandard = "ГОСТ 7417-75";
        Assert.Equal("50", row.BlankSize);
    }

    [Fact]
    public void Kim_without_part_mass_shows_a_note_next_to_kim()
    {
        var vm = Vm();
        vm.Part.Height = "40"; vm.Part.Length = "120";
        vm.AddMaterial();
        var row = _doc.Process.Source.Materials[0];
        vm.Selected!.Shape = BlankShapeOption.All.Single(o => o.Shape == BlankShape.Round);
        Assert.Null(row.Kim);

        const string note = "Впишите массу детали — КИМ = масса детали × ЕН / норма";
        Assert.Equal(note, vm.KimNote);
        var kim = new MaterialAttributeSource(_standard).Build(new EditorContext(_doc, row, new FakeShellStub())).Single().Rows
            .First(r => r.Key == "material.kim");
        Assert.Equal(note, kim.Get());

        vm.Part.Mass = "1";
        Assert.Null(vm.KimNote);
        Assert.NotEqual(note, kim.Get());
    }

    [Fact]
    public void Manual_length_is_kept_and_clearing_the_field_returns_the_calculation()
    {
        var vm = Vm();
        vm.Part.Height = "30"; vm.Part.Length = "100";
        vm.AddMaterial();
        var item = vm.Selected!;
        item.Shape = BlankShapeOption.All.Single(o => o.Shape == BlankShape.Round);
        item.BlankSize = "33";

        item.BlankLength = "150";
        vm.Part.Length = "300";
        Assert.Equal(("150", true), (item.BlankLength, item.BlankLengthManual));

        item.BlankLength = "";
        Assert.Equal(("307", false), (item.BlankLength, item.BlankLengthManual));
    }

    [Fact]
    public void Source_data_attributes_cover_part_and_material_and_edit_with_recalculation()
    {
        var vm = Vm();
        vm.AddMaterial();
        var row = _doc.Process.Source.Materials[0];
        var ctx = new EditorContext(_doc, _doc.Process, new FakeShellStub());

        var groups = new SourceDataAttributeSource().Build(ctx);
        Assert.Equal(["ДСЕ", "Материал и заготовка"], groups.Select(g => g.Title));
        AttributeRow R(string key) => groups.SelectMany(g => g.Rows).First(r => r.Key == key);

        R(FieldKeys.PartHeight).Set!("30");
        R(FieldKeys.PartLength).Set!("100");
        R("blank.shape").Set!("Круг");
        R(FieldKeys.BlankSize).Set!("33");

        Assert.Equal((BlankShape.Round, 107.0), (row.Shape, row.BlankLength));
        Assert.NotNull(row.BlankMass);
        Assert.Null(R("material.rate").Set);                       // рассчитываемые поля только для чтения
        Assert.Null(R("material.kim").Set);
        Assert.Equal("Круг 33", R("blank.line").Get());
        _doc.Undo();                                               // одна правка = одна отмена
        Assert.Equal("", row.BlankSize);

        var own = new MaterialAttributeSource();
        Assert.True(own.AppliesTo(row));
        Assert.False(own.AppliesTo(_doc.Process));
        Assert.Contains(own.Build(new EditorContext(_doc, row, new FakeShellStub())).Single().Rows, r => r.Key == FieldKeys.MaterialGrade);
    }

    [Fact]
    public void Every_text_field_of_source_data_has_an_autocomplete_key()
    {
        wpf.Run(() =>
        {
            using var vm = Vm();
            vm.AddMaterial();
            var view = new SourceDataView { DataContext = vm };
            var host = new Window { Content = view, Width = 1400, Height = 800 };
            host.Show();
            try
            {
                host.UpdateLayout();
                var grid = (DataGrid)view.FindName("Grid");
                foreach (var column in grid.Columns)
                {
                    switch (column)
                    {
                        case DataGridTextColumn { IsReadOnly: false } text:
                            Assert.True(text.EditingElementStyle?.Setters.OfType<Setter>()
                                .Any(s => s.Property == Autocomplete.FieldProperty && s.Value is string { Length: > 0 }) == true, $"колонка «{column.Header}»");
                            break;
                        case DataGridTemplateColumn template:
                            Assert.True(template.CellEditingTemplate.LoadContent() is ComboBox cb && !string.IsNullOrEmpty(Autocomplete.GetField(cb)));
                            break;
                    }
                }
                var boxes = Descendants(view).OfType<TextBox>().Where(t => t.IsVisible).ToList();
                Assert.True(boxes.Count >= 7, "поля вкладки «ДСЕ»");
                Assert.All(boxes, t => Assert.False(string.IsNullOrEmpty(Autocomplete.GetField(t))));
            }
            finally { host.Close(); }
        });
    }

    [Fact]
    public void Old_zit_material_without_new_fields_opens_with_defaults()
    {
        const string json = """{"name":"Сталь 45","grade":"45","shape":"round","blankSize":"40","blankLength":120}""";
        var row = JsonSerializer.Deserialize<MaterialRow>(json, ZitFile.JsonOptions)!;
        Assert.Equal((BlankShape.Round, (string?)null, false, (double?)null), (row.Shape, row.BlankStandard, row.BlankLengthManual, row.PipeWall));
        Assert.Equal(120.0, row.BlankLength);
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        yield return root;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var d in Descendants(VisualTreeHelper.GetChild(root, i))) yield return d;
    }
}
