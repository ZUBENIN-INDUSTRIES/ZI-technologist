using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.App.UI.Effects;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Document;
using ZiTech.App.Views.Navigator;
using ZiTech.Core.Model;
using Button = System.Windows.Controls.Button;
using MenuItem = System.Windows.Controls.MenuItem;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ZiTech.App.Tests;

/// <summary>
/// Иконки главного окна с открытым ТП (лента с контекстной вкладкой, дерево и его меню, вкладки редактора,
/// нижняя панель, строка состояния) различимы на своём фоне в обеих темах: контраст не ниже 3:1 (WCAG 1.4.11).
/// </summary>
[Collection(WpfCollection.Name)]
public sealed class IconContrastTests(WpfApp wpf) : IDisposable
{
    private const double MinContrast = 3.0;
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-icons-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        wpf.Run(() => Theme.Apply(Application.Current, UiTheme.Dark));
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private sealed class QuietDialogs : IDialogService
    {
        public SaveChoice AskSave(string documentTitle) => SaveChoice.Discard;
        public bool Confirm(string text, string title = "") => true;
        public void Info(string text, string title = "") { }
        public void Error(string text, string title = "") { }
        public string? OpenFile(string filter, string? initialFolder = null) => null;
        public string? SaveFile(string filter, string defaultName, string? initialFolder = null) => null;
    }

    [Theory]
    [InlineData(UiTheme.Dark)]
    [InlineData(UiTheme.Light)]
    public void Every_icon_of_main_window_with_open_process_has_contrast_3_to_1(UiTheme theme)
    {
        Directory.CreateDirectory(_dir);
        // Тема — из настроек, как при запуске: окно строится сразу в ней (без перекраски, которая прячет ошибку).
        File.WriteAllText(Path.Combine(_dir, "settings.json"), $"{{ \"UiTheme\": \"{(theme == UiTheme.Light ? "light" : "dark")}\" }}");
        wpf.Run(() =>
        {
            Theme.Apply(Application.Current, theme);
            var services = new ServiceCollection();
            App.ConfigureServices(services, Path.Combine(_dir, "settings.json"));
            services.AddSingleton<IDialogService, QuietDialogs>();
            using var sp = services.BuildServiceProvider();
            var window = sp.GetRequiredService<MainWindow>();
            window.Left = -20000;
            window.ShowActivated = false;
            window.Show();
            var menus = new List<ContextMenu>();
            try
            {
                Assert.Equal(theme, Theme.Current);
                var vm = sp.GetRequiredService<MainViewModel>();
                vm.BottomPanelVisible = true;
                var doc = vm.NewDocument();
                window.UpdateLayout();
                WpfApp.PumpUntil(() => Descendants(window).OfType<DocumentView>().Any(), TimeSpan.FromSeconds(5));

                var step = new Step { Number = "1" };
                var machine = new Equipment { Name = "Станок", Model = "16К20" };
                var op = new Operation { Number = "005", Name = "Токарная", Children = { step }, Equipment = { machine } };
                doc.Execute(ZiTech.Core.Ops.ResourceOps.Add(doc.Process.Children, (ProcessNode)op));
                doc.SelectedObject = op;
                WpfApp.PumpUntil(() => Navigator(window).Items().Any(i => ReferenceEquals(i.Target, machine)), TimeSpan.FromSeconds(5));
                foreach (var item in Navigator(window).Items()) item.IsExpanded = true;
                window.UpdateLayout();

                var bad = new List<string>();
                void Check(string where)
                {
                    WpfApp.PumpUntil(() => false, TimeSpan.FromMilliseconds(200));
                    var roots = PresentationSource.CurrentSources.OfType<HwndSource>().Select(s => s.RootVisual)
                        .Where(r => ReferenceEquals(r, window) || r is not Window).OfType<DependencyObject>();
                    var icons = roots.SelectMany(Descendants).OfType<IconElement>()
                        .Where(i => i.IsVisible && i.IsEnabled && i.ActualWidth > 0).Distinct().ToList();
                    Assert.True(icons.Count > 20, $"{where}: нашлось {icons.Count} иконок");
                    foreach (var icon in icons)
                    {
                        // Глиф рисует вложенный TextBlock: его цвет обязан совпадать с цветом иконки.
                        var glyph = Descendants(icon).OfType<TextBlock>().FirstOrDefault();
                        if (glyph is not null && (glyph.Foreground as SolidColorBrush)?.Color != (icon.Foreground as SolidColorBrush)?.Color)
                            bad.Add($"{Theme.Current}, {where}: {Describe(icon)}: глиф {glyph.Foreground}, а цвет иконки {icon.Foreground}");
                        var fg = Foreground(icon);
                        if (fg.A == 0) continue;   // глиф, скрытый до наведения (стрелки полосы прокрутки WPF-UI)
                        var bg = BackgroundUnder(icon);
                        var ratio = Contrast(Over(fg, bg), bg);
                        if (ratio < MinContrast) bad.Add($"{Theme.Current}, {where}: {Describe(icon)}: {fg} на {bg} = {ratio:0.00}");
                    }
                }

                // Лента: обычная вкладка с меню «▾», затем контекстная вкладка выбранной операции.
                window.Ribbon.Select(RibbonTabs.Service);
                window.UpdateLayout();
                var arrow = Descendants(window).OfType<Button>().First(b => ZiTech.App.UI.Hints.Hint.GetKey(b) == "ribbon.more" && b.IsVisible);
                arrow.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Check("меню ленты");
                foreach (var m in PresentationSource.CurrentSources.OfType<HwndSource>().Select(s => s.RootVisual)
                             .SelectMany(r => r is null ? [] : Descendants(r)).OfType<ContextMenu>().ToList())
                    m.IsOpen = false;

                window.Ribbon.Select("Операция");
                window.UpdateLayout();
                var tree = Descendants(window).OfType<TreeView>().First();
                typeof(ProcessNavigator).GetMethod("OnContextMenuOpening", BindingFlags.NonPublic | BindingFlags.Instance, [typeof(object), typeof(ContextMenuEventArgs)])!
                    .Invoke(Navigator(window), [tree, null]);
                tree.ContextMenu!.PlacementTarget = tree;
                tree.ContextMenu.IsOpen = true;
                menus.Add(tree.ContextMenu);
                Check("контекстная вкладка и меню дерева");

                // Смена темы на ходу: открытое окно и меню перекрашиваются.
                Theme.Apply(Application.Current, theme == UiTheme.Dark ? UiTheme.Light : UiTheme.Dark);
                window.UpdateLayout();
                Check("после смены темы");

                Assert.True(bad.Count == 0, $"иконки с контрастом < {MinContrast}:1 —\n" + string.Join("\n", bad.Distinct()));
            }
            finally
            {
                foreach (var m in menus) m.IsOpen = false;
                window.Close();
            }
        });
    }

