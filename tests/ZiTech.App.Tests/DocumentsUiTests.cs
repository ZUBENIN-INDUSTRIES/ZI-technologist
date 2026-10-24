using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Documents;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Documents;
using ZiTech.Storage;

namespace ZiTech.App.Tests.DocumentsUi;

/// <summary>Общая подготовка: ТП с двумя операциями и переходами в документе.</summary>
public abstract class DocumentsUiFixture : IDisposable
{
    protected readonly DocumentViewModel Doc;
    protected readonly Operation Op1, Op2;
    protected readonly Step Step1;

    protected DocumentsUiFixture()
    {
        var p = TechProcess.CreateNew();
        Op1 = new Operation { Name = "Токарная" };
        Step1 = new Step();
        Op1.Children.Add(Step1);
        Op2 = new Operation { Name = "Фрезерная" };
        p.Children.Add(Op1);
        p.Children.Add(Op2);
        Numbering.Apply(p, p.Numbering);
        Doc = new DocumentViewModel(p, new ZitAssets(), null, null, null);
    }

    public void Dispose() => Doc.Dispose();

    protected TechProcess P => Doc.Process;
    protected CardDef Card(string formId) => P.Cards.Cards.Single(c => c.FormId == formId);
}

public sealed class CardSetOpsTests : DocumentsUiFixture
{
    [Fact]
    public void Add_move_and_remove_card_are_undoable_edits()
    {
        using var vm = new CardsViewModel(Doc, null!);
        var before = P.Cards.Cards.Select(c => c.FormId).ToList();

        var id = vm.AddCard(FormIds.InspectionCard);
        Assert.Equal(FormIds.InspectionCard, P.Cards.Cards[^1].FormId);
        Assert.Equal(id, vm.SelectedCard?.Id);

        vm.MoveSelected(-1);
        Assert.Equal(FormIds.InspectionCard, P.Cards.Cards[^2].FormId);

        Doc.Execute(CardSetOps.RemoveCard(id!.Value));
        Assert.DoesNotContain(P.Cards.Cards, c => c.Id == id);

        Doc.Undo(); Doc.Undo(); Doc.Undo();
        Assert.Equal(before, P.Cards.Cards.Select(c => c.FormId).ToList());
    }

    [Fact]
    public void Set_options_go_through_history_and_survive_undo_of_neighbours()
    {
        using var vm = new CardsViewModel(Doc, null!);
        vm.MergeOperationCards = true;
        vm.FirstPage = "5";
        vm.FirstPage = "0";           // неверный номер не принимается
        vm.FirstPage = "abc";
        Assert.True(P.Cards.MergeOperationCards);
        Assert.Equal(5, P.Cards.FirstPage);

        Doc.Undo();
        Assert.Equal(1, P.Cards.FirstPage);
        Assert.True(P.Cards.MergeOperationCards);
        Doc.Undo();
        Assert.False(P.Cards.MergeOperationCards);
        Doc.Redo(); Doc.Redo();
        Assert.Equal((true, 5), (P.Cards.MergeOperationCards, P.Cards.FirstPage));
    }

    [Fact]
    public void Card_parameters_and_designations_are_written_to_the_card()
    {
        using var vm = new CardsViewModel(Doc, null!);
        var route = Card(FormIds.RouteCard);
        vm.SelectedCard = vm.Cards.Single(c => c.Id == route.Id);

        var d = vm.Details!;
        d.EmptyRowsAfterOperation = "2";
        d.PrintModes = false;
        d.ToolingPrintIndex = (int)ToolingPrint.SingleLine;
        d.Rows.Single().Designation = "МК-001";

        var s = CardSettings.From(route.Options);
        Assert.Equal((2, false, ToolingPrint.SingleLine), (s.EmptyRowsAfterOperation, s.PrintModes, s.ToolingPrint));
        Assert.Equal("МК-001", route.Designation);

        Doc.Undo();   // обозначение (после отмены объекты карт — новые, берём заново)
        Assert.Equal("", Card(FormIds.RouteCard).Designation);
        Doc.Undo(); Doc.Undo(); Doc.Undo();
        Assert.Equal(0, CardSettings.From(Card(FormIds.RouteCard).Options).EmptyRowsAfterOperation);
    }

    [Fact]
    public void Operation_card_has_one_designation_row_per_operation()
    {
        using var vm = new CardsViewModel(Doc, null!);
        var ok = Card(FormIds.OperationCard);
        vm.SelectedCard = vm.Cards.Single(c => c.Id == ok.Id);
        var rows = vm.Details!.Rows;
        Assert.Equal(2, rows.Count);
        rows[1].Designation = "ОК-020";
        Assert.Equal("ОК-020", ok.Designations[Op2.Id]);
    }
}

