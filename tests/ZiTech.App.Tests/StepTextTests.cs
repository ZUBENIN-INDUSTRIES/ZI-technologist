using System.Windows.Documents;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Dialogs;
using ZiTech.App.Views.StepText;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Storage;

namespace ZiTech.App.Tests;

/// <summary>Диалоги отвечают заранее заданным объектом (без окон).</summary>
internal sealed class FakeInlineDialogs : IInlineObjectDialogs
{
    public Func<InlineKind, RichText, InlineObject?> OnCreate { get; set; } = (k, c) => InlineObjectDialogs.NewObject(k, c);
    public Func<InlineObject, InlineObject?> OnEdit { get; set; } = o => o;
    public string Symbols { get; set; } = "⌀";

    public InlineObject? Create(InlineKind kind, RichText context) => OnCreate(kind, context);
    public InlineObject? Edit(InlineObject obj, RichText context) => OnEdit(obj);
    public void PickSymbols(Action<string> chosen) => chosen(Symbols);
}

public class StepTextTests : IDisposable
{
    internal readonly DocumentViewModel _doc = new(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
    internal readonly FakeInlineDialogs _dialogs = new();
    public void Dispose() => _doc.Dispose();

    internal Step AddStep(RichText? text = null)
    {
        var op = new Operation { Name = "Токарная" };
        _doc.Execute(ProcessOps.AddOperation(op));
        var step = new Step { Text = text ?? new RichText("Точить ") };
        _doc.Execute(ProcessOps.AddStep(op.Id, step));
        return step;
    }

    // ── Диалоги ──

    [Fact]
    public void Dimension_dialog_fills_deviations_from_gost_field()
    {
        var vm = new DimensionDialogViewModel(new DimensionObj()) { NominalText = "20", IncludeGrade = true };
        vm.SelectedDeviation = "js";
        vm.SelectedGrade = 6;
        Assert.Equal(("0,0065", "-0,0065"), (vm.UpperText.Replace("−", "-"), vm.LowerText.Replace("−", "-")));
        Assert.Equal("20js6(±0,0065)", vm.Preview);

        vm.Hole = true;
        vm.NominalText = "30";
        vm.SelectedDeviation = "H";
        vm.SelectedGrade = 7;
        Assert.Equal("30H7(+0,021)", vm.Preview);
        Assert.Contains("30,021", vm.LimitsText);

        vm.Diameter = true;
        vm.IncludeGrade = false;
        Assert.Equal("⌀30+0,021", vm.Preview);
    }

    [Fact]
    public void Dimension_dialog_preferred_filter_and_standard_series()
    {
        var vm = new DimensionDialogViewModel(new DimensionObj()) { NominalText = "25" };
        // Все основные отклонения и квалитеты видны всегда (без «Типа квалитета»).
        Assert.Equal(Tolerances.ShaftDeviations, vm.Deviations);
        Assert.Equal(Tolerances.Grades, vm.Grades);
        vm.Hole = true;
        Assert.Contains("ZC", vm.Deviations);
        vm.PickStandard(36);
        Assert.Equal("36", vm.NominalText);
        Assert.Contains(DimensionDialogViewModel.SeriesByDecade("Ra40"), d => d.values.Contains(34));

        vm.NominalText = "";
        Assert.False(vm.CanAccept);
        Assert.NotNull(vm.Error);
    }

    [Theory]
    [InlineData("js", 6, "0,0095", "-0,0095")]
    [InlineData("g", 6, "-0,01", "-0,029")]
    [InlineData("H", 7, "0,03", "0")]
    public void Dimension_dialog_field_for_55_gives_gost_deviations(string dev, int grade, string upper, string lower)
    {
        string U(DimensionDialogViewModel v) => v.UpperText.Replace("−", "-");
        string L(DimensionDialogViewModel v) => v.LowerText.Replace("−", "-");

        // Выбор в сетке; сначала другое поле — числа должны смениться, даже при снятом «Включить в обозначение».
        var vm = new DimensionDialogViewModel(new DimensionObj()) { NominalText = "55" };
        vm.Hole = char.IsUpper(dev[0]);
        vm.SelectedDeviation = vm.Hole ? "F" : "f";
        vm.SelectedGrade = 9;
        vm.SelectedDeviation = dev;
        vm.SelectedGrade = grade;
        Assert.False(vm.IncludeGrade);
        Assert.Equal((upper, lower), (U(vm), L(vm)));
        Assert.Equal((dev, grade.ToString()), (vm.DeviationText, vm.GradeText));

        // Ручной ввод текстом — те же числа; регистр задаёт вал/отверстие.
        var typed = new DimensionDialogViewModel(new DimensionObj()) { NominalText = "55" };
        typed.DeviationText = dev;
        typed.GradeText = grade.ToString();
        Assert.Equal(char.IsUpper(dev[0]), typed.Hole);
        Assert.Equal((dev, (int?)grade), (typed.SelectedDeviation, typed.SelectedGrade));
        Assert.Equal((upper, lower), (U(typed), L(typed)));
        var built = Assert.IsType<DimensionObj>(typed.Build(out _));
        Assert.Equal((dev, (int?)grade, typed.Hole), (built.Deviation, built.Grade, built.Hole));
    }

    [Fact]
    public void Dimension_dialog_manual_text_syncs_with_grid_and_flags_unknown()
    {
        var vm = new DimensionDialogViewModel(new DimensionObj()) { NominalText = "55", DeviationText = "k", GradeText = "6" };
        Assert.Equal("k", vm.SelectedDeviation);
        var upper = vm.UpperText;

        vm.DeviationText = "kk";                    // неизвестно: подсветка, числа не трогаем
        Assert.True(vm.DeviationInvalid);
        Assert.Equal(upper, vm.UpperText);
        Assert.False(vm.CanAccept);
        vm.GradeText = "25";
        Assert.True(vm.GradeInvalid);
        vm.SelectedGrade = 7;                       // выбор в сетке переписывает поле
        Assert.Equal(("7", false), (vm.GradeText, vm.GradeInvalid));

        vm.DeviationText = "K";                     // прописная — отверстие
        Assert.True(vm.Hole);
        Assert.Equal("K", vm.SelectedDeviation);
        vm.Hole = false;                            // переключатель — та же буква строчной
        Assert.Equal(("k", "k"), (vm.SelectedDeviation, vm.DeviationText));

        vm.UpperText = "0,05";                      // ручная правка живёт, пока не сменили поле
        vm.IncludeGrade = true;
        Assert.Equal("0,05", vm.UpperText);
        vm.SelectedGrade = 6;
        Assert.NotEqual("0,05", vm.UpperText);
    }

    [Fact]
    public void Dimension_dialog_edits_copy_and_keeps_id_param_and_marker()
    {
        var original = new DimensionObj { Nominal = 25, Diameter = true, Deviation = "h", Grade = 12, Upper = 0, Lower = -0.21, ParamName = "D1", Marker = 4 };
        var vm = new DimensionDialogViewModel(original);
        Assert.Equal("h", vm.SelectedDeviation);
        Assert.Equal(12, vm.SelectedGrade);
        vm.NominalText = "30";
        var result = Assert.IsType<DimensionObj>(vm.Build(out _));
        Assert.Equal((original.Id, "D1", 4, 30.0), (result.Id, result.ParamName!, result.Marker!.Value, result.Nominal));
        Assert.Equal(-0.21, result.Lower);  // 30 мм — тот же интервал 18…30
        Assert.Equal(25, original.Nominal);
    }

    [Fact]
    public void Other_dialogs_build_objects_with_preview()
    {
        var thread = new ThreadDialogViewModel(new ThreadObj { Diameter = 20, Pitch = 2.5, Tolerance = "6g" });
        Assert.Equal("M20-6g", thread.Preview);
        thread.Fine = true;
        Assert.Equal([2, 1.5, 1], thread.Pitches);
        Assert.Equal("M20×2-6g", thread.Preview);
        thread.Internal = true;
        Assert.Equal("M20×2-6H", thread.Preview);
        thread.TypeCode = "Tr";
        Assert.True(thread.IsManual);
        Assert.Equal("Tr40×6-7e", thread.Preview);

        var rough = new RoughnessDialogViewModel(new RoughnessObj { Value = 3.2 }) { Parameter = "Rz", ValueText = "25" };
        Assert.Contains(25.0, rough.Values);
        Assert.Equal("Rz 25", rough.Preview);

        var angle = new AngleDialogViewModel(new AngleObj()) { DegreesText = "45", MinutesText = "30", UpperDeg = "0", UpperMin = "15", LowerMin = "15" };
        Assert.Equal("45°30′±15′", angle.Preview);

        var form = new FormToleranceDialogViewModel(new FormToleranceObj()) { ValueText = "0,02", Base1 = "А" };
        form.SelectedKind = FormToleranceDialogViewModel.Kinds.Single(k => k.Title == "Перпендикулярности");
        Assert.Equal("[⊥|0,02|А]", form.Preview);
        form.SelectedKind = FormToleranceDialogViewModel.Kinds.Single(k => k.Title == "Круглости");
        Assert.Equal("[○|0,02]", form.Preview);   // у допуска формы баз нет

        Assert.Equal("5 кг", new QuantityDialogViewModel(new QuantityObj()) { ValueText = "5", Unit = "кг" }.Preview);
        var marker = (MarkerDialogViewModel)InlineObjectDialogs.ViewModelFor(InlineObjectDialogs.NewObject(InlineKind.Marker, new RichText { Segments = { new MarkerObj { Number = 2 } } })!, new RichText())!;
        Assert.Equal("(3)", marker.Preview);
    }

    // ── Текст узла: вставка, правка, удаление — отменяемые команды ──

    [Fact]
    public void Insert_edit_and_remove_objects_are_undoable()
    {
        var step = AddStep();
        var session = new NodeTextSession(_doc, step, _dialogs);
        _dialogs.OnCreate = (_, _) => new DimensionObj { Nominal = 40, Diameter = true };

        Assert.True(session.InsertAtEnd(InlineKind.Dimension));
        Assert.Equal("Точить ⌀40", step.Text.ToPlain());
        var id = step.Text.Objects.Single().Id;

        _dialogs.OnEdit = o => { ((DimensionObj)o).Nominal = 42; return o; };
        Assert.True(session.Edit(id));
        Assert.Equal("Точить ⌀42", step.Text.ToPlain());

        Assert.True(session.Remove(id));
        Assert.Equal("Точить ", step.Text.ToPlain());
        _doc.Undo();
        Assert.Equal("Точить ⌀42", step.Text.ToPlain());
        _doc.Undo();
        Assert.Equal("Точить ⌀40", step.Text.ToPlain());
        _doc.Undo();
        Assert.Equal("Точить ", step.Text.ToPlain());
    }

    [Fact]
    public void Parameters_table_lists_objects_and_edits_name_flag_comment()
    {
        var dim = new DimensionObj { Nominal = 40, Diameter = true };
        var step = AddStep(new RichText { Segments = { new TextRun { Text = "Точить " }, dim, new SymbolObj { Symbol = "≤" } } });
        using var vm = new ParametersViewModel(new NodeTextSession(_doc, step, _dialogs));
        var row = Assert.Single(vm.Rows);
        Assert.Equal(("Размер", "⌀40"), (row.Kind, row.Value));

        row.Name = "D";
        vm.Rows[0].ShowParamName = true;
        vm.Rows[0].Comment = "чистовой";
        Assert.Equal("Точить D=⌀40≤", step.Text.ToPlain());
        Assert.Equal("чистовой", step.Text.Objects.First().Comment);

        vm.RemoveCommand.Execute(vm.Rows[0]);
        Assert.Empty(vm.Rows);
        Assert.True(vm.IsEmpty);
        _doc.Undo();
        Assert.Equal("D", Assert.Single(vm.Rows).Name);
    }

    [Fact]
    public void Ribbon_insert_without_editor_appends_to_selected_node_and_alt_keys_are_set()
    {
        var shell = new SelectedDocShell(_doc);
        var service = new TextInsertService(shell, _dialogs);
        var ribbon = new TextInsertRibbon(service);
        var symbols = Assert.Single(ribbon.GetItems());
        Assert.Equal(RibbonTabs.ContextStep, symbols.Tab);   // «Переход → Символы ▾»
        var items = symbols.MenuItems!.ToList();
        Assert.Equal(["S", "R", "P", "T", "A", "M"], items.Where(i => i.Gesture is not null).Select(i => i.Gesture!.Key.ToString()));

        Assert.False(service.CanInsert());     // выбран корень
        var step = AddStep();
        _doc.SelectedObject = step;
        Assert.True(service.CanInsert());
        _dialogs.OnCreate = (k, c) => InlineObjectDialogs.NewObject(k, c);
        items.Single(i => i.Label == "Маркер").Command.Execute(null);
        Assert.Equal("Точить (1)", step.Text.ToPlain());
        items.Single(i => i.Label == "Символ…").Command.Execute(null);
        Assert.Equal("Точить (1)⌀", step.Text.ToPlain());
    }

    [Fact]
    public void Module_replaces_text_tabs_and_adds_parameters_tab()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IShell>(new SelectedDocShell(_doc));
        services.AddSingleton(new AppSettings());
        ZiTech.App.Views.Navigator.NavigatorModule.AddNavigator(services);
        services.AddStepText();
        using var sp = services.BuildServiceProvider();
        var all = sp.GetServices<IEditorTabProvider>().ToList();
        var stepTabs = ProviderSet.EditorTabs(all, new Step());
        Assert.IsType<RichTextTabProvider>(stepTabs.Single(t => t.Id == "step.text"));
        Assert.Contains(stepTabs, t => t.Id == "step.params" && t.Title == "Параметры");
        Assert.IsType<RichTextTabProvider>(ProviderSet.EditorTabs(all, new Comment()).Single(t => t.Id == "comment.text"));
        Assert.IsType<RichTextTabProvider>(ProviderSet.EditorTabs(all, new TechInstruction()).Single(t => t.Id == "instruction.text"));
        Assert.Contains(sp.GetServices<IRibbonContributor>(), c => c is TextInsertRibbon);
    }

