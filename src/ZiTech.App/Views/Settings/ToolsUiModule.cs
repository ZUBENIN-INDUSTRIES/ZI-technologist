using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.App.UI.Effects;
using ZiTech.App.Views.Check;
using ZiTech.App.Views.Search;
using ZiTech.App.Views.Settings;
using ZiTech.Storage;

// Пространство имён ZiTech.App — чтобы App.ConfigureServices вызывал AddToolsUi() без правки блока using.
namespace ZiTech.App;

/// <summary>Проверка ТП, поиск и замена, настройки (таск 11): панель, окно поиска, настройки программы полями и тумблерами «Сервиса».</summary>
public static class ToolsUiModule
{
    public static IServiceCollection AddToolsUi(this IServiceCollection services)
    {
        services.AddSingleton<IBottomPanelProvider, CheckPanelProvider>();
        services.AddSingleton<SearchController>();
        services.AddSingleton<IRibbonContributor, SearchRibbon>();
        services.AddSingleton<SettingsApplier>();
        services.AddSingleton<SettingsRibbon>();
        services.AddSingleton<IRibbonContributor>(sp => sp.GetRequiredService<SettingsRibbon>());
        return services;
    }
}

/// <summary>
/// Настройки программы прямо на вкладке «Сервис» (отдельного окна настроек нет): «Программа → Тема», «Вид → Шрифт, пт»,
/// группы «Файлы», «Автосохранение», «Карты», «КОМПАС-3D». Каждое изменение сразу пишется в settings.json и применяется
/// (<see cref="SettingsApplier.Change"/>). При создании применяет тему и размер шрифта из settings.json.
/// </summary>
internal sealed class SettingsRibbon : IRibbonContributor
{
    /// <summary>Шрифт карт «Авто»: GOST type A → GOST type B → Arial (<c>CardFonts.Choose</c> с пустым именем).</summary>
    public const string Auto = "Авто";

    private const string Tab = RibbonTabs.Service;
    private readonly SettingsApplier _applier;
    private readonly Lazy<IReadOnlyList<string>> _fonts = new(() =>
        [Auto, .. Fonts.SystemFontFamilies.Select(f => f.Source).Order(StringComparer.CurrentCultureIgnoreCase)]);

    public SettingsRibbon(SettingsApplier applier)
    {
        _applier = applier;
        applier.ApplyAppearance();
    }

    private AppSettings S => _applier.Settings;

    public IEnumerable<RibbonItem> GetItems()
    {
        yield return new RibbonItem(Tab, "Программа", "Тема", SymbolRegular.DarkTheme24,
            new ShellCommand(() => _applier.SetTheme(Theme.Current == UiTheme.Dark ? UiTheme.Light : UiTheme.Dark)))
        {
            Id = "service.theme", Order = 3, ToolTip = "Тёмная или светлая тема; меняется сразу и запоминается",
            MenuItems =
            [
                new RibbonItem(Tab, "Программа", "Тёмная", SymbolRegular.WeatherMoon24,
                    new ShellCommand(() => _applier.SetTheme(UiTheme.Dark))) { Id = "service.theme.dark" },
                new RibbonItem(Tab, "Программа", "Светлая", SymbolRegular.WeatherSunny24,
                    new ShellCommand(() => _applier.SetTheme(UiTheme.Light))) { Id = "service.theme.light" },
            ],
        };

        yield return Field("Вид", "Шрифт, пт", SymbolRegular.TextFontSize24, "service.fontSize", 23,
            new RibbonField(() => Num(S.UiFontSize), v => SetNumber(v, x => S.UiFontSize = x))
            { Options = () => ["10", "11", "12", "13", "14", "15", "16", "18", "20", "22", "24"], Width = 58 },
            "Размер шрифта интерфейса, пт (9–24)");

        yield return Path("Файлы", "Папка ТП", SymbolRegular.Folder24, "service.defaultFolder", 24,
            () => S.DefaultFolder, v => S.DefaultFolder = v, BrowseFolder, "«Документы»", SymbolRegular.FolderArrowLeft24,
            "Папка, которую предлагают окна «Открыть» и «Сохранить как»");
        yield return Field("Файлы", "Недавних", SymbolRegular.History24, "service.recentCount", 25,
            new RibbonField(() => Num(S.RecentCount), v => SetNumber(v, x => S.RecentCount = (int)x))
            { Options = () => ["5", "10", "20", "30", "50", "100"], Width = 58 },
            "Сколько последних файлов помнить в «Файл → Последние» (1–100)");
        yield return Toggle("Файлы", "Открывать прошлые", SymbolRegular.ArrowCounterclockwise24, "service.restoreDocuments", 26,
            () => S.RestoreOpenDocuments, v => S.RestoreOpenDocuments = v, "Открывать при запуске документы, открытые в прошлый раз");

        yield return Toggle("Автосохранение", "Автосохранение", SymbolRegular.Save24, "service.autosave", 27,
            () => S.AutosaveEnabled, v => S.AutosaveEnabled = v, "Сохранять изменённые документы в папку восстановления");
        yield return Toggle("Автосохранение", "В файл проекта", SymbolRegular.DocumentSave24, "service.autosaveToFile", 28,
            () => S.AutosaveToFile, v => S.AutosaveToFile = v, "Автосохранением записывать и сам файл .zit",
            () => S.AutosaveEnabled);
        yield return Field("Автосохранение", "Каждые, мин", SymbolRegular.Timer24, "service.autosaveMinutes", 29,
            new RibbonField(() => Num(S.AutosaveMinutes), v => SetNumber(v, x => S.AutosaveMinutes = (int)x))
            { Options = () => ["1", "2", "5", "10", "15", "20", "30", "60"], Width = 58 },
            "Интервал автосохранения, минут (1–240)", () => S.AutosaveEnabled);

        yield return Field("Карты", "Предприятие", SymbolRegular.Building24, "service.organization", 30,
            new RibbonField(() => S.Organization, v => _applier.Change(s => s.Organization = v)) { Width = 120 },
            "Наименование предприятия в основной надписи карт (если в ТП не задано своё)");
        yield return Field("Карты", "Шрифт карт", SymbolRegular.TextFont24, "service.cardFont", 31,
            new RibbonField(() => S.CardFont is { Length: > 0 } f ? f : Auto,
                v => _applier.Change(s => s.CardFont = v.Trim() == Auto ? "" : v))
            { Options = () => _fonts.Value, Width = 120 },
            "Шрифт карт; «Авто» — GOST type A, затем GOST type B, затем Arial");

        yield return Toggle("Карты", "Размеры как на чертеже", SymbolRegular.NumberCircle124, "service.sizesLikeDrawing", 32,
            () => S.DimensionsAsOnDrawing, v => S.DimensionsAsOnDrawing = v, "Размеры в картах — маркерами в кружках, как на чертеже");
        yield return Toggle("Карты", "Размеры в скобках", SymbolRegular.BracesVariable24, "service.sizesInBrackets", 33,
            () => S.DimensionsInBrackets, v => S.DimensionsInBrackets = v, "Размеры в картах всегда в скобках");
        yield return Path("КОМПАС-3D", "Путь к КОМПАС", SymbolRegular.AppGeneric24, "service.kompasPath", 35,
            () => S.KompasPath, v => S.KompasPath = v, BrowseKompas, "найти установленный", SymbolRegular.SearchSquare24,
            "Программа КОМПАС-3D (kStudy.exe, kompas.exe); пусто — искать установленную");
        yield return Field("КОМПАС-3D", "Сверка, мин", SymbolRegular.ArrowSync24, "service.kompasSyncMinutes", 36,
            new RibbonField(() => Num(S.KompasSyncMinutes), v => SetNumber(v, x => S.KompasSyncMinutes = (int)x))
            { Options = () => ["0", "1", "2", "5", "10", "15", "30", "60"], Width = 58 },
            "Как часто сверять размеры-ссылки с чертежами КОМПАС, минут; 0 — только кнопкой «Обновить из КОМПАС»");
    }