public sealed class ApplicabilityTests : DocumentsUiFixture
{
    [Fact]
    public void Header_click_toggles_whole_column_and_removed_operation_leaves_the_card()
    {
        using var vm = new ApplicabilityViewModel(Doc);
        var ok = Card(FormIds.OperationCard);

        vm.ToggleColumn(ok.Id);                       // все были отмечены -> снять все
        Assert.All(new[] { Op1.Id, Op2.Id }, id => Assert.False(vm.IsApplicable(ok.Id, id)));
        var pages = DocumentExporter.BuildPages(DocumentExporter.Snapshot(P), new ZitAssets(), new AppSettings());
        Assert.DoesNotContain(pages, pg => pg.FormId == FormIds.OperationCard);

        vm.Set(ok.Id, Op2.Id, true);                   // одна операция обратно
        vm.ToggleColumn(ok.Id);                        // есть снятые -> поставить все
        Assert.All(new[] { Op1.Id, Op2.Id }, id => Assert.True(vm.IsApplicable(ok.Id, id)));

        Doc.Undo();
        Assert.True(vm.IsApplicable(ok.Id, Op2.Id));
        Assert.False(vm.IsApplicable(ok.Id, Op1.Id));
    }

    [Fact]
    public void Title_page_column_is_not_editable()
    {
        using var vm = new ApplicabilityViewModel(Doc);
        Assert.False(vm.CanEdit(Card(FormIds.TitlePage).Id));
        Assert.True(vm.CanEdit(Card(FormIds.OperationCard).Id));
    }
}

public sealed class ApprovalTests : DocumentsUiFixture
{
    [Fact]
    public void Roles_names_dates_and_custom_roles_are_edits_of_the_tp_sheet()
    {
        using var vm = new ApprovalViewModel(Doc);
        Assert.Equal(ApprovalSheet.DefaultRoles, vm.Rows.Select(r => r.Role).ToList());

        vm.Rows[0].Name = "Иванов";
        vm.Rows[0].Date = new DateTime(2026, 10, 24);
        vm.Rows[0].Role = "Другая";                    // стандартную роль переименовать нельзя
        vm.AddRole("Метролог");
        Assert.Equal(6, vm.Rows.Count);
        Assert.True(vm.Rows[5].IsCustomRole);
        vm.Rows[5].Role = "Технолог";

        var sig = P.Approvals.Default;
        Assert.Equal(("Разработал", "Иванов", new DateOnly(2026, 10, 24)), (sig[0].Role, sig[0].Name, sig[0].Date!.Value));
        Assert.Equal("Технолог", sig[5].Role);

        vm.Remove(vm.Rows[0]);                         // стандартную роль удалить нельзя
        Assert.Equal(6, sig.Count);
        vm.Remove(vm.Rows[5]);
        Assert.Equal(5, P.Approvals.Default.Count);
        Doc.Undo();
        Assert.Equal("Технолог", P.Approvals.Default[5].Role);
    }

    [Fact]
    public void Operation_can_use_own_signatures_copied_from_the_tp_and_go_back()
    {
        using var vm = new ApprovalViewModel(Doc);
        P.Approvals.Default[0].Name = "Иванов";
        vm.SelectedScope = vm.Scopes.Single(s => s.OperationId == Op2.Id);
        Assert.False(vm.RowsEnabled);

        vm.ModeIndex = 1;
        Assert.True(vm.RowsEnabled);
        Assert.Equal(Op2.Id, Op2.ApprovalOverride);
        vm.Rows[0].Name = "Петров";
        Assert.Equal("Петров", P.Approvals.PerOperation[Op2.Id][0].Name);
        Assert.Equal("Иванов", P.Approvals.Default[0].Name);
        Assert.Equal("Петров", CardSignatures(Op2)[0].Name);

        vm.ModeIndex = 0;
        Assert.Null(Op2.ApprovalOverride);
        Assert.Equal("Иванов", CardSignatures(Op2)[0].Name);
        Doc.Undo();
        Assert.Equal(Op2.Id, Op2.ApprovalOverride);
    }

    private List<Signature> CardSignatures(Operation op) =>
        op.ApprovalOverride is { } k && P.Approvals.PerOperation.TryGetValue(k, out var own) ? own : P.Approvals.Default;
}