    [Fact]
    public void Step_number_field_sets_manual_number()
    {
        var step = AddStep();
        using var vm = new StepNumberViewModel(_doc, step);
        vm.Number = "1а";
        Assert.Equal(("1а", true), (step.Number, step.ManualNumber));
        _doc.Undo();
        Assert.Equal(("1", false), (step.Number, step.ManualNumber));
    }

    internal sealed class SelectedDocShell(DocumentViewModel doc) : IShell
    {
        public DocumentViewModel? ActiveDocument => doc;
        public event EventHandler? ActiveDocumentChanged { add { } remove { } }
        public IReadOnlyList<DocumentViewModel> Documents => [doc];
        public IDialogService Dialogs => throw new NotSupportedException();
        public DocumentViewModel NewDocument() => throw new NotSupportedException();
        public DocumentViewModel? OpenFile(string path) => throw new NotSupportedException();
        public DocumentViewModel OpenProcess(TechProcess process, ZitAssets assets, string? path, bool markDirty) => throw new NotSupportedException();
        public bool Save(DocumentViewModel d) => false;
        public bool SaveAs(DocumentViewModel d) => false;
        public bool CloseDocument(DocumentViewModel d) => false;
        public void ShowHome() { }
        public void ShowToolTab(string id, string title, Func<System.Windows.FrameworkElement> create) { }
        public void Log(string text, MessageSeverity severity = MessageSeverity.Info) { }
    }
}

