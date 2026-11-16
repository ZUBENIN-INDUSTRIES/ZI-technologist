using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.UI.Dialogs;
using ZiTech.App.UI.Effects;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Catalogs;
using ZiTech.App.Views.Settings;
using ZiTech.Catalogs;
using ZiTech.Storage;

namespace ZiTech.App.Tests;

/// <summary>Тёмная и светлая тема, размер шрифта во всех окнах (таск 01: R01.1, G02).</summary>
[Collection(WpfCollection.Name)]
public sealed class ThemeTests(WpfApp wpf) : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-theme-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        wpf.Run(() =>
        {
            Theme.Apply(Application.Current, UiTheme.Dark);
            Theme.ApplyFontSize(Application.Current, 13);
        });
        try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private static Color Hex(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    private static Color BrushColor(object? brush) => Assert.IsAssignableFrom<SolidColorBrush>(brush).Color;

    // Светлая палитра — из макета (mockup/Main.dc.html, LIGHT), тёмная — прежняя палитра Gemini.
    [Fact]
    public void Apply_light_then_dark_repaints_zs_and_wpfui_resources()
    {
        wpf.Run(() =>
        {
            var app = Application.Current;
            Theme.Apply(app, UiTheme.Light);
            Assert.Equal(UiTheme.Light, Theme.Current);
            var r = app.Resources;
            Assert.Equal(Hex("#EEF0F3"), BrushColor(r["Zs.Window"]));
            Assert.Equal(Hex("#FFFFFF"), BrushColor(r["Zs.Panel"]));
            Assert.Equal(Hex("#F3F5F8"), BrushColor(r["Zs.Raised"]));
            Assert.Equal(Hex("#D6D9DE"), BrushColor(r["Zs.Border"]));
            Assert.Equal(Hex("#1B1C1D"), BrushColor(r["Zs.Text"]));
            Assert.Equal(Hex("#3C4043"), BrushColor(r["Zs.TextSecondary"]));
            Assert.Equal(Hex("#5F6368"), BrushColor(r["Zs.Muted"]));
            Assert.Equal(Hex("#0B57D0"), BrushColor(r["Zs.Accent"]));
            Assert.Equal(Hex("#FFFFFF"), BrushColor(r["Zs.OnAccent"]));
            Assert.Equal(Hex("#D3E3FD"), BrushColor(r["Zs.Selection"]));
            Assert.Equal(Hex("#E8F0FE"), BrushColor(r["Zs.ChipBg"]));
            Assert.Equal(Hex("#188038"), BrushColor(r["Zs.Success"]));
            Assert.Equal(Hex("#9A5B00"), BrushColor(r["Zs.Warning"]));
            Assert.Equal(Hex("#C5221F"), BrushColor(r["Zs.Error"]));
            Assert.Equal(Hex("#EEF0F3"), (Color)r["ApplicationBackgroundColor"]);
            Assert.Equal(Hex("#1B1C1D"), (Color)r["TextFillColorPrimary"]);
            Assert.Equal(Hex("#1B1C1D"), BrushColor(r["TextFillColorPrimaryBrush"]));
            Assert.Equal(Hex("#0B57D0"), BrushColor(r["AccentFillColorDefaultBrush"]));
            // Поле ввода темнее панели — цвет фона окна (таск 01 этой сборки, R03)
            Assert.Equal(Hex("#EEF0F3"), BrushColor(r["Zs.Input"]));
            Assert.Equal(Hex("#EEF0F3"), BrushColor(app.FindResource("ControlFillColorInputActiveBrush")));
            Assert.Equal(Brush("Zs.Window"), BrushColor(Theme.Brush("Zs.Window")));
            // Остальные ключи WPF-UI — из его светлого словаря темы
            Assert.EndsWith("Light.xaml", r.MergedDictionaries.OfType<Wpf.Ui.Markup.ThemesDictionary>().Single().Source.OriginalString,
                StringComparison.OrdinalIgnoreCase);

            var changed = 0;
            void OnChanged(object? s, EventArgs e) => changed++;
            Theme.Changed += OnChanged;
            try { Theme.Apply(app, UiTheme.Dark); }
            finally { Theme.Changed -= OnChanged; }
            Assert.Equal(1, changed);
            Assert.Equal(UiTheme.Dark, Theme.Current);
            Assert.Equal(Hex("#131314"), BrushColor(r["Zs.Window"]));
            Assert.Equal(Hex("#1E1F20"), BrushColor(r["Zs.Panel"]));
            Assert.Equal(Hex("#E3E3E3"), BrushColor(r["Zs.Text"]));
            Assert.Equal(Hex("#A0A3A1"), BrushColor(r["Zs.Muted"]));
            Assert.Equal(Hex("#A8C7FA"), BrushColor(r["Zs.Accent"]));
            Assert.Equal(Hex("#062E6F"), BrushColor(r["Zs.OnAccent"]));
            Assert.Equal(Hex("#131314"), (Color)r["ApplicationBackgroundColor"]);
            Assert.Equal(Hex("#E3E3E3"), (Color)r["TextFillColorPrimary"]);
            Assert.EndsWith("Dark.xaml", r.MergedDictionaries.OfType<Wpf.Ui.Markup.ThemesDictionary>().Single().Source.OriginalString,
                StringComparison.OrdinalIgnoreCase);

            // Повторный вызов не наращивает цепочку неявных стилей кнопок
            var style = (Style)r[typeof(Button)];
            Theme.Apply(app, UiTheme.Dark);
            Assert.Same(style.BasedOn, ((Style)r[typeof(Button)]).BasedOn);
        });

        static Color Brush(string key) => BrushColor(Application.Current.Resources[key]);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ZiTech.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Не найден корень репозитория (ZiTech.sln).");
    }

    private static IEnumerable<string> Sources(string pattern) =>
        Directory.EnumerateFiles(Path.Combine(RepoRoot(), "src", "ZiTech.App"), pattern, SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                        && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar));

    // Т05 (R16, R17): у отдельных карточек один радиус из токена; поверхность с фоном (ZsPanel, ZsCard) — без рамки,
    // контур остаётся только у прозрачной группы ZsGroup.
    [Fact]
    public void Large_blocks_share_one_card_radius_and_filled_surfaces_have_no_border()
    {
        wpf.Run(() =>
        {
            var r = Application.Current.Resources;
            Setter Of(string style, DependencyProperty p)
            {
                for (var s = (Style?)r[style]; s is not null; s = s.BasedOn)
                    if (s.Setters.OfType<Setter>().FirstOrDefault(x => x.Property == p) is { } found) return found;
                throw new Xunit.Sdk.XunitException($"{style}: нет {p.Name}");
            }
            var card = Assert.IsType<CornerRadius>(r["Zs.RadiusCard"]);
            Assert.Equal(Theme.RadiusCard, card);
            Assert.InRange(card.TopLeft, 8, 12);
            foreach (var style in new[] { "ZsPanel", "ZsGroup", "ZsCard" })
                Assert.Equal(card, Assert.IsType<CornerRadius>(Of(style, Border.CornerRadiusProperty).Value));
            Assert.Equal(new Thickness(0), Of("ZsPanel", Border.BorderThicknessProperty).Value);
            Assert.Equal(new Thickness(0), Of("ZsCard", Border.BorderThicknessProperty).Value);
            Assert.Equal(new Thickness(1), Of("ZsGroup", Border.BorderThicknessProperty).Value);
        });
    }

    [Fact]
    public void Sources_take_colors_only_through_dynamic_resources()
    {
        var staticColor = new Regex(@"StaticResource\s+Zs\.(?!Font\b|Radius)\w+");
        var staticPalette = new Regex(@"x:Static[^}""]*Palette\.");
        var bad = new List<string>();
        foreach (var f in Sources("*.xaml"))
        {
            var text = File.ReadAllText(f);
            foreach (Match m in staticColor.Matches(text)) bad.Add($"{Path.GetFileName(f)}: {m.Value}");
            foreach (Match m in staticPalette.Matches(text)) bad.Add($"{Path.GetFileName(f)}: {m.Value}");
        }
        var paletteBrush = new Regex(@"Palette\.\w+Brush\b");
        foreach (var f in Sources("*.cs").Where(f => !f.EndsWith("Palette.cs", StringComparison.Ordinal)))
            foreach (Match m in paletteBrush.Matches(File.ReadAllText(f))) bad.Add($"{Path.GetFileName(f)}: {m.Value}");
        Assert.True(bad.Count == 0, "Цвета не через DynamicResource/Theme.Brush:\n" + string.Join("\n", bad));

        var fixedFont = new Regex(@"<ui:FluentWindow[^>]*\sFontSize=""\d+""", RegexOptions.Singleline);
        var windows = Sources("*.xaml").Where(f => fixedFont.IsMatch(File.ReadAllText(f))).Select(Path.GetFileName).ToList();
        Assert.True(windows.Count == 0, "Жёсткий FontSize у окон: " + string.Join(", ", windows));
    }

    [Fact]
    public void Switching_theme_repaints_open_main_window_ribbon_tabs_and_suggestions()
    {
        Directory.CreateDirectory(_dir);
        wpf.Run(() =>
        {
            var services = new ServiceCollection();
            App.ConfigureServices(services, Path.Combine(_dir, "settings.json"));
            using var sp = services.BuildServiceProvider();
            var window = sp.GetRequiredService<MainWindow>();
            window.Left = -20000;
            window.ShowActivated = false;
            window.Show();
            try
            {
                var vm = sp.GetRequiredService<MainViewModel>();
                vm.NewDocument();
                window.UpdateLayout();
                WpfApp.PumpUntil(() => Descendants(window).OfType<ListBoxItem>().Any(i => i.IsSelected), TimeSpan.FromSeconds(5));

                var root = (Panel)window.Content;
                Border Ribbon() => Descendants(window).OfType<ZiTech.App.UI.Ribbon.RibbonBar>().Single().Children.OfType<Border>().First();
                Border DocTab() => Descendants(Descendants(window).OfType<ListBoxItem>().First(i => i.IsSelected)).OfType<Border>().First();

                var box = new TextBox();
                var boxHost = new Window { Content = box, Width = 200, Height = 80, Left = -20000, ShowActivated = false };
                boxHost.Show();
                // Список подсказок — Popup из кода без родителя в дереве (как у автодополнения), цвета — Theme.Themed
                var list = new ListBox().Themed(Control.BackgroundProperty, "Zs.Panel").Themed(Control.ForegroundProperty, "Zs.Text");
                var popupWindow = new System.Windows.Controls.Primitives.Popup { PlacementTarget = box, Child = list };
                list.ItemsSource = new[] { "Станок" };

                Theme.Apply(Application.Current, UiTheme.Dark);
                window.UpdateLayout();
                Assert.Equal(Hex("#131314"), BrushColor(root.Background));
                Assert.Equal(Hex("#1E1F20"), BrushColor(Ribbon().Background));
                Assert.Equal(Hex("#1E1F20"), BrushColor(DocTab().Background));
                Assert.Equal(Hex("#1E1F20"), BrushColor(list.Background));

                Theme.Apply(Application.Current, UiTheme.Light);
                window.UpdateLayout();
                popupWindow.IsOpen = true;   // список подсказок открывается уже в новой теме
                Assert.True(WpfApp.PumpUntil(() => list.IsVisible, TimeSpan.FromSeconds(3)), "список подсказок не открылся");
                Assert.Equal(Hex("#EEF0F3"), BrushColor(root.Background));
                Assert.Equal(Hex("#FFFFFF"), BrushColor(Ribbon().Background));
                Assert.Equal(Hex("#FFFFFF"), BrushColor(DocTab().Background));
                Assert.Equal(Hex("#FFFFFF"), BrushColor(list.Background));
                Assert.Equal(Hex("#1B1C1D"), BrushColor(list.Foreground));
                popupWindow.IsOpen = false;

                // Открытый список перекрашивается сразу при смене темы
                popupWindow.IsOpen = true;
                Assert.True(WpfApp.PumpUntil(() => list.IsVisible, TimeSpan.FromSeconds(3)), "список подсказок не открылся");
                Theme.Apply(Application.Current, UiTheme.Dark);
                Assert.Equal(Hex("#1E1F20"), BrushColor(list.Background));
                popupWindow.IsOpen = false;
                boxHost.Close();
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void Settings_ui_theme_defaults_to_dark_round_trips_and_old_file_is_dark()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "settings.json");
        Assert.Equal("dark", AppSettings.Load(path).UiTheme);

        File.WriteAllText(path, """{ "UiFontSize": 14, "AutosaveMinutes": 5 }""");
        var old = AppSettings.Load(path);
        Assert.Equal("dark", old.UiTheme);
        Assert.Equal(14, old.UiFontSize);

        old.UiTheme = "light";
        old.Save();
        Assert.Equal("light", AppSettings.Load(path).UiTheme);
        Assert.Contains("\"UiTheme\": \"light\"", File.ReadAllText(path));
    }

    [Fact]
    public void Settings_applier_saves_theme_and_switches_it()
    {
        Directory.CreateDirectory(_dir);
        wpf.Run(() =>
        {
            var services = new ServiceCollection();
            App.ConfigureServices(services, Path.Combine(_dir, "settings.json"));
            using var sp = services.BuildServiceProvider();
            var applier = sp.GetRequiredService<SettingsApplier>();
            Assert.Equal(UiTheme.Dark, SettingsApplier.ParseTheme(applier.Settings.UiTheme));
            Assert.True(applier.Change(s => s.UiTheme = "light"));
            Assert.Equal("light", AppSettings.Load(applier.Settings.FilePath).UiTheme);
            Assert.Equal(UiTheme.Light, Theme.Current);
            Assert.Equal(Hex("#EEF0F3"), BrushColor(Application.Current.Resources["Zs.Window"]));
            applier.SetTheme(UiTheme.Dark);
            Assert.Equal(UiTheme.Dark, Theme.Current);
        });
    }

    [Fact]
    public void Service_theme_ribbon_button_has_dark_and_light_menu_and_saves_choice()
    {
        Directory.CreateDirectory(_dir);
        wpf.Run(() =>
        {
            var services = new ServiceCollection();
            App.ConfigureServices(services, Path.Combine(_dir, "settings.json"));
            using var sp = services.BuildServiceProvider();
            var ribbon = RibbonModel.Build(sp.GetServices<IRibbonContributor>());
            var item = ribbon.Single(t => t.Name == RibbonTabs.Service).Groups.SelectMany(g => g.Items).Single(i => i.Id == "service.theme");
            Assert.Equal("Тема", item.Label);
            Assert.Equal(["Тёмная", "Светлая"], item.MenuItems!.Select(m => m.Label));

            item.MenuItems![1].Command.Execute(null);
            Assert.Equal(UiTheme.Light, Theme.Current);
            var settings = sp.GetRequiredService<AppSettings>();
            Assert.Equal("light", settings.UiTheme);
            Assert.Equal("light", AppSettings.Load(settings.FilePath).UiTheme);

            item.MenuItems![0].Command.Execute(null);
            Assert.Equal(UiTheme.Dark, Theme.Current);
            Assert.Equal("dark", AppSettings.Load(settings.FilePath).UiTheme);
        });
    }

    [Fact]
    public void Font_size_reaches_open_catalog_picker_and_new_message_dialog()
    {
        Directory.CreateDirectory(_dir);
        wpf.Run(() =>
        {
            var services = new ServiceCollection();
            App.ConfigureServices(services, Path.Combine(_dir, "settings.json"));
            using var sp = services.BuildServiceProvider();
            var store = sp.GetRequiredService<ICatalogStore>();
            var picker = (Window)Activator.CreateInstance(typeof(CatalogPickerWindow), BindingFlags.NonPublic | BindingFlags.Instance,
                null, [store, CatalogKind.Equipment], null)!;
            picker.Left = -20000;
            picker.ShowActivated = false;
            picker.Show();
            try
            {
                Theme.ApplyFontSize(Application.Current, 16);
                picker.UpdateLayout();
                Assert.Equal(16, picker.FontSize);
                // Текст окна (кроме заголовка — у него свой размер, как у системной рамки) — 16
                var titleBar = Descendants(picker).OfType<Wpf.Ui.Controls.TitleBar>().Single();
                var inTitle = Descendants(titleBar).ToHashSet();
                Assert.All(Descendants(picker).OfType<TextBlock>().Where(t => !inTitle.Contains(t)).Where(t => t.ReadLocalValue(TextBlock.FontSizeProperty) == DependencyProperty.UnsetValue
                                                                             && t.GetBindingExpression(TextBlock.FontSizeProperty) is null
                                                                             && Style(t) is null).Take(8),
                    t => Assert.True(t.FontSize == 16, $"«{t.Text}»: {t.FontSize}"));

                var dialog = (Window)Activator.CreateInstance(typeof(MessageDialog), true)!;
                dialog.Left = -20000;
                dialog.ShowActivated = false;
                dialog.Show();
                try
                {
                    dialog.UpdateLayout();
                    Assert.Equal(16, dialog.FontSize);
                    var body = (TextBlock)dialog.FindName("BodyText");
                    Assert.Equal(16, body.FontSize);
                }
                finally { dialog.Close(); }
            }
            finally { picker.Close(); }
        });

        static Style? Style(TextBlock t) => t.ReadLocalValue(FrameworkElement.StyleProperty) as Style;
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        yield return root;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var d in Descendants(VisualTreeHelper.GetChild(root, i))) yield return d;
    }
}
