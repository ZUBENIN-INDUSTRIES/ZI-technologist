using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using ZiTech.App.UI.Autocomplete;
using ZiTech.App.UI.Controls;
using ZiTech.App.UI.Effects;
using ZiTech.App.UI.Hints;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Calc;
using ZiTech.Catalogs;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Tests.Controls;

/// <summary>
/// Общие контролы темы (таск 01): явные поля ввода и «обязательно», вкладки-«пилюли» в одну строку с «Ещё ▾»,
/// радиус «таблетки», прокрутка списка подсказок мышью, заголовки по размеру шрифта, таблица нормирования в теме.
/// </summary>
[Collection(WpfCollection.Name)]
public sealed class ControlsTests(WpfApp wpf) : IDisposable
{
    public void Dispose() => wpf.Run(() =>
    {
        Theme.Apply(Application.Current, UiTheme.Dark);
        Theme.ApplyFontSize(Application.Current, Theme.FontSize);
    });

    private static readonly UiTheme[] Themes = [UiTheme.Dark, UiTheme.Light];

    private static Window Host(UIElement content, double width = 600, double height = 400)
    {
        var w = new Window { Content = content, Width = width, Height = height, Left = -20000, Top = 0, ShowActivated = false };
        w.Show();
        w.UpdateLayout();
        return w;
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        yield return root;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var d in Descendants(VisualTreeHelper.GetChild(root, i))) yield return d;
    }

    private static Color Zs(string key) => ((SolidColorBrush)Application.Current.Resources["Zs." + key]).Color;
    private static Color? ColorOf(Brush? b) => (b as SolidColorBrush)?.Color;

    private static double Contrast(Color a, Color b)
    {
        static double L(Color c)
        {
            static double Ch(byte v)
            {
                var s = v / 255.0;
                return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
            }
            return 0.2126 * Ch(c.R) + 0.7152 * Ch(c.G) + 0.0722 * Ch(c.B);
        }
        var (l1, l2) = (L(a), L(b));
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }

    // ── Поля ввода ──

    [Fact]
    public void Input_is_the_window_color_and_field_text_reads_at_4_5_to_1_in_both_themes()
    {
        // Спецификация, история 3: тёмная — поле #131314 на панели #1E1F20, светлая — #EEF0F3 на #FFFFFF.
        Assert.Equal((Color)ColorConverter.ConvertFromString("#131314"), Palette.Dark.Input);
        Assert.Equal((Color)ColorConverter.ConvertFromString("#EEF0F3"), Palette.Light.Input);
        foreach (var p in new[] { Palette.Dark, Palette.Light })
        {
            Assert.Equal(p.Window, p.Input);
            Assert.NotEqual(p.Panel, p.Input);
            // Текст, подсказка-заглушка (Muted) и пометка «обязательно» (Warning) на фоне поля
            foreach (var (name, c) in new[] { ("Text", p.Text), ("Muted", p.Muted), ("Warning", p.Warning) })
                Assert.True(Contrast(c, p.Input) >= 4.5, $"{name} на поле: {Contrast(c, p.Input):0.00}");
        }
    }

    [Fact]
    public void Text_box_wpfui_text_box_combo_box_and_ZsInput_take_input_fill_border_and_accent_focus_in_both_themes()
    {
        wpf.Run(() =>
        {
            foreach (var theme in Themes)
            {
                Theme.Apply(Application.Current, theme);
                var plain = new TextBox { Text = "16К20" };
                var ui = new Wpf.Ui.Controls.TextBox { PlaceholderText = "Поиск" };
                var combo = new ComboBox { ItemsSource = new[] { "Токарь", "Фрезеровщик" }, SelectedIndex = 0 };
                var keyed = new TextBox { Style = (Style)Application.Current.FindResource("ZsInput") };
                var panel = new StackPanel { Children = { plain, ui, combo, keyed } };
                panel.SetResourceReference(Panel.BackgroundProperty, "Zs.Panel");
                var window = Host(panel);
                try
                {
                    foreach (var c in new Control[] { plain, ui, combo, keyed })
                    {
                        var what = $"{theme} {c.GetType().FullName}";
                        Assert.True(ColorOf(c.Background) == Zs("Input"), $"{what}: фон {c.Background}");
                        Assert.True(ColorOf(c.BorderBrush) == Zs("Border"), $"{what}: рамка {c.BorderBrush}");
                        // Видимая подложка шаблона — тоже цвет поля, а не полупрозрачная заливка WPF-UI
                        var frame = Descendants(c).OfType<Border>().First(b => b.Background is not null);
                        Assert.True(ColorOf(frame.Background) == Zs("Input"), $"{what}: подложка {frame.Background}");
                        Assert.True(c.ActualHeight >= 32, $"{what}: высота {c.ActualHeight}");
                    }

                    window.Activate();
                    foreach (var c in new Control[] { plain, ui, combo, keyed })
                    {
                        c.Focus();
                        window.UpdateLayout();
                        Assert.True(c.IsKeyboardFocusWithin, $"{theme} {c.GetType().Name}: нет фокуса");
                        Assert.True(ColorOf(c.BorderBrush) == Zs("Accent"), $"{theme} {c.GetType().FullName}: рамка в фокусе {c.BorderBrush}");
                    }
                }
                finally { window.Close(); }
            }
        });
    }

    [Fact]
    public void Empty_required_field_shows_warning_border_and_mark_inside_without_moving_layout()
    {
        wpf.Run(() =>
        {
            var plain = new TextBox { Width = 260 };
            var required = new TextBox { Width = 260 };
            Required.SetIsRequired(required, true);
            var window = Host(new StackPanel { Children = { plain, required } });
            try
            {
                Assert.True(Required.GetIsMissing(required));
                Assert.False(Required.GetIsMissing(plain));
                Assert.Equal(Zs("Warning"), ColorOf(required.BorderBrush));
                var mark = Descendants(required).OfType<TextBlock>().Single(t => t.Text == "обязательно");
                Assert.True(mark.IsVisible, "пометка «обязательно» не видна");
                Assert.Equal(Zs("Warning"), ColorOf(mark.Foreground));
                Assert.True(mark.FontSize < required.FontSize, $"пометка {mark.FontSize}, поле {required.FontSize}");
                // Пометка — внутри поля справа; поле того же размера, что и обычное
                var right = mark.TranslatePoint(new Point(mark.ActualWidth, 0), required).X;
                Assert.InRange(right, required.ActualWidth / 2, required.ActualWidth - 1);
                var size = new Size(plain.ActualWidth, plain.ActualHeight);
                Assert.Equal(size, new Size(required.ActualWidth, required.ActualHeight));

                required.Text = "Токарь";
                window.UpdateLayout();
                Assert.False(Required.GetIsMissing(required));
                Assert.False(mark.IsVisible);
                Assert.Equal(Zs("Border"), ColorOf(required.BorderBrush));
                Assert.Equal(size, new Size(required.ActualWidth, required.ActualHeight));

                required.Text = "  ";
                window.UpdateLayout();
                Assert.True(Required.GetIsMissing(required));
                Required.SetIsRequired(required, false);
                Assert.False(Required.GetIsMissing(required));
            }
            finally { window.Close(); }

            // ui:TextBox с длинной заглушкой: пометка — своей колонкой справа, заглушка обрезается до неё, не наезжает
            var search = new Wpf.Ui.Controls.TextBox { Width = 260, PlaceholderText = "Обозначение изделия по основной надписи чертежа детали" };
            Required.SetIsRequired(search, true);
            var host = Host(new StackPanel { Children = { search } });
            try
            {
                var mark = Descendants(search).OfType<TextBlock>().Single(t => t.Text == "обязательно");
                var hint = Descendants(search).OfType<TextBlock>().Single(t => t.Text == search.PlaceholderText);
                Assert.True(mark.IsVisible && hint.IsVisible, "пометка или заглушка не видна");
                var markLeft = mark.TranslatePoint(new Point(), search).X;
                var hintRight = hint.TranslatePoint(new Point(hint.RenderSize.Width, 0), search).X;
                Assert.True(hintRight <= markLeft + 0.5, $"заглушка до {hintRight:0.0}, пометка с {markLeft:0.0}");
                Assert.True(mark.TranslatePoint(new Point(mark.ActualWidth, 0), search).X <= search.ActualWidth, "пометка за краем поля");
            }
            finally { host.Close(); }
        });
    }

    // ── Вкладки-«пилюли» ──

    /// <summary>Допуск на округление раскладки до пикселя экрана (при масштабе 125 % пиксель — 0,8 DIP).</summary>
    private const double Px = 1.0;

    private static bool Shown(FrameworkElement e) =>
        e.IsVisible && e.Opacity > 0 && LayoutInformation.GetLayoutSlot(e).Width > 0;

    [Fact]
    public void Panel_tabs_keep_one_row_put_the_rest_into_more_menu_and_never_reorder()
    {
        wpf.Run(() =>
        {
            var tabs = new TabControl { Style = (Style)Application.Current.FindResource("ZsPanelTabs") };
            for (var i = 1; i <= 10; i++) tabs.Items.Add(new TabItem { Header = $"Вкладка {i}", Content = new TextBlock { Text = $"Содержимое {i}" } });
            var items = tabs.Items.Cast<TabItem>().ToList();
            tabs.SelectedIndex = 0;
            var window = Host(tabs, width: 560);
            try
            {
                var bar = Descendants(tabs).OfType<Border>().First(b => b.Style == Application.Current.FindResource("ZsSegmentBar"));
                ButtonBase More() => Descendants(tabs).OfType<ButtonBase>().Single(b => Hint.GetKey(b) == "tabs.more");

                List<TabItem> Row()
                {
                    var shown = items.Where(Shown).ToList();
                    Assert.True(shown.Count is > 0 and < 10, $"видно {shown.Count} вкладок из 10");
                    Assert.Equal(items.Take(shown.Count), shown);   // видимые — начало списка, в прежнем порядке
                    var tops = shown.Select(t => Math.Round(t.TranslatePoint(new Point(), bar).Y)).Distinct().ToList();
                    Assert.Single(tops);                             // одна строка
                    var xs = shown.Select(t => t.TranslatePoint(new Point(), bar).X).ToList();
                    Assert.Equal(xs.OrderBy(x => x), xs);
                    var more = More();
                    Assert.True(Shown(more), "нет кнопки «Ещё»");
                    var moreAt = more.TranslatePoint(new Point(), bar);
                    Assert.True(moreAt.X >= xs[^1] + shown[^1].ActualWidth, "«Ещё» не в конце строки");
                    Assert.Equal(tops[0], Math.Round(moreAt.Y));
                    Assert.True(bar.ActualHeight < 2 * shown[0].ActualHeight, $"высота полосы {bar.ActualHeight}");
                    // Всё — внутри рамки с зазором ≥3px
                    var inset = bar.BorderThickness.Left + 3;
                    foreach (var e in shown.Cast<FrameworkElement>().Append(more))
                    {
                        var r = new Rect(e.TranslatePoint(new Point(), bar), e.RenderSize);
                        Assert.True(r.Left >= inset - Px && r.Top >= inset - Px && r.Right <= bar.ActualWidth - inset + Px
                                    && r.Bottom <= bar.ActualHeight - inset + Px, $"{e}: {r} в полосе {bar.RenderSize}");
                    }
                    return shown;
                }

                var first = Row();
                // Выбор видимой вкладки ничего не переставляет
                items[1].IsSelected = true;
                window.UpdateLayout();
                Assert.Equal(first, Row());

                // «Ещё ▾» — меню с остальными вкладками; выбор из меню не меняет порядок
                More().RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                var menu = More().ContextMenu;
                Assert.NotNull(menu);
                Assert.True(menu.IsOpen);
                var entries = menu.Items.OfType<MenuItem>().ToList();
                Assert.Equal(items.Skip(first.Count).Select(t => t.Header), entries.Select(m => m.Header));
                entries[^1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                menu.IsOpen = false;
                window.UpdateLayout();
                Assert.Same(items[9], tabs.SelectedItem);
                Assert.Equal(items, tabs.Items.Cast<TabItem>());
                var after = Row();
                Assert.True(after.Count >= first.Count - 1, $"было {first.Count}, стало {after.Count}");

                // Широкое окно — все вкладки в строке, «Ещё» не нужна
                window.Width = 2400;
                window.UpdateLayout();
                Assert.All(items, t => Assert.True(Shown(t), $"{t.Header} не видна"));
                Assert.False(Shown(More()), "«Ещё» при свободном месте");
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void Selected_pill_keeps_3px_from_frame_and_outer_radius_is_tab_radius_plus_4_in_both_themes()
    {
        wpf.Run(() =>
        {
            foreach (var theme in Themes)
            {
                Theme.Apply(Application.Current, theme);
                var tabs = new TabControl { Style = (Style)Application.Current.FindResource("ZsPanelTabs") };
                foreach (var h in new[] { "Карточка", "Текст перехода", "Оснащение" }) tabs.Items.Add(new TabItem { Header = h, Content = new Grid() });
                tabs.SelectedIndex = 2;
                var window = Host(tabs, width: 900);
                try
                {
                    var bar = Descendants(tabs).OfType<Border>().First(b => b.Style == Application.Current.FindResource("ZsSegmentBar"));
                    var selected = (TabItem)tabs.SelectedItem;
                    var surface = Descendants(selected).OfType<Border>().First();
                    Assert.True(ColorOf(surface.Background) is { A: > 0 }, $"{theme}: выделенная вкладка без подложки");
                    Assert.Equal(surface.ActualHeight / 2, surface.CornerRadius.TopLeft, 0.5);
                    Assert.Equal(surface.CornerRadius.TopLeft + 3 + bar.BorderThickness.Top, bar.CornerRadius.TopLeft, 1.0);
                    var r = new Rect(surface.TranslatePoint(new Point(), bar), surface.RenderSize);
                    var inset = bar.BorderThickness.Left + 3;
                    Assert.True(r.Left >= inset - Px && r.Top >= inset - Px && r.Right <= bar.ActualWidth - inset + Px
                                && r.Bottom <= bar.ActualHeight - inset + Px, $"{theme}: {r} в {bar.RenderSize}");
                }
                finally { window.Close(); }
            }
        });
    }

    [Fact]
    public void Pill_radius_is_half_of_the_smaller_side_after_any_resize()
    {
        wpf.Run(() =>
        {
            var b = new Border { Width = 20, Height = 40, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            Pill.SetIsPill(b, true);
            var window = Host(new Grid { Children = { b } });
            try
            {
                // Допуск — округление раскладки до пикселя экрана (масштаб 125 % и т. п.)
                Assert.Equal(10, b.CornerRadius.TopLeft, 0.5);   // узкая — не эллипс
                b.Width = 100;                                   // меняется только ширина
                window.UpdateLayout();
                Assert.Equal(20, b.CornerRadius.TopLeft, 0.5);
                b.Height = 30;
                window.UpdateLayout();
                Assert.Equal(15, b.CornerRadius.TopLeft, 0.5);
            }
            finally { window.Close(); }
        });
    }

    // ── Список подсказок ──

    [Fact]
    public void Suggestion_list_scroll_thumb_takes_the_mouse_and_list_stays_open()
    {
        wpf.Run(() =>
        {
            var box = new TextBox { Width = 300 };
            var window = Host(new StackPanel { Children = { box } });
            var list = new SuggestionList(box);
            try
            {
                list.Show(Enumerable.Range(1, 40).Select(i => new Suggestion($"Токарь {i}", null, null, SuggestionSource.Standard, null)).ToList(), 300);
                Assert.True(WpfApp.PumpUntil(() => Thumbs().Any(), TimeSpan.FromSeconds(3)), "нет ползунка в списке");
                var thumb = Thumbs().First();

                var down = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                { RoutedEvent = Mouse.PreviewMouseDownEvent, Source = thumb };
                thumb.RaiseEvent(down);
                Assert.False(down.Handled, "нажатие на ползунок перехвачено списком");
                thumb.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                { RoutedEvent = Mouse.MouseDownEvent, Source = thumb });
                Assert.True(thumb.IsDragging, "ползунок не начал перетаскивание");
                Assert.True(list.IsOpen);
                thumb.CancelDrag();

                // Нажатие на строку по-прежнему не отнимает фокус у поля
                var row = Descendants(PopupRoot()).OfType<Border>().First(b => b.Cursor == Cursors.Hand);
                var rowDown = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                { RoutedEvent = Mouse.PreviewMouseDownEvent, Source = row };
                row.RaiseEvent(rowDown);
                Assert.True(rowDown.Handled);
            }
            finally
            {
                list.Close();
                window.Close();
            }

            static Visual PopupRoot() => PresentationSource.CurrentSources.OfType<HwndSource>().Select(s => s.RootVisual)
                .First(r => r is not Window && r is not null && Descendants(r).OfType<ScrollViewer>().Any())!;
            static IEnumerable<Thumb> Thumbs() => PresentationSource.CurrentSources.OfType<HwndSource>()
                .Select(s => s.RootVisual).Where(r => r is not null and not Window).SelectMany(r => Descendants(r!))
                .OfType<Thumb>().Where(t => VisualTreeHelper.GetParent(t) is Track { Orientation: Orientation.Vertical } && t.IsVisible);
        });
    }

    // ── Шрифт заголовков ──

    [Fact]
    public void Heading_and_title_sizes_follow_the_font_size_setting_and_headings_have_no_fixed_14()
    {
        wpf.Run(() =>
        {
            var r = Application.Current.Resources;
            Theme.ApplyFontSize(Application.Current, 16);
            Assert.Equal(17.0, r["ZsHeadingFontSize"]);
            Assert.Equal(19.0, r["ZsTitleFontSize"]);
            Theme.ApplyFontSize(Application.Current, 13);
            Assert.Equal(14.0, r["ZsHeadingFontSize"]);
            Assert.Equal(16.0, r["ZsTitleFontSize"]);
        });

        // Заголовки и текст — не числом 14 (иконки — размер значка, не текста)
        var fixed14 = new Regex(@"<(?!ui:SymbolIcon|ui:FontIcon)[\w:]+[^>]*\sFontSize=""14""", RegexOptions.Singleline);
        var bad = Directory.EnumerateFiles(Path.Combine(RepoRoot(), "src", "ZiTech.App"), "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar))
            .SelectMany(f => fixed14.Matches(File.ReadAllText(f)).Select(m => $"{Path.GetFileName(f)}: {m.Value[..Math.Min(80, m.Value.Length)]}"))
            .ToList();
        Assert.True(bad.Count == 0, "FontSize=\"14\" у текста:\n" + string.Join("\n", bad));
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ZiTech.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Не найден корень репозитория (ZiTech.sln).");
    }

    // ── Таблица «Трудовое нормирование» ──

    [Fact]
    public void Norm_grid_paints_background_text_lines_and_selection_from_theme_in_both_themes()
    {
        using var doc = new DocumentViewModel(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
        var op = new Operation { Number = "010", Name = "Токарная" };
        doc.Execute(ProcessOps.AddOperation(op));
        doc.Execute(ProcessOps.AddStep(op.Id, new Step { Number = "1" }));
        wpf.Run(() =>
        {
            using var vm = new NormViewModel(doc, doc.Process);
            var view = new NormView { DataContext = vm };
            var window = Host(view, 1000, 500);
            try
            {
                var grid = Descendants(view).OfType<DataGrid>().Single();
                foreach (var theme in Themes)
                {
                    Theme.Apply(Application.Current, theme);
                    grid.SelectedCells.Clear();
                    grid.SelectedCells.Add(new DataGridCellInfo(grid.Items[0], grid.Columns[1]));
                    window.UpdateLayout();
                    Assert.Equal(Zs("Panel"), ColorOf(grid.Background));
                    Assert.Equal(Zs("Border"), ColorOf(grid.HorizontalGridLinesBrush));
                    var rows = Descendants(grid).OfType<DataGridRow>().ToList();
                    Assert.NotEmpty(rows);
                    foreach (var row in rows)
                    {
                        Assert.True(ColorOf(row.Background) is not { } bg || bg.A == 0 || bg == Zs("Panel"), $"{theme}: фон строки {row.Background}");
                        Assert.Equal(Zs("Text"), ColorOf(row.Foreground));
                    }
                    var cell = Descendants(grid).OfType<DataGridCell>().Single(c => c.IsSelected);
                    Assert.Equal(Zs("Selection"), ColorOf(cell.Background));
                    Assert.Equal(Zs("Text"), ColorOf(cell.Foreground));
                }
            }
            finally { window.Close(); }
        });
    }

    // ── Таблица материалов «Исходные данные» ──

    [Fact]
    public void Material_cell_editor_keeps_the_row_height()
    {
        using var doc = new DocumentViewModel(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
        wpf.Run(() =>
        {
            using var vm = new ZiTech.App.Views.SourceData.SourceDataViewModel(doc, null, null);
            vm.AddMaterial();
            var view = new ZiTech.App.Views.SourceData.SourceDataView { DataContext = vm };
            var window = Host(view, 1400, 600);
            try
            {
                var grid = Descendants(view).OfType<DataGrid>().First(g => g.Items.Count == 1);
                var row = Descendants(grid).OfType<DataGridRow>().Single();
                var before = row.ActualHeight;
                var column = grid.Columns.First(c => c.Header as string == "Марка");
                grid.CurrentCell = new DataGridCellInfo(grid.Items[0], column);
                Assert.True(grid.BeginEdit());
                window.UpdateLayout();
                var box = Descendants(row).OfType<TextBox>().Single(b => Hint.GetKey(b) == "material.grade");
                Assert.Equal(0, box.MinHeight);
                Assert.True(Math.Abs(row.ActualHeight - before) < 0.5, $"строка выросла при правке: {before} → {row.ActualHeight}");
                grid.CancelEdit();
            }
            finally { window.Close(); }
        });
    }
}