[Collection(WpfCollection.Name)]
public sealed class StepTextWpfTests(WpfApp wpf) : IDisposable
{
    private readonly StepTextTests _t = new();
    private DocumentViewModel _doc => _t._doc;
    private FakeInlineDialogs _dialogs => _t._dialogs;
    private Step AddStep(RichText? text = null) => _t.AddStep(text);
    public void Dispose() => _t.Dispose();

    // ── Редактор на WPF ──

    [Fact]
    public void Editor_shows_objects_inserts_at_caret_and_delete_is_undoable()
    {
        var dim = new DimensionObj { Nominal = 20, Deviation = "js", Grade = 6, Upper = 0.0065, Lower = -0.0065 };
        var step = AddStep(new RichText { Segments = { new TextRun { Text = "Точить ", Bold = true }, dim, new TextRun { Text = "2", Script = Script.Super }, new TextRun { Text = "\nконец" } } });
        _doc.SelectedObject = step;
        wpf.Run(() =>
        {
            var hub = new TextInsertService(new StepTextTests.SelectedDocShell(_doc), _dialogs);
            var provider = new RichTextTabProvider("step.text", "Текст перехода", x => x is Step, false, hub, _dialogs);
            var view = (NodeTextView)provider.Create(new EditorContext(_doc, step, new StepTextTests.SelectedDocShell(_doc)));
            var host = new System.Windows.Window { Content = view, Width = 900, Height = 500 };
            host.Show();
            host.UpdateLayout();
            Assert.NotNull(view.NumberBox);
            var box = view.Editor.TextBox;

            // Объект — элемент с Tag, текст и оформление переживают обратное преобразование.
            var containers = box.Document.Blocks.OfType<Paragraph>().SelectMany(p => p.Inlines).OfType<InlineUIContainer>().ToList();
            Assert.Same(dim, Assert.Single(containers).Tag);
            Assert.Equal(2, box.Document.Blocks.Count);
            var back = FlowTextMapper.FromDocument(box.Document);
            Assert.Equal(step.Text.ToPlain(), back.ToPlain());
            Assert.Equal(Script.Super, back.Segments.OfType<TextRun>().Single(r => r.Text == "2").Script);
            Assert.True(back.Segments.OfType<TextRun>().First().Bold);

            // Вставка в позицию курсора — через ленту (активный редактор).
            hub.Activate(view.Editor);
            box.CaretPosition = box.Document.ContentStart.GetPositionAtOffset(3)!;   // внутри «Точить»
            _dialogs.OnCreate = (_, _) => new MarkerObj { Number = 9 };
            hub.Insert(InlineKind.Marker);
            Assert.StartsWith("Т(9)очить", step.Text.ToPlain());

            // Удаление объекта клавишами — правка текста; отмена возвращает объект и редактор его показывает.
            var c = box.Document.Blocks.OfType<Paragraph>().First().Inlines.OfType<InlineUIContainer>().Single(x => x.Tag is DimensionObj);
            box.Selection.Select(c.ElementStart, c.ElementEnd);
            box.Selection.Text = "";
            view.Editor.Flush();
            Assert.DoesNotContain(step.Text.Objects, o => o is DimensionObj);
            _doc.Undo();
            Assert.Contains(step.Text.Objects, o => o is DimensionObj);
            Assert.Contains(box.Document.Blocks.OfType<Paragraph>().SelectMany(p => p.Inlines).OfType<InlineUIContainer>(), x => x.Tag is DimensionObj);

            // Набранный текст записывается одной правкой.
            box.CaretPosition = box.Document.ContentEnd;
            box.CaretPosition.InsertTextInRun(" ок");
            view.Editor.Flush();
            Assert.EndsWith("конец ок", step.Text.ToPlain());
            view.Dispose();
            host.Close();
        });
    }

    [Fact]
    public void Dialog_windows_load_without_exceptions()
    {
        wpf.Run(() =>
        {
            var ctx = new RichText();
            foreach (var kind in Enum.GetValues<InlineKind>().Where(k => k != InlineKind.Symbol))
            {
                var vm = InlineObjectDialogs.ViewModelFor(InlineObjectDialogs.NewObject(kind, ctx)!, ctx)!;
                var w = new InlineObjectWindow(vm);
                w.Show();
                w.UpdateLayout();
                w.Close();
            }
            var st = new SymbolTableWindow(new SymbolTableViewModel(new SymbolFavorites(new AppSettings())));
            st.Show();
            st.UpdateLayout();
            st.Close();
        });
    }

}