    private static RibbonItem Field(string group, string label, SymbolRegular icon, string id, int order, RibbonField field,
        string tip, Func<bool>? enabled = null) =>
        new(Tab, group, label, icon, new ShellCommand(() => { }, enabled))
        { Id = id, Order = order, Large = false, Field = field, ToolTip = tip };

    /// <summary>
    /// Путь (папка, программа): кнопка выбирает его в окне Windows; «▾» показывает текущий и сбрасывает на «по умолчанию»
    /// (<paramref name="byDefault"/> — что значит пусто).
    /// </summary>
    private RibbonItem Path(string group, string label, SymbolRegular icon, string id, int order, Func<string> get, Action<string> set,
        Func<string, string?> browse, string byDefault, SymbolRegular resetIcon, string tip) =>
        new(Tab, group, label, icon, new ShellCommand(() =>
        {
            if (browse(get()) is { } chosen) _applier.Change(_ => set(chosen));
        }))
        {
            Id = id, Order = order, Large = false, ToolTip = tip,
            DynamicMenu = () =>
            [
                new RibbonItem(Tab, group, "Сейчас: " + (get() is { Length: > 0 } v ? v : byDefault), SymbolRegular.Info24,
                    new ShellCommand(() => { }, () => false)) { Id = id + ".current" },
                new RibbonItem(Tab, group, "По умолчанию — " + byDefault, resetIcon,
                    new ShellCommand(() => _applier.Change(_ => set("")), () => get().Length > 0)) { Id = id + ".reset" },
            ],
        };

    private RibbonItem Toggle(string group, string label, SymbolRegular icon, string id, int order,
        Func<bool> get, Action<bool> set, string tip, Func<bool>? enabled = null) =>
        new(Tab, group, label, icon, new ShellCommand(() => _applier.Change(_ => set(!get())), enabled))
        { Id = id, Order = order, Large = false, IsToggle = true, IsChecked = get, ToolTip = tip };

    private static string Num(double v) => v.ToString("0.#", CultureInfo.CurrentCulture);

    /// <summary>Число из поля (запятая или точка); не число — значение не меняется, поле покажет прежнее.</summary>
    private void SetNumber(string text, Action<double> set)
    {
        var t = (text ?? "").Trim().Replace(',', '.');
        if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) _applier.Change(_ => set(v));
    }

    private static string? BrowseFolder(string current)
    {
        var d = new OpenFolderDialog { Title = "Папка ТП по умолчанию" };
        if (Directory.Exists(current)) d.InitialDirectory = current;
        return d.ShowDialog(Application.Current?.MainWindow) == true ? d.FolderName : null;
    }

    private static string? BrowseKompas(string current)
    {
        var d = new OpenFileDialog { Title = "Путь к КОМПАС-3D", Filter = "Программы (*.exe)|*.exe|Все файлы|*.*", CheckFileExists = true };
        if (System.IO.Path.GetDirectoryName(current) is { Length: > 0 } dir && Directory.Exists(dir)) d.InitialDirectory = dir;
        return d.ShowDialog(Application.Current?.MainWindow) == true ? d.FileName : null;
    }
}