public sealed class ExporterTests : DocumentsUiFixture
{
    private sealed class Collect : IProgress<ExportMessage>
    {
        public readonly List<ExportMessage> Items = [];
        public void Report(ExportMessage value) => Items.Add(value);
    }

    private static string TempFolder() => Path.Combine(Path.GetTempPath(), "zitech-export-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Export_writes_pdf_and_xlsx_named_after_the_designation()
    {
        P.Info.DocumentDesignation = "ТП-001";
        var folder = TempFolder();
        try
        {
            var log = new Collect();
            var r = DocumentExporter.Export(DocumentExporter.Snapshot(P), new ZitAssets(), new AppSettings(), folder,
                ExportFormats.Pdf | ExportFormats.Xlsx, log, CancellationToken.None);

            Assert.Equal(["ТП-001 Комплект документов.pdf", "ТП-001 Комплект документов.xlsx"], r.Files.Select(f => Path.GetFileName(f)!).ToArray());
            Assert.All(r.Files, f => Assert.True(new FileInfo(f).Length > 1000));
            Assert.True(r.PageCount > 0);
            Assert.Contains(log.Items, m => m.Text.StartsWith("Начало формирования"));
            Assert.Empty(Directory.GetFiles(folder, "*.tmp*"));
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [Fact]
    public void Cancel_stops_the_run_and_leaves_no_files()
    {
        var folder = TempFolder();
        using var cts = new CancellationTokenSource();
        var log = new Collect();
        var cancelOnFirst = new Progress0(m => { log.Report(m); cts.Cancel(); });
        try
        {
            Assert.ThrowsAny<OperationCanceledException>(() => DocumentExporter.Export(DocumentExporter.Snapshot(P), new ZitAssets(),
                new AppSettings(), folder, ExportFormats.Pdf, cancelOnFirst, cts.Token));
            Assert.Empty(Directory.GetFiles(folder));
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [Fact]
    public void Missing_sketches_are_reported_as_warning()
    {
        var folder = TempFolder();
        try
        {
            var log = new Collect();
            DocumentExporter.Export(DocumentExporter.Snapshot(P), new ZitAssets(), new AppSettings(), folder, ExportFormats.Pdf, log, CancellationToken.None);
            Assert.Contains(log.Items, m => m.IsWarning && m.Text.Contains("Эскизы не обнаружены"));
            Assert.Contains(log.Items, m => !m.IsWarning && m.Text.StartsWith("Формирование:"));
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    private sealed class Progress0(Action<ExportMessage> a) : IProgress<ExportMessage>
    {
        public void Report(ExportMessage value) => a(value);
    }
}

public sealed class PreviewTests : DocumentsUiFixture
{
    private static async Task<T> Within<T>(Task<T> t, int ms)
    {
        if (await Task.WhenAny(t, Task.Delay(ms)) != t) throw new TimeoutException($"Нет результата за {ms} мс");
        return await t;
    }

    [Fact]
    public async Task Pages_follow_the_model_within_one_second_after_an_edit()
    {
        using var vm = new PreviewViewModel(Doc, new AppSettings());
        await vm.LastBuild;                            // первая сборка (прогрев)
        var before = vm.Pages.Count;
        Assert.True(before > 0);

        var changed = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        vm.PagesChanged += (_, _) => changed.TrySetResult(vm.Pages.Count);
        var clock = Stopwatch.StartNew();
        for (var i = 0; i < 6; i++) Doc.Execute(ProcessOps.AddOperation(new Operation { Name = "Ещё " + i }));

        var after = await Within(changed.Task, 1000);
        Assert.True(clock.ElapsedMilliseconds <= 1000);
        Assert.True(after > before);
    }

    [Fact]
    public async Task Burst_of_edits_makes_a_single_build()
    {
        using var vm = new PreviewViewModel(Doc, new AppSettings(), TimeSpan.FromMilliseconds(150));
        await vm.LastBuild;
        var builds = 0;
        vm.PagesChanged += (_, _) => Interlocked.Increment(ref builds);
        for (var i = 0; i < 5; i++) Doc.Execute(ProcessOps.AddOperation(new Operation()));
        await vm.LastBuild;
        await Task.Delay(300);
        Assert.Equal(1, builds);
    }

    [Fact]
    public async Task Selected_operation_and_step_light_up_their_rows_and_open_their_page()
    {
        using var vm = new PreviewViewModel(Doc, new AppSettings(), TimeSpan.FromMilliseconds(10));
        await vm.LastBuild;

        Doc.SelectedObject = Op2;
        var ids = vm.HighlightIds;
        Assert.Contains(Op2.Id, ids);
        Assert.DoesNotContain(Op1.Id, ids);
        var page = vm.CurrentPage!;
        Assert.True(page.Rows.Any(r => r.SourceId == Op2.Id) || page.OperationId == Op2.Id);

        Doc.SelectedObject = Step1;
        Assert.Equal([Step1.Id], vm.HighlightIds.ToArray());
        vm.Highlight = false;
        Assert.Empty(vm.HighlightIds);
    }

    [Fact]
    public async Task Highlight_rectangles_cover_exactly_the_rows_of_the_selected_node()
    {
        using var vm = new PreviewViewModel(Doc, new AppSettings(), TimeSpan.FromMilliseconds(10));
        await vm.LastBuild;
        var page = vm.Pages.First(p => p.Rows.Any(r => r.SourceId == Op2.Id));

        var rects = PageVisual.HighlightRects(page, new HashSet<Guid> { Op2.Id });
        Assert.Equal(page.Rows.Count(r => r.SourceId == Op2.Id), rects.Count);
        Assert.All(rects, r => Assert.InRange(r.Top, 0, page.HeightMm));
        Assert.Empty(PageVisual.HighlightRects(page, new HashSet<Guid> { Guid.NewGuid() }));
    }
}

[Collection(WpfCollection.Name)]
public sealed class DocumentsViewsTests(WpfApp wpf) : DocumentsUiFixture
{
    [Fact]
    public void Card_set_tab_and_preview_load_render_and_draw_the_page()
    {
        var nonWhite = 0;
        var highlighted = 0;
        wpf.Run(() =>
        {
            var settings = new AppSettings();
            var tab = new ZiTech.App.Views.Documents.CardSetTabProvider(new DocumentsController(null!, settings))
                .Create(new ZiTech.App.Shell.EditorContext(Doc, P, null!));
            var preview = new PreviewPanelProvider(settings).Create(new ZiTech.App.Shell.PanelContext(Doc, null!, _ => { }));
            var grid = new System.Windows.Controls.Grid();
            grid.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition());
            grid.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition());
            System.Windows.Controls.Grid.SetColumn(preview, 1);
            grid.Children.Add(tab);
            grid.Children.Add(preview);
            var host = new System.Windows.Window { Content = grid, Width = 1500, Height = 800 };
            host.Show();
            try
            {
                var tabs = (System.Windows.Controls.TabControl)tab;
                foreach (System.Windows.Controls.TabItem item in tabs.Items) { tabs.SelectedItem = item; host.UpdateLayout(); }
                var cards = ((CardSetViewModel)tab.DataContext).Cards;
                foreach (var c in cards.Cards.ToList()) { cards.SelectedCard = c; host.UpdateLayout(); }
                tabs.SelectedIndex = 0;

                var view = (PreviewView)preview;
                var pvm = (PreviewViewModel)typeof(PreviewView).GetField("_vm", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(view)!;
                Assert.True(WpfApp.PumpUntil(() => pvm.Pages.Count > 0 && pvm.LastBuild.IsCompleted, TimeSpan.FromSeconds(20)),
                    "Предпросмотр не построился");
                Doc.SelectedObject = Op2;
                host.UpdateLayout();
                nonWhite = CountDark(FindVisual<PageVisual>(view)!);
                highlighted = PageVisual.HighlightRects(pvm.Pages.First(p => p.Rows.Any(r => r.SourceId == Op2.Id)), pvm.HighlightIds).Count;
            }
            finally { host.Close(); }
        });
        Assert.True(nonWhite > 500, $"лист нарисован пусто: {nonWhite}");
        Assert.True(highlighted > 0, "строки выбранной операции не подсвечены");
    }

    private static int CountDark(PageVisual visual)
    {
        var w = (int)visual.ActualWidth;
        var h = (int)visual.ActualHeight;
        var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        bmp.Render(visual);
        var pixels = new byte[w * h * 4];
        bmp.CopyPixels(pixels, w * 4, 0);
        var n = 0;
        for (var i = 0; i < pixels.Length; i += 4)
            if (pixels[i] < 200 || pixels[i + 1] < 200 || pixels[i + 2] < 200) n++;
        return n;
    }

    private static T? FindVisual<T>(System.Windows.DependencyObject root) where T : System.Windows.DependencyObject
    {
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var c = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (c is T t) return t;
            if (FindVisual<T>(c) is { } r) return r;
        }
        return null;
    }
}
