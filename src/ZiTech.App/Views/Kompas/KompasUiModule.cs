using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.Views.Kompas;

// Пространство имён ZiTech.App — чтобы App.ConfigureServices вызывал AddKompasUi() без правки блока using.
namespace ZiTech.App;

/// <summary>UI связи с КОМПАС-3D: вкладка ленты «КОМПАС» и «КОМПАС: подключён / не найден» в строке состояния.</summary>
public static class KompasUiModule
{
    public static IServiceCollection AddKompasUi(this IServiceCollection services)
    {
        services.AddSingleton<KompasController>();
        services.AddSingleton<IRibbonContributor, KompasRibbon>();
        services.AddSingleton<IStatusBarItemProvider, KompasStatusItem>();
        services.AddSingleton<IBottomPanelProvider, KompasLinkPanelProvider>();
        return services;
    }
}

