using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Attributes;
using ZiTech.App.Views.Document;
using ZiTech.App.Views.Editors;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;

namespace ZiTech.App.Tests.Attributes;

/// <summary>
/// Оснащение (истории 11–16): каждый путь добавления открывает «Карточку» нового оснащения с курсором в «Наименовании»,
/// двойной щелчок открывает карточку, вид оснастки — выпадающий список сокращений с расшифровкой.
/// </summary>
[Collection(WpfCollection.Name)]
public sealed class ToolingCardTests(WpfApp wpf) : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zi-tooling-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private void WithWindow(Action<MainWindow, DocumentViewModel, ServiceProvider> test)
    {
        Directory.CreateDirectory(_dir);
        wpf.Run(() =>
        {
            var services = new ServiceCollection();
            App.ConfigureServices(services, Path.Combine(_dir, "settings.json"));
            var dialogs = new FakeDialogs();
            for (var i = 0; i < 8; i++) dialogs.SaveAnswers.Enqueue(SaveChoice.Discard);
            services.AddSingleton<IDialogService>(dialogs);
            using var sp = services.BuildServiceProvider();
            var window = sp.GetRequiredService<MainWindow>();
            window.Left = -20000;
            window.Width = 1440;
            window.Height = 900;
            window.Show();
            try
            {
                window.Activate();
                var doc = sp.GetRequiredService<MainViewModel>().NewDocument();
                window.UpdateLayout();
                WpfApp.PumpUntil(() => Descendants(window).OfType<DocumentView>().Any(), TimeSpan.FromSeconds(5));
                test(window, doc, sp);
            }
            finally { window.Close(); }
        });
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        var stack = new Stack<DependencyObject>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var d = stack.Pop();
            yield return d;
            if (d is not Visual) continue;
            for (var i = VisualTreeHelper.GetChildrenCount(d) - 1; i >= 0; i--) stack.Push(VisualTreeHelper.GetChild(d, i));
        }
    }

    private static (Operation Op, Step Step) Fill(DocumentViewModel doc)
    {
        var step = new Step { Number = "1" };
        var other = new Operation { Number = "010", Name = "Фрезерная", Tooling = { new Tooling { Kind = ToolingKind.MeasuringTool, Name = "Штангенциркуль" } } };
        var op = new Operation { Number = "005", Name = "Токарная", Children = { step } };
        doc.Execute(ProcessOps.AddOperation(op));
        doc.Execute(ProcessOps.AddOperation(other));
        return (op, step);
    }

    private static DocumentView View(Window w) => Descendants(w).OfType<DocumentView>().Single();

    private static string? SelectedTab(Window w) => (View(w).EditorTabs.SelectedItem as TabItem)?.Header as string;

    private static void Pump() => WpfApp.PumpUntil(() => false, TimeSpan.FromMilliseconds(100));

    private static T Find<T>(Window w) where T : DependencyObject
    {
        T? found = null;
        Assert.True(WpfApp.PumpUntil(() => (found = Descendants(w).OfType<T>().FirstOrDefault(e => e is not UIElement u || u.IsVisible)) is not null, TimeSpan.FromSeconds(3)),
            "не найдено: " + typeof(T).Name);
        return found!;
    }

    private static void SelectTab(Window w, string header)
    {
        Assert.True(WpfApp.PumpUntil(() => EditorTabSelector.Select(View(w), header), TimeSpan.FromSeconds(2)), "нет вкладки " + header);
        w.UpdateLayout();
    }

    /// <summary>Новое оснащение выбрано, открыта «Карточка», курсор — в «Наименовании».</summary>
    private static void AssertCardOpen(Window w, DocumentViewModel doc, Tooling added)
    {
        Assert.True(ReferenceEquals(added, doc.SelectedObject), "выбран " + doc.SelectedObject);
        Assert.True(WpfApp.PumpUntil(() => SelectedTab(w) == "Карточка", TimeSpan.FromSeconds(2)), "открыта вкладка " + SelectedTab(w));
        Assert.True(WpfApp.PumpUntil(() => Descendants(w).OfType<AttributeGrid>().Any(g => g.IsVisible && g.Editor("tooling.name") is { IsKeyboardFocused: true }),
            TimeSpan.FromSeconds(3)), "курсор не в «Наименовании»");
    }

    private static void DoubleClick(Control c) =>
        c.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = Control.MouseDoubleClickEvent, Source = c });

    [Fact]
    public void Adding_from_step_tooling_tab_opens_the_card_and_undo_removes_it_and_returns_to_the_step()
    {
        WithWindow((w, doc, _) =>
        {
            var (_, step) = Fill(doc);
            doc.SelectedObject = step;
            SelectTab(w, "Оснащение");
            var list = (ResourceListViewModel)Find<ResourceListView>(w).DataContext;

            list.AddMenu().Single(e => e.Header == "Инструмент").Run!();
            var added = Assert.Single(step.Tooling);
            Assert.Equal(ToolingKind.CuttingTool, added.Kind);
            AssertCardOpen(w, doc, added);

            doc.Undo();
            Assert.Empty(step.Tooling);
            Assert.Same(step, doc.SelectedObject);
        });
    }

    [Fact]
    public void Adding_from_process_objects_in_step_tab_opens_the_copy()
    {
        WithWindow((w, doc, _) =>
        {
            var (_, step) = Fill(doc);
            doc.SelectedObject = step;
            SelectTab(w, "Оснащение");
            var list = (ResourceListViewModel)Find<ResourceListView>(w).DataContext;

            list.AddMenu().Single(e => e.Header == "Объекты из ТП").Children!.Single(e => e.Header.Contains("Штангенциркуль")).Run!();
            var added = Assert.Single(step.Tooling);
            Assert.Equal("Штангенциркуль", added.Name);
            AssertCardOpen(w, doc, added);
        });
    }

    [Fact]
    public void Adding_from_operation_table_menu_and_from_process_opens_the_card_and_undo_returns_to_the_operation()
    {
        WithWindow((w, doc, _) =>
        {
            var (op, _) = Fill(doc);
            doc.SelectedObject = op;
            var grid = Find<AttributeGrid>(w);
            var add = grid.Groups.Single(g => g.Key == "tooling").Actions.Single(a => a.Key == "operation.tooling.add");

            add.Menu!.Single(a => a.Label == "Приспособление").Command.Execute(null);
            var fixture = Assert.Single(op.Tooling);
            AssertCardOpen(w, doc, fixture);
            doc.Undo();
            Assert.Empty(op.Tooling);
            Assert.Same(op, doc.SelectedObject);

            Pump();
            grid = Find<AttributeGrid>(w);
            add = grid.Groups.Single(g => g.Key == "tooling").Actions.Single(a => a.Key == "operation.tooling.add");
            add.Menu!.Single(a => a.Key == "operation.tooling.add.process").Menu!.Single().Command.Execute(null);
            var copy = Assert.Single(op.Tooling);
            Assert.Equal("Штангенциркуль", copy.Name);
            AssertCardOpen(w, doc, copy);
        });
    }

    [Fact]
    public void Ribbon_tooling_button_opens_the_card_with_cursor_in_name()
    {
        WithWindow((w, doc, sp) =>
        {
            var (op, step) = Fill(doc);
            doc.SelectedObject = step;
            Assert.True(sp.GetRequiredService<RibbonRegistry>().Execute("process.addTooling"));
            var added = Assert.Single(op.Tooling);
            AssertCardOpen(w, doc, added);
            doc.Undo();
            Assert.Same(step, doc.SelectedObject);
        });
    }

    [Fact]
    public void Double_click_on_card_in_tooling_tab_section_header_and_table_row_opens_the_tooling_card()
    {
        WithWindow((w, doc, _) =>
        {
            var (op, step) = Fill(doc);
            var stepTool = new Tooling { Kind = ToolingKind.CuttingTool, Name = "Резец" };
            var opTool = new Tooling { Kind = ToolingKind.Fixture, Name = "Патрон" };
            doc.Execute(ResourceOps.Add(step.Tooling, stepTool));
            doc.Execute(ResourceOps.Add(op.Tooling, opTool));

            // Вкладка «Оснащение»: карточка в списке.
            doc.SelectedObject = step;
            SelectTab(w, "Оснащение");
            ListBoxItem? item = null;
            Assert.True(WpfApp.PumpUntil(() => (item = Descendants(w).OfType<ListBoxItem>().FirstOrDefault(i => i.IsVisible && i.DataContext is ToolingCardViewModel)) is not null,
                TimeSpan.FromSeconds(3)), "нет карточки оснащения в списке");
            DoubleClick(item!);
            AssertCardOpen(w, doc, stepTool);

            // «Карточка» перехода: заголовок раздела «Оснастка».
            doc.SelectedObject = step;
            SelectTab(w, "Карточка");
            Pump();
            var header = Descendants(w).OfType<Button>().First(b => b.IsVisible && System.Windows.Automation.AutomationProperties.GetName(b).StartsWith("Оснастка 1", StringComparison.Ordinal));
            DoubleClick(header);
            AssertCardOpen(w, doc, stepTool);

            // Таблица оснастки операции: строка.
            doc.SelectedObject = op;
            Pump();
            var grid = Find<AttributeGrid>(w);
            var name = grid.Editors.First(b => b.Text == "Патрон");
            DoubleClick(name);
            AssertCardOpen(w, doc, opTool);
        });
    }

    [Fact]
    public void Tooling_kind_is_a_drop_down_of_allowed_codes_with_titles_and_change_is_one_undo_step()
    {
        WithWindow((w, doc, _) =>
        {
            var (op, step) = Fill(doc);
            var tool = new Tooling { Kind = ToolingKind.CuttingTool, Name = "Резец" };
            var oil = new Tooling { Kind = ToolingKind.Coolant, Name = "Эмульсия" };
            doc.Execute(ResourceOps.Add(step.Tooling, tool));
            doc.Execute(ResourceOps.Add(op.Tooling, oil));

            doc.SelectedObject = tool;
            var grid = Find<AttributeGrid>(w);
            var kind = grid.Choice("tooling.kind");
            Assert.NotNull(kind);
            Assert.Null(grid.Editor("tooling.kind"));
            var items = kind!.Items.OfType<ComboBoxItem>().ToList();
            Assert.Equal(["ПР", "РИ", "ВИ", "СИ", "СП", "СЛ"], items.Select(i => i.Content as string));
            Assert.Equal("Средство измерения", items[3].ToolTip);
            Assert.Equal("РИ", (kind.SelectedItem as ComboBoxItem)?.Content);
            Assert.Equal("tooling.kind", ZiTech.App.UI.Hints.Hint.GetKey(kind));
            Assert.Equal("РИ — Режущий инструмент", AttributeGrid.ChoiceToolTip(kind));

            kind.SelectedItem = items[3];
            Assert.Equal(ToolingKind.MeasuringTool, tool.Kind);
            Assert.Equal("СИ — Средство измерения", AttributeGrid.ChoiceToolTip(grid.Choice("tooling.kind")!));
            doc.Undo();
            Assert.Equal(ToolingKind.CuttingTool, tool.Kind);

            // Таблица оснастки операции: значок вида — тот же список, у материала — ВМ и СОЖ.
            doc.SelectedObject = op;
            Pump();
            grid = Find<AttributeGrid>(w);
            var glyph = grid.Choice("tooling.kind")!;
            var codes = glyph.Items.OfType<ComboBoxItem>().ToList();
            Assert.Equal(["ВМ", "СОЖ"], codes.Select(i => i.Content as string));
            Assert.Equal("СОЖ — Смазочно-охлаждающая жидкость", AttributeGrid.ChoiceToolTip(glyph));
            glyph.SelectedItem = codes[0];
            Assert.Equal(ToolingKind.Material, oil.Kind);
            doc.Undo();
            Assert.Equal(ToolingKind.Coolant, oil.Kind);
        });
    }
}
