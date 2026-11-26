using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.UI.Effects;
using ZiTech.App.ViewModels;
using ZiTech.Catalogs;
using ZiTech.Documents;
using ZiTech.Kompas;
using ZiTech.Storage;

namespace ZiTech.App;

public partial class App : Application
{
    private ServiceProvider? _services;

    /// <summary>
    /// Состав программы. Каждый модуль подключается одной строкой <c>services.AddXxx()</c> —
    /// модули UI добавляют свою строку в конец списка (после <c>AddShell</c>, чтобы заменять встроенное).
    /// </summary>
    internal static void ConfigureServices(IServiceCollection services, string? settingsPath)
    {
        services.AddStorage(settingsPath);
        services.AddCatalogs(CatalogsPathFor(settingsPath));
        services.AddDocuments();
        services.AddKompas();
        services.AddShell();
        services.AddAttributes();
        services.AddAutocomplete();
        // ── Модули UI: по одной строке на модуль ──
        services.AddCatalogsUi();
        ZiTech.App.Views.Navigator.NavigatorModule.AddNavigator(services);
        services.AddKompasUi();
        services.AddDocumentsUi();
        services.AddCalcUi();
        services.AddStepText();
        services.AddToolsUi();
        services.AddSketches();
        services.AddHelpUi();
        ZiTech.App.Views.Technology.TechnologyModule.AddTechnologyText(services);
        ZiTech.App.Views.GlobalSearch.GlobalSearchModule.AddGlobalSearch(services);
    }

    /// <summary>
    /// Справочники при своём файле настроек — <c>catalogs.db</c> рядом с ним (проверка не трогает %AppData%);
    /// без <c>--settings</c> — null, путь по умолчанию.
    /// </summary>
    internal static string? CatalogsPathFor(string? settingsPath) =>
        string.IsNullOrWhiteSpace(settingsPath) ? null
            : Path.Combine(Path.GetDirectoryName(Path.GetFullPath(settingsPath)) ?? ".", "catalogs.db");

    /// <summary>Файл настроек из командной строки (<c>--settings путь</c>) — для проверок, чтобы не трогать %AppData%.</summary>
    internal static string? ParseSettingsPath(IReadOnlyList<string> args)
    {
        for (var i = 0; i < args.Count - 1; i++)
            if (string.Equals(args[i], "--settings", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(args[i + 1]))
                return Path.GetFullPath(args[i + 1]);
        return null;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        var ru = CultureInfo.GetCultureInfo("ru-RU");
        CultureInfo.DefaultThreadCurrentCulture = ru;
        CultureInfo.DefaultThreadCurrentUICulture = ru;
        Thread.CurrentThread.CurrentCulture = ru;
        Thread.CurrentThread.CurrentUICulture = ru;

        // Тема — до создания окна.
        Theme.Apply(this);
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandled;

        var services = new ServiceCollection();
        ConfigureServices(services, ParseSettingsPath(e.Args));
        _services = services.BuildServiceProvider();
        ZiTech.App.UI.Autocomplete.Autocomplete.Use(_services);

        var window = _services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();

        var vm = _services.GetRequiredService<MainViewModel>();
        var settings = _services.GetRequiredService<AppSettings>();

        // Восстановление после аварии, затем файлы из командной строки (ассоциация .zit) или прежние открытые
        vm.OfferRecovery();
        var files = e.Args.Where((a, i) => !a.StartsWith("--") && (i == 0 || e.Args[i - 1] != "--settings")).ToList();
        if (files.Count == 0 && settings.RestoreOpenDocuments)
            files = settings.OpenDocuments.Where(File.Exists).ToList();
        foreach (var f in files) vm.OpenFile(f);

        if (settings.AutosaveEnabled)
            _services.GetRequiredService<AutosaveService>()
                .Start(vm.AutosaveTick, TimeSpan.FromMinutes(settings.AutosaveMinutes), SynchronizationContext.Current);
        _services.GetRequiredService<ZiTech.App.Views.Kompas.KompasSyncTimer>().Apply(settings.KompasSyncMinutes);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();   // AutosaveService.Dispose — нормальный выход, папка восстановления удаляется
        base.OnExit(e);
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        var dialogs = _services?.GetService<IDialogService>();
        if (dialogs is not null) dialogs.Error(e.Exception.Message);
        else MessageBox.Show(e.Exception.Message, "ZI-technologist — ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
