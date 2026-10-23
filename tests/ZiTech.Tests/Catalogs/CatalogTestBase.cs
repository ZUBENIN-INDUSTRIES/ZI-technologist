using ZiTech.Catalogs;

namespace ZiTech.Tests.Catalogs;

public abstract class CatalogTestBase : IDisposable
{
    protected readonly string Dir = Path.Combine(Path.GetTempPath(), "zitech-cat-" + Guid.NewGuid().ToString("N"));
    protected string DbPath => Path.Combine(Dir, "catalogs.db");
    private readonly List<SqliteCatalogStore> _stores = [];

    protected CatalogTestBase() => Directory.CreateDirectory(Dir);

    protected SqliteCatalogStore Open() { var s = new SqliteCatalogStore(DbPath); _stores.Add(s); return s; }

    protected static CatalogItem Item(CatalogKind k, string code, string name, long? group = null, params (string, string)[] fields) =>
        new(0, k, group, code, name, fields.ToDictionary(f => f.Item1, f => f.Item2));

    public void Dispose()
    {
        foreach (var s in _stores) s.Dispose();
        try { Directory.Delete(Dir, true); } catch (IOException) { }
    }
}
