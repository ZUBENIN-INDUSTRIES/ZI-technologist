using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.UI.Autocomplete;
using ZiTech.App.ViewModels;
using ZiTech.Catalogs;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Tests.Suggesting;

/// <summary>Автодополнение на TextBox: список по первой букве, выбор клавишами, заполнение связанных полей одной командой.</summary>
[Collection(WpfCollection.Name)]
public sealed class AutocompleteFieldTests : IDisposable
{
    private readonly WpfApp _wpf;
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zi-ac-" + Guid.NewGuid().ToString("N"));
    private readonly DocumentViewModel _doc = new(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
    private ServiceProvider? _sp;

    public AutocompleteFieldTests(WpfApp wpf) => _wpf = wpf;

    public void Dispose()
    {
        ZiTech.App.UI.Autocomplete.Autocomplete.Use(null);
        _doc.Dispose();
        _sp?.Dispose();
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private void Use()
    {
        Directory.CreateDirectory(_dir);
        var services = new ServiceCollection();
        App.ConfigureServices(services, Path.Combine(_dir, "settings.json"));
        _sp = services.BuildServiceProvider();
        ZiTech.App.UI.Autocomplete.Autocomplete.Use(_sp);
    }

    private static (Window Window, TextBox Box) Host(string field, AutocompleteScope scope)
    {
        var box = new TextBox { Width = 300 };
        ZiTech.App.UI.Autocomplete.Autocomplete.SetScope(box, scope);
        ZiTech.App.UI.Autocomplete.Autocomplete.SetField(box, field);
        var window = new Window { Content = new StackPanel { Children = { box } }, Left = -20000, Top = 0, Width = 400, Height = 300, ShowActivated = false };
        window.Show();
        window.UpdateLayout();
        return (window, box);
    }

    private static void Press(UIElement target, Key key)
    {
        var source = PresentationSource.FromVisual(target)!;
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
    }

    [Fact]
    public void Tok_in_profession_field_then_Enter_fills_profession_and_code_in_one_undo()
    {
        Use();
        var worker = new Worker();
        var op = new Operation { Name = "Токарная" };
        op.Workers.Add(worker);
        _doc.Execute(ProcessOps.AddOperation(op));
        _wpf.Run(() =>
        {
            var (window, box) = Host(FieldKeys.WorkerProfession, new AutocompleteScope(_doc, worker));
            try
            {
                box.Focus();
                box.Text = "Ток";
                Press(box, Key.Enter);
            }
            finally { window.Close(); }
        });
        Assert.Equal(("Токарь", "19149"), (worker.Profession, worker.ProfessionCode));
        _doc.Undo();
        Assert.Equal(("", ""), (worker.Profession, worker.ProfessionCode));
    }

    private Operation AddOperation(string name = "")
    {
        var op = new Operation { Name = name };
        _doc.Execute(ProcessOps.AddOperation(op));
        return op;
    }

    private static AutocompleteController Controller(TextBox box) =>
        ZiTech.App.UI.Autocomplete.Autocomplete.ControllerOf(box) ?? throw new InvalidOperationException("Автодополнение не подключено");

    [Fact]
    public void List_shows_code_detail_and_source_label_and_arrows_pick_the_second_row()
    {
        Use();
        var op = AddOperation();
        _wpf.Run(() =>
        {
            var (window, box) = Host(FieldKeys.OperationCode, new AutocompleteScope(_doc, op));
            try
            {
                box.Focus();
                box.Text = "4110";
                var c = Controller(box);
                Assert.True(c.IsOpen);
                Assert.Equal("4110", c.Items[0].Text);
                Assert.Equal("Токарная", c.Items[0].Detail);
                Assert.Equal(SuggestionSource.Standard, c.Items[0].Source);

                box.Text = "Ток";           // по названию: список операций с «Ток…» и код в строке
                Press(box, Key.Down);
                Assert.Equal(c.Items[1], c.Selected);
                Press(box, Key.Escape);
                Assert.False(c.IsOpen);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void Forced_query_opens_list_on_empty_field_and_Tab_accepts()
    {
        Use();
        var op = AddOperation();
        _wpf.Run(() =>
        {
            var (window, box) = Host(FieldKeys.OperationName, new AutocompleteScope(_doc, op));
            try
            {
                box.Focus();
                var c = Controller(box);
                Assert.False(c.IsOpen);
                c.Query(force: true);
                Assert.True(c.IsOpen);
                var first = c.Items[0].Text;
                Press(box, Key.Tab);
                Assert.Equal(first, box.Text);
                Assert.False(c.IsOpen);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void Choosing_an_operation_fills_name_code_and_typical_profession_first_in_one_undo()
    {
        Use();
        var op = AddOperation();
        _wpf.Run(() =>
        {
            var (window, box) = Host(FieldKeys.OperationName, new AutocompleteScope(_doc, op));
            try
            {
                box.Focus();
                box.Text = "Токарная";
                Controller(box).Accept(Controller(box).Items.First(i => i.Text == "Токарная"));
            }
            finally { window.Close(); }
        });
        Assert.Equal(("Токарная", "4110"), (op.Name, op.Code));
        var worker = Assert.Single(op.Workers);
        Assert.Equal(("19149", "Токарь"), (worker.ProfessionCode, worker.Profession));
        _doc.Undo();
        Assert.Equal(("", "", 0), (op.Name, op.Code, op.Workers.Count));
    }

    [Fact]
    public void Choosing_a_machine_fills_name_model_code_and_limits()
    {
        Use();
        var op = AddOperation("Токарная");
        var machine = new Equipment();
        op.Equipment.Add(machine);
        _wpf.Run(() =>
        {
            var (window, box) = Host(FieldKeys.EquipmentModel, new AutocompleteScope(_doc, machine));
            try
            {
                box.Focus();
                box.Text = "16К20";
                var c = Controller(box);
                Assert.Equal("16К20", c.Items[0].Text);
                c.Accept(c.Items[0]);
            }
            finally { window.Close(); }
        });
        Assert.Equal(("16К20", "16"), (machine.Model, machine.Code));
        Assert.Contains("16К20", machine.Name);
        Assert.Equal((1600d, 11d), (machine.MaxSpindleRpm, machine.MaxPowerKw));
        _doc.Undo();
        Assert.Equal(("", "", null), (machine.Model, machine.Code, machine.MaxSpindleRpm));
    }

    [Fact]
    public void Choosing_a_material_fills_grade_standard_and_density()
    {
        Use();
        var row = new MaterialRow();
        _doc.Execute(ProcessOps.SetProperty(_doc.Process.Source, nameof(SourceData.Materials), new List<MaterialRow> { row }));
        _wpf.Run(() =>
        {
            var (window, box) = Host(FieldKeys.MaterialGrade, new AutocompleteScope(_doc, row));
            try
            {
                box.Focus();
                box.Text = "45";
                var c = Controller(box);
                var pick = c.Items.First(i => i.Text == "45" && i.Item is not null);
                c.Accept(pick);
            }
            finally { window.Close(); }
        });
        Assert.Equal(("45", "ГОСТ 1050-2013", 7826.0), (row.Grade, row.Standard, row.Density));
    }

    [Fact]
    public void Free_text_field_offers_values_from_the_process_and_remembers_typed_ones()
    {
        Use();
        var a = AddOperation();
        var b = AddOperation();
        a.Workshop = "Цех 5";
        _wpf.Run(() =>
        {
            var (window, box) = Host(FieldKeys.OperationWorkshop, new AutocompleteScope(_doc, b));
            try
            {
                box.Focus();
                box.Text = "Це";
                var c = Controller(box);
                Assert.Equal(("Цех 5", SuggestionSource.Process), (c.Items[0].Text, c.Items[0].Source));
                c.Close();
                box.Text = "Цех 7";
                box.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, box, new TextBox()) { RoutedEvent = Keyboard.LostKeyboardFocusEvent });
            }
            finally { window.Close(); }
        });
        Assert.Equal(["Цех 7"], _sp!.GetRequiredService<ZiTech.App.UI.Autocomplete.FieldHistory>().Recent(FieldKeys.OperationWorkshop));
    }

    [Fact]
    public void Field_history_keeps_fifty_latest_without_duplicates_in_app_settings()
    {
        var settings = new AppSettings();
        var history = new ZiTech.App.UI.Autocomplete.FieldHistory(settings);
        for (var i = 0; i < 60; i++) history.Remember("operation.section", "Уч " + i);
        history.Remember("operation.section", "  уч 59 ");
        var recent = history.Recent("operation.section");
        Assert.Equal(50, recent.Count);
        Assert.Equal("уч 59", recent[0]);
        Assert.Equal("Уч 58", recent[1]);
        Assert.Equal(1, recent.Count(x => x.Equals("уч 59", StringComparison.OrdinalIgnoreCase)));
        Assert.Contains("autocomplete.history.operation.section", settings.Extra.Keys);
    }

    [Fact]
    public void Choice_in_a_grid_field_refreshes_related_cells_and_undoes_in_one_step()
    {
        Use();
        var op = AddOperation("Токарная");
        var machine = new Equipment();
        op.Equipment.Add(machine);
        _wpf.Run(() =>
        {
            var sources = _sp!.GetServices<ZiTech.App.Views.Attributes.IAttributeSource>().Where(x => x.AppliesTo(op)).ToList();
            using var vm = new ZiTech.App.Views.Attributes.AttributesViewModel(
                new ZiTech.App.Shell.EditorContext(_doc, op, new FakeShellStub()), sources, null, null);
            var window = new Window { Content = vm.Grid, Left = -20000, Width = 900, Height = 700, ShowActivated = false };
            window.Show();
            try
            {
                window.UpdateLayout();
                var box = vm.Grid.Editor(FieldKeys.EquipmentModel)!;
                box.Focus();
                box.Text = "16К20";
                var c = Controller(box);
                Press(box, Key.Enter);
                Assert.False(c.IsOpen);
                Assert.Equal("16К20", box.Text);
                Assert.Equal("1600", vm.Grid.Editor("equipment.maxSpindleRpm")!.Text);
                Assert.Contains("16К20", vm.Grid.Editor(FieldKeys.EquipmentName)!.Text);
            }
            finally { window.Close(); }
        });
        Assert.Equal(("16К20", "16"), (machine.Model, machine.Code));
        _doc.Undo();
        Assert.Equal(("", "", null), (machine.Model, machine.Code, machine.MaxSpindleRpm));
    }
}

/// <summary>Типовые переходы в тексте перехода: «Точ» в начале строки → «Точить поверхность …», вставка — одна команда.</summary>
[Collection(WpfCollection.Name)]
public sealed class StepTextAutocompleteTests : IDisposable
{
    private readonly WpfApp _wpf;
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zi-st-" + Guid.NewGuid().ToString("N"));
    private readonly DocumentViewModel _doc = new(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
    private ServiceProvider? _sp;

    public StepTextAutocompleteTests(WpfApp wpf) => _wpf = wpf;

    public void Dispose()
    {
        ZiTech.App.UI.Autocomplete.Autocomplete.Use(null);
        _doc.Dispose();
        _sp?.Dispose();
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private Step Prepare(string operationName)
    {
        Directory.CreateDirectory(_dir);
        var services = new ServiceCollection();
        App.ConfigureServices(services, Path.Combine(_dir, "settings.json"));
        _sp = services.BuildServiceProvider();
        ZiTech.App.UI.Autocomplete.Autocomplete.Use(_sp);
        var op = new Operation { Name = operationName };
        _doc.Execute(ProcessOps.AddOperation(op));
        var step = new Step { Text = new ZiTech.Core.Text.RichText("") };
        _doc.Execute(ProcessOps.AddStep(op.Id, step));
        return step;
    }

    private static void Type(ZiTech.App.Views.StepText.RichTextEditor editor, string text)
    {
        var box = editor.TextBox;
        box.Focus();
        new System.Windows.Documents.TextRange(box.Document.ContentStart, box.Document.ContentEnd).Text = text;
        box.CaretPosition = box.Document.ContentEnd.GetInsertionPosition(System.Windows.Documents.LogicalDirection.Backward);
    }

    private static void Press(UIElement target, Key key) =>
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(target)!, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });

    [Fact]
    public void Tochit_at_line_start_offers_turning_templates_and_Enter_inserts_one_undoable_text()
    {
        var step = Prepare("Токарная");
        _wpf.Run(() =>
        {
            var session = new ZiTech.App.Views.StepText.NodeTextSession(_doc, step, new FakeInlineDialogs());
            var editor = new ZiTech.App.Views.StepText.RichTextEditor(session,
                new ZiTech.App.Views.StepText.TextInsertService(new FakeShellStub(), new FakeInlineDialogs()));
            var window = new Window { Content = editor, Left = -20000, Width = 800, Height = 500, ShowActivated = false };
            window.Show();
            try
            {
                window.UpdateLayout();
                Type(editor, "Точ");
                var ac = editor.Suggestions!;
                Assert.True(ac.IsOpen);
                Assert.StartsWith("Точить", ac.Items[0].Text);   // совпадение с начала — первым, вхождение («Расточить») ниже
                Assert.Contains(ac.Items, i => i.Text.StartsWith("Точить поверхность", StringComparison.Ordinal));
                var first = ac.Items[0].Text;
                Press(editor.TextBox, Key.Enter);
                Assert.False(ac.IsOpen);
                Assert.Equal(first, editor.Session.Text.ToPlain());
                Assert.Contains("{…}", step.Text.ToPlain());
                _doc.Undo();                               // шаблон вставлен одной командой
                Assert.Equal("", step.Text.ToPlain());
            }
            finally { editor.Dispose(); window.Close(); }
        });
    }

    [Fact]
    public void Templates_follow_the_operation_kind_and_are_not_offered_in_the_middle_of_a_line()
    {
        var step = Prepare("Токарная");
        _wpf.Run(() =>
        {
            var session = new ZiTech.App.Views.StepText.NodeTextSession(_doc, step, new FakeInlineDialogs());
            var editor = new ZiTech.App.Views.StepText.RichTextEditor(session,
                new ZiTech.App.Views.StepText.TextInsertService(new FakeShellStub(), new FakeInlineDialogs()));
            var window = new Window { Content = editor, Left = -20000, Width = 800, Height = 500, ShowActivated = false };
            window.Show();
            try
            {
                window.UpdateLayout();
                Type(editor, "Сверл");                  // для токарной операции сверление тоже типовое, но не «фрезеровать»
                Assert.NotEmpty(editor.Suggestions!.Items);
                Assert.All(editor.Suggestions!.Items, i => Assert.StartsWith("Сверл", i.Text));
                Type(editor, "Точить поверхность ⌀20 и точить");
                Assert.False(editor.Suggestions!.IsOpen);      // подсказка — по началу строки, а не по последнему слову
            }
            finally { editor.Dispose(); window.Close(); }
        });
    }
}
