using Microsoft.Extensions.DependencyInjection;
using ZiTech.Catalogs;

namespace ZiTech.Tests.Catalogs;

public sealed class CatalogsModuleTests : CatalogTestBase
{
    /// <summary>Минимальный контейнер на дескрипторах (полный DI в тестовом проекте не подключён): одиночки, фабрики, конструкторы.</summary>
    private sealed class MiniProvider(IServiceCollection services) : IServiceProvider
    {
        private readonly Dictionary<Type, object> _made = [];

        public object? GetService(Type t)
        {
            if (_made.TryGetValue(t, out var done)) return done;
            var d = services.LastOrDefault(x => x.ServiceType == t);
            if (d is null) return null;
            var o = d.ImplementationInstance ?? d.ImplementationFactory?.Invoke(this) ?? Construct(d.ImplementationType!);
            return _made[t] = o;
        }

        private object Construct(Type impl)
        {
            var ctor = impl.GetConstructors().OrderByDescending(c => c.GetParameters().Length).First();
            return ctor.Invoke(ctor.GetParameters().Select(p => GetService(p.ParameterType)).ToArray());
        }
    }

    [Fact]
    public void AddCatalogs_registers_standard_layer_suggestions_and_advisor_as_singletons()
    {
        var services = new ServiceCollection();
        services.AddCatalogs(DbPath);
        foreach (var t in new[] { typeof(ICatalogStore), typeof(IStandardCatalog), typeof(ISuggestionService), typeof(INextOperationAdvisor) })
            Assert.Equal(ServiceLifetime.Singleton, Assert.Single(services, d => d.ServiceType == t).Lifetime);

        var sp = new MiniProvider(services);
        Assert.IsType<EmbeddedStandardCatalog>(sp.GetService(typeof(IStandardCatalog)));
        Assert.IsType<NextOperationAdvisor>(sp.GetService(typeof(INextOperationAdvisor)));
        var suggest = Assert.IsAssignableFrom<ISuggestionService>(sp.GetService(typeof(ISuggestionService)));
        Assert.NotNull(suggest.Suggest(FieldKeys.OperationName, "ток", new SuggestContext(null, null)));
        (sp.GetService(typeof(ICatalogStore)) as IDisposable)?.Dispose();
    }
}