    private static ProcessNavigator Navigator(Window w) => Descendants(w).OfType<ProcessNavigator>().Single();

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        yield return root;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var d in Descendants(VisualTreeHelper.GetChild(root, i))) yield return d;
    }

    /// <summary>Итоговый цвет глифа: кисть иконки с учётом прозрачности её и предков.</summary>
    private static Color Foreground(IconElement icon)
    {
        // Рисует глиф вложенный TextBlock — его кисть и есть то, что видно на экране.
        var glyph = Descendants(icon).OfType<TextBlock>().FirstOrDefault();
        var brush = glyph?.Foreground ?? icon.Foreground;
        var c = (brush as SolidColorBrush)?.Color ?? Colors.Black;
        var opacity = (brush?.Opacity ?? 1) * c.A / 255.0;
        for (DependencyObject? d = icon; d is not null; d = Parent(d))
            if (d is UIElement u) opacity *= u.Opacity;
        return Color.FromArgb((byte)Math.Round(opacity * 255), c.R, c.G, c.B);
    }

    /// <summary>Фон под иконкой: полупрозрачные подложки предков, сложенные до первой непрозрачной.</summary>
    private static Color BackgroundUnder(IconElement icon)
    {
        var layers = new List<Color>();
        for (var d = Parent(icon); d is not null; d = Parent(d))
        {
            var brush = d switch
            {
                Border b => b.Background,
                Panel p => p.Background,
                Window w => w.Background,
                _ => null,
            };
            if (brush is not SolidColorBrush s) continue;
            var c = s.Color;
            c.A = (byte)Math.Round(c.A * s.Opacity);
            if (c.A == 0) continue;
            layers.Add(c);
            if (c.A == 255) break;
        }
        var result = (Theme.Brush("Zs.Window") as SolidColorBrush)!.Color;
        for (var i = layers.Count - 1; i >= 0; i--) result = Over(layers[i], result);
        return result;
    }

    /// <summary>Визуальный родитель; у корня всплывающего меню — логический (сам ContextMenu → его владелец).</summary>
    private static DependencyObject? Parent(DependencyObject d) =>
        (d is Visual ? VisualTreeHelper.GetParent(d) : null) ?? LogicalTreeHelper.GetParent(d);

    private static Color Over(Color top, Color under)
    {
        var a = top.A / 255.0;
        byte M(byte t, byte u) => (byte)Math.Round(t * a + u * (1 - a));
        return Color.FromRgb(M(top.R, under.R), M(top.G, under.G), M(top.B, under.B));
    }

    private static double Contrast(Color a, Color b)
    {
        double L(Color c)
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

    private static string Describe(IconElement icon)
    {
        var path = new List<string>();
        for (var d = Parent(icon); d is not null && path.Count < 6; d = Parent(d))
        {
            var id = System.Windows.Automation.AutomationProperties.GetAutomationId(d);
            var hint = d is FrameworkElement fe ? ZiTech.App.UI.Hints.Hint.GetKey(fe) : null;
            var name = d switch
            {
                MenuItem m => $"MenuItem «{m.Header}»",
                _ when !string.IsNullOrEmpty(hint) => $"{d.GetType().Name}[{hint}]",
                _ when !string.IsNullOrEmpty(id) => $"{d.GetType().Name}#{id}",
                _ => null,
            };
            if (name is not null) path.Add(name);
        }
        var symbol = (icon as SymbolIcon)?.Symbol.ToString() ?? icon.GetType().Name;
        return symbol + (path.Count > 0 ? " в " + string.Join(" ← ", path.Take(2)) : "");
    }
}
