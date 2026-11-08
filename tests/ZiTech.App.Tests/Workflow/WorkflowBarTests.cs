using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.UI.Controls;
using ZiTech.App.UI.Hints;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Attributes;
using ZiTech.App.Views.Document;
using ZiTech.App.Views.Workflow;
using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Core.Workflow;
using ZiTech.Storage;

namespace ZiTech.App.Tests.Workflow;

/// <summary>
/// «Подсказочный маршрут» в окне (истории 17–19): полоса над строкой состояния, «Дальше» ведёт к полю, крестик прячет
/// полосу и это помнится между запусками, новый ТП встречает курсором в обозначении детали.
/// </summary>
[Collection(WpfCollection.Name)]
public sealed class WorkflowBarTests(WpfApp wpf) : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-workflow-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private string SettingsPath => Path.Combine(_dir, "settings.json");

    private void WithWindow(Action<MainWindow, MainViewModel, ServiceProvider> test)
    {
        Directory.CreateDirectory(_dir);
        wpf.Run(() =>
        {
            var services = new ServiceCollection();
            App.ConfigureServices(services, SettingsPath);
            var dialogs = new FakeDialogs();
            for (var i = 0; i < 8; i++) dialogs.SaveAnswers.Enqueue(SaveChoice.Discard);   // закрытие окна с правленым ТП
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
                window.UpdateLayout();
                test(window, sp.GetRequiredService<MainViewModel>(), sp);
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

    private static WorkflowBar Bar(Window w) => Descendants(w).OfType<WorkflowBar>().Single();

    private static Button ByAutomationId(DependencyObject root, string id) =>
        Descendants(root).OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == id);

    private static void Press(Button b)
    {
        CommandManager.InvalidateRequerySuggested();
        WpfApp.PumpUntil(() => b.IsEnabled, TimeSpan.FromSeconds(2));
        ((IInvokeProvider)new ButtonAutomationPeer(b).GetPattern(PatternInterface.Invoke)!).Invoke();
        WpfApp.PumpUntil(() => false, TimeSpan.FromMilliseconds(50));     // щелчок автоматизации приходит через диспетчер
    }

    private static DocumentView View(Window w) => Descendants(w).OfType<DocumentView>().Single(v => v.IsVisible);

    /// <summary>ТП, где всё готово, кроме исполнителя операции 010 Токарная.</summary>
    private static (TechProcess P, Operation Op) WithoutProfession()
    {
        var p = TechProcess.CreateNew();
        p.Info.ProductDesignation = "АБВГ.715311.001";
        p.Info.ProductName = "Вал";
        p.Info.DocumentDesignation = "АБВГ.10101.00001";
        p.Numbering.Op.Enabled = false;
        p.Source.Materials.Add(new MaterialRow { Name = "Круг", Grade = "Сталь 45", BlankSize = "Ø45×205" });
        var op = new Operation
        {
            Number = "010", Name = "Токарная",
            Equipment = { new Equipment { Name = "Токарно-винторезный станок", Model = "16К20" } },
            Children = { new Step { Number = "1", Text = new RichText("Точить поверхность") } },
        };
        p.Children.Add(op);
        return (p, op);
    }

    [Fact]
    public void Next_on_operation_without_profession_selects_it_opens_card_and_focuses_profession()
    {
        WithWindow((window, vm, _) =>
        {
            var (p, op) = WithoutProfession();
            var doc = vm.OpenProcess(p, new ZitAssets(), null, markDirty: false);
            window.UpdateLayout();
            var bar = Bar(window);
            Assert.Equal("Выберите исполнителя для 010 Токарная", bar.State!.Now);

            Press(ByAutomationId(bar, "workflow.next"));

            Assert.Same(op, doc.SelectedObject);
            var view = View(window);
            Assert.True(WpfApp.PumpUntil(() => (view.EditorTabs.SelectedItem as TabItem)?.Header as string == "Карточка", TimeSpan.FromSeconds(2)));
            var grid = Descendants(view).OfType<AttributeGrid>().Single(g => g.IsVisible);
            var profession = grid.Editor("worker.profession");
            Assert.NotNull(profession);
            Assert.True(WpfApp.PumpUntil(() => profession!.IsKeyboardFocused, TimeSpan.FromSeconds(3)), "курсор не в поле «Профессия»");
        });
    }

    [Fact]
    public void Next_on_steps_step_with_operation_without_steps_adds_step_in_one_undo_and_opens_its_text()
    {
        WithWindow((window, vm, _) =>
        {
            var (p, op) = WithoutProfession();
            op.Workers.Add(new Worker { Profession = "Токарь", ProfessionCode = "19149" });
            op.Children.Clear();
            var doc = vm.OpenProcess(p, new ZitAssets(), null, markDirty: false);
            window.UpdateLayout();
            var bar = Bar(window);
            Assert.Equal(WorkflowStepKind.Steps, bar.State!.Steps[bar.State.Current].Kind);

            Press(ByAutomationId(bar, "workflow.next"));

            var step = Assert.Single(op.Children.OfType<Step>());
            Assert.Same(step, doc.SelectedObject);
            var view = View(window);
            Assert.True(WpfApp.PumpUntil(() => (view.EditorTabs.SelectedItem as TabItem)?.Header as string == "Текст перехода", TimeSpan.FromSeconds(2)));

            doc.Undo();                                  // один шаг отмены убирает переход
            Assert.Empty(op.Children.OfType<Step>());
        });
    }

    [Fact]
    public void Bar_is_quiet_labelled_shows_eight_steps_and_follows_edits()
    {
        WithWindow((window, vm, _) =>
        {
            var bar = Bar(window);
            Assert.Equal(Visibility.Collapsed, bar.Visibility);              // «Домой» — полосы нет

            var (p, op) = WithoutProfession();
            var doc = vm.OpenProcess(p, new ZitAssets(), null, markDirty: false);
            window.UpdateLayout();
            Assert.Equal(Visibility.Visible, bar.Visibility);
            Assert.True(bar.IsVisible);

            // Над строкой состояния и под окном документа.
            var barTop = bar.TranslatePoint(new Point(0, 0), window).Y;
            var viewBottom = View(window).TranslatePoint(new Point(0, View(window).ActualHeight), window).Y;
            Assert.True(barTop >= viewBottom - 1, $"полоса {barTop} выше низа документа {viewBottom}");
            Assert.True(barTop + bar.ActualHeight < window.ActualHeight - 20, "полоса не над строкой состояния");

            // Второстепенна: фон окна, шрифт меньше основного, подпись «Подсказочный маршрут».
            Assert.Equal(((SolidColorBrush)window.FindResource("Zs.Window")).Color, ((SolidColorBrush)bar.Background).Color);
            Assert.Equal(window.FontSize - 1, TextElement.GetFontSize(bar));
            Assert.Contains(Descendants(bar).OfType<TextBlock>(), t => t.Text == "Подсказочный маршрут");
            Assert.Equal(8, bar.StepButtons.Count);
            Assert.All(bar.StepButtons.Append(bar.NextButton).Append(bar.CloseButton), b => Assert.NotNull(UiHints.Get(Hint.GetKey(b)!)));

            // Ничего не налезает: «Дальше» и крестик целиком внутри полосы и на 1440, и на узком окне (подписи шагов сокращаются).
            foreach (var width in new[] { 1440.0, 1000.0 })
            {
                window.Width = width;
                window.UpdateLayout();
                foreach (var b in new[] { bar.NextButton, bar.CloseButton })
                {
                    var right = b.TranslatePoint(new Point(b.ActualWidth, 0), bar).X;
                    Assert.True(right <= bar.ActualWidth + 0.5, $"{width}: кнопка {Hint.GetKey(b)} выходит за полосу ({right} > {bar.ActualWidth})");
                }
                var last = bar.StepButtons[^1];
                var now = bar.NextButton.TranslatePoint(new Point(0, 0), bar).X;
                Assert.True(last.TranslatePoint(new Point(last.ActualWidth, 0), bar).X < now, $"{width}: шаги налезают на «Дальше»");
            }
            window.Width = 1440;
            window.UpdateLayout();

            // Правка — пересчёт через ~200 мс.
            doc.Execute(ZiTech.Core.Ops.ResourceOps.Add(op.Workers, new Worker { Profession = "Токарь" }));
            Assert.True(WpfApp.PumpUntil(() => bar.State!.Steps[(int)WorkflowStepKind.Operation].Status == WorkflowStatus.Done, TimeSpan.FromSeconds(2)));
        });
    }

    /// <summary>«Сейчас: …» на 1440 помещается целиком — сначала сокращаются подписи шагов; на узком окне — многоточие и полный текст в подсказке.</summary>
    [Fact]
    public void Now_text_fits_at_1440_and_is_trimmed_with_tooltip_on_narrow_window()
    {
        WithWindow((window, vm, _) =>
        {
            var (p, _) = WithoutProfession();
            p.Children.Insert(0, new Operation { Number = "005", Name = "Заготовительная" });
            vm.OpenProcess(p, new ZitAssets(), null, markDirty: false);
            WpfApp.PumpUntil(() => false, TimeSpan.FromMilliseconds(400));   // пересчёт маршрута — через 200 мс
            window.UpdateLayout();
            var bar = Bar(window);
            Assert.Equal("Выберите станок для 005 Заготовительная", bar.State!.Now);
            var now = Descendants(bar).OfType<TextBlock>().Single(t => t.Inlines.OfType<System.Windows.Documents.Run>().Any(r => r.Text == "Сейчас: "));

            static double Full(TextBlock t)
            {
                var copy = new TextBlock { FontSize = t.FontSize, FontFamily = t.FontFamily, Text = string.Concat(t.Inlines.OfType<System.Windows.Documents.Run>().Select(r => r.Text)) };
                copy.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                return copy.DesiredSize.Width;
            }
            Assert.True(now.ActualWidth + 0.5 >= Full(now), $"1440: «Сейчас» обрезано ({now.ActualWidth:0.#} < {Full(now):0.#})");

            window.Width = 960;
            window.UpdateLayout();
            Assert.Equal(TextTrimming.CharacterEllipsis, now.TextTrimming);
            Assert.Equal(bar.State!.Now, now.ToolTip);
            var next = bar.NextButton.TranslatePoint(new Point(0, 0), bar).X;
            Assert.True(now.TranslatePoint(new Point(now.ActualWidth, 0), bar).X <= next, "960: «Сейчас» налезает на «Дальше»");
            window.Width = 1440;
            window.UpdateLayout();
        });
    }

    [Fact]
    public void Step_tabs_read_short_titles_and_route_opens_norm_of_the_step()
    {
        WithWindow((window, vm, sp) =>
        {
            var (p, op) = WithoutProfession();
            var step = (Step)op.Children[0];
            var doc = vm.OpenProcess(p, new ZitAssets(), null, markDirty: false);
            doc.SelectedObject = step;
            window.UpdateLayout();
            var view = View(window);
            List<string> headers = [];
            Assert.True(WpfApp.PumpUntil(() => (headers = view.EditorTabs.Items.OfType<TabItem>().Select(t => t.Header as string ?? "").ToList()).Contains("Режимы"),
                TimeSpan.FromSeconds(2)));
            Assert.Contains("Нормирование", headers);
            Assert.Contains("Эскизы", headers);
            Assert.DoesNotContain("Трудовое нормирование", headers);
            Assert.DoesNotContain("Эскизы операции", headers);

            var navigator = new WorkflowNavigator(sp.GetServices<IEditorTabProvider>().ToList(), () => window);
            navigator.Navigate(doc, new WorkflowTarget(step.Id, WorkflowGuide.NormTab, null));
            Assert.True(WpfApp.PumpUntil(() => (view.EditorTabs.SelectedItem as TabItem)?.Header as string == "Нормирование", TimeSpan.FromSeconds(2)),
                "маршрут не открыл «Нормирование»");
        });
    }

    [Fact]
    public void Close_button_hides_the_bar_and_it_stays_hidden_after_restart()
    {
        WithWindow((window, vm, sp) =>
        {
            vm.OpenProcess(WithoutProfession().P, new ZitAssets(), null, markDirty: false);
            window.UpdateLayout();
            var bar = Bar(window);
            Assert.True(bar.IsVisible);
            Press(bar.CloseButton);
            Assert.Equal(Visibility.Collapsed, bar.Visibility);
            Assert.False(vm.ShowWorkflowGuide);

            // Тумблер «Сервис → Вид» возвращает полосу.
            sp.GetRequiredService<RibbonRegistry>().Find("view.workflowGuide")!.Command.Execute(null);
            Assert.Equal(Visibility.Visible, bar.Visibility);
            Press(bar.CloseButton);
        });
        Assert.False(AppSettings.Load(SettingsPath).ShowWorkflowGuide);

        WithWindow((window, vm, _) =>
        {
            vm.OpenProcess(WithoutProfession().P, new ZitAssets(), null, markDirty: false);
            window.UpdateLayout();
            Assert.Equal(Visibility.Collapsed, Bar(window).Visibility);
        });
    }

    [Fact]
    public void New_process_invites_to_start_with_the_part_and_focuses_its_designation()
    {
        WithWindow((window, vm, _) =>
        {
            vm.NewDocument();
            window.UpdateLayout();
            var view = View(window);
            AttributeGrid? grid = null;
            Assert.True(WpfApp.PumpUntil(() => (grid = Descendants(view).OfType<AttributeGrid>().FirstOrDefault(g => g.IsVisible)) is not null, TimeSpan.FromSeconds(2)));
            Assert.Equal("Начните с детали", grid!.Groups[0].Title);

            var designation = grid.Editor("process.productDesignation")!;
            Assert.True(WpfApp.PumpUntil(() => designation.IsKeyboardFocused, TimeSpan.FromSeconds(3)), "курсор не в обозначении");
            foreach (var key in new[] { "process.productDesignation", "process.productName", "material.grade" })
                Assert.True(Required.GetIsMissing(grid.Editor(key)!), key + " не помечено «обязательно»");
            ByAutomationId(view, "process.start.kompas");
            ByAutomationId(view, "process.start.file");
            Assert.Equal("Введите обозначение детали", Bar(window).State!.Now);
        });
    }

    [Fact]
    public void Material_typed_in_new_process_lands_in_source_data_in_one_undo_step()
    {
        WithWindow((window, vm, _) =>
        {
            var doc = vm.NewDocument();
            window.UpdateLayout();
            var view = View(window);
            AttributeGrid? grid = null;
            Assert.True(WpfApp.PumpUntil(() => (grid = Descendants(view).OfType<AttributeGrid>().FirstOrDefault(g => g.IsVisible)) is not null, TimeSpan.FromSeconds(2)));
            var row = grid!.Groups[0].Rows.Single(r => r.Key == "material.grade");
            row.Set!("Сталь 45");
            Assert.Equal("Сталь 45", Assert.Single(doc.Process.Source.Materials).Grade);
            doc.Undo();
            Assert.Empty(doc.Process.Source.Materials);
        });
    }
}
