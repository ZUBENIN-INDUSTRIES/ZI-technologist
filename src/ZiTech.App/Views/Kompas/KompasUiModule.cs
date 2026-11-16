using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.Views.Kompas;

// Пространство имён ZiTech.App — чтобы App.ConfigureServices вызывал AddKompasUi() без правки блока using.
namespace ZiTech.App;

/// <summary>
/// UI связи с КОМПАС-3D: вкладка ленты «КОМПАС», «КОМПАС: подключён / не найден» в строке состояния, размеры чертежа
/// как ссылки в тексте (<see cref="DrawingLinks"/>) и их обновление по таймеру (<see cref="KompasSyncTimer"/>).
/// </summary>
public static class KompasUiModule
{
    public static IServiceCollection AddKompasUi(this IServiceCollection services)
    {
        services.AddSingleton<KompasController>();
        services.AddSingleton<DrawingLinks>();
        services.AddSingleton<ZiTech.App.Views.StepText.IDimensionLinkActions>(sp => sp.GetRequiredService<DrawingLinks>());
        services.AddSingleton<KompasSyncTimer>();
        services.AddSingleton<IRibbonContributor, KompasRibbon>();
        services.AddSingleton<IStatusBarItemProvider, KompasStatusItem>();
        services.AddSingleton<IBottomPanelProvider, KompasLinkPanelProvider>();
        return services;
    }
}

