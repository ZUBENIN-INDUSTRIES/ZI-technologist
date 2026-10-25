using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ZiTech.Catalogs;

/// <summary>
/// Справочники в SQLite (<c>%AppData%\ZI-technologist\catalogs.db</c>). База создаётся пустой при первом обращении.
/// Поиск по кириллице без учёта регистра и «ё/е» идёт по колонке <c>search</c> (<see cref="CatalogText.Normalize"/>),
/// заполняемой при сохранении; сортировка и сравнение имён групп — collation <see cref="Collation"/> на <see cref="CatalogText.Comparer"/>.
/// Потокобезопасность: все обращения сериализуются блокировкой.
/// </summary>
public sealed class SqliteCatalogStore : ICatalogStore, IDisposable
{
    private readonly string _path;
    private readonly object _gate = new();
    private SqliteConnection? _db;

    /// <summary>Своя collation: SQLite NOCASE не знает кириллицы (G01).</summary>
    public const string Collation = "ZI_TEXT";

    /// <summary>Версия схемы в <c>PRAGMA user_version</c>: 1 — колонка <c>search</c> нормализована (ё → е).</summary>
    private const int SchemaVersion = 1;

    public SqliteCatalogStore(string path) => _path = path;

    /// <summary>Путь по умолчанию: %AppData%\ZI-technologist\catalogs.db.</summary>
    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ZI-technologist", "catalogs.db");

    private SqliteConnection Db
    {
        get
        {
            if (_db is not null) return _db;
            var dir = Path.GetDirectoryName(Path.GetFullPath(_path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = _path, Pooling = false }.ToString());
            c.Open();
            c.CreateCollation(Collation, (a, b) => CatalogText.Comparer.Compare(a, b));
            Exec(c, """
                CREATE TABLE IF NOT EXISTS groups(
                    id INTEGER PRIMARY KEY AUTOINCREMENT, kind INTEGER NOT NULL, parent_id INTEGER NULL, name TEXT NOT NULL);
                CREATE TABLE IF NOT EXISTS items(
                    id INTEGER PRIMARY KEY AUTOINCREMENT, kind INTEGER NOT NULL, group_id INTEGER NULL,
                    code TEXT NOT NULL, name TEXT NOT NULL, fields TEXT NOT NULL, search TEXT NOT NULL);
                CREATE INDEX IF NOT EXISTS ix_items_kind ON items(kind, group_id);
                CREATE INDEX IF NOT EXISTS ix_groups_kind ON groups(kind);
                """);
            Migrate(c);
            return _db = c;
        }
    }

    /// <summary>Старые базы: пересчитать <c>search</c> по нынешним правилам нормализации.</summary>
    private static void Migrate(SqliteConnection c)
    {
        using (var v = c.CreateCommand())
        {
            v.CommandText = "PRAGMA user_version";
            if (Convert.ToInt32(v.ExecuteScalar()) >= SchemaVersion) return;
        }
        using var tx = c.BeginTransaction();
        var rows = new List<(long Id, string Code, string Name, string Fields)>();
        using (var sel = c.CreateCommand())
        {
            sel.Transaction = tx;
            sel.CommandText = "SELECT id, code, name, fields FROM items";
            using var r = sel.ExecuteReader();
            while (r.Read()) rows.Add((r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3)));
        }
        foreach (var row in rows)
        {
            using var upd = c.CreateCommand();
            upd.Transaction = tx;
            upd.CommandText = "UPDATE items SET search=$s WHERE id=$id";
            upd.Parameters.AddWithValue("$s", BuildSearch(row.Code, row.Name, ParseFields(row.Fields)));
            upd.Parameters.AddWithValue("$id", row.Id);
            upd.ExecuteNonQuery();
        }
        using (var set = c.CreateCommand())
        {
            set.Transaction = tx;
            set.CommandText = $"PRAGMA user_version={SchemaVersion}";
            set.ExecuteNonQuery();
        }
        tx.Commit();
    }

    private static void Exec(SqliteConnection c, string sql)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<CatalogGroup> Groups(CatalogKind k)
    {
        lock (_gate)
        {
            using var cmd = Db.CreateCommand();
            cmd.CommandText = "SELECT id, parent_id, name FROM groups WHERE kind=$k ORDER BY name COLLATE " + Collation + ", id";
            cmd.Parameters.AddWithValue("$k", (int)k);
            var list = new List<CatalogGroup>();
            using var r = cmd.ExecuteReader();
            while (r.Read()) list.Add(new CatalogGroup(r.GetInt64(0), k, r.IsDBNull(1) ? null : r.GetInt64(1), r.GetString(2)));
            return list;
        }
    }

    public IReadOnlyList<CatalogItem> Search(CatalogKind k, string text, int limit = 200, long? groupId = null)
    {
        lock (_gate)
        {
            var sql = "SELECT id, group_id, code, name, fields FROM items WHERE kind=$k";
            using var cmd = Db.CreateCommand();
            cmd.Parameters.AddWithValue("$k", (int)k);
            var needle = CatalogText.Normalize(text ?? "");
            if (needle.Length > 0)
            {
                sql += " AND search LIKE $t ESCAPE '\\'";
                cmd.Parameters.AddWithValue("$t", "%" + needle.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%");
            }
            if (groupId is { } g)
            {
                var ids = DescendantIds(k, g);
                sql += $" AND group_id IN ({string.Join(",", ids)})";
            }
            cmd.CommandText = sql + " ORDER BY name COLLATE " + Collation + ", id LIMIT $n";
            cmd.Parameters.AddWithValue("$n", Math.Max(1, limit));
            var list = new List<CatalogItem>();
            using var r = cmd.ExecuteReader();
            while (r.Read())
                list.Add(new CatalogItem(r.GetInt64(0), k, r.IsDBNull(1) ? null : r.GetInt64(1), r.GetString(2), r.GetString(3), ParseFields(r.GetString(4))));
            return list;
        }
    }

    /// <summary>Группа и все вложенные (в пределах блокировки).</summary>
    private List<long> DescendantIds(CatalogKind k, long root)
    {
        using var cmd = Db.CreateCommand();
        cmd.CommandText = "SELECT id, parent_id FROM groups WHERE kind=$k";
        cmd.Parameters.AddWithValue("$k", (int)k);
        var children = new Dictionary<long, List<long>>();
        using (var r = cmd.ExecuteReader())
            while (r.Read())
                if (!r.IsDBNull(1)) (children.TryGetValue(r.GetInt64(1), out var l) ? l : children[r.GetInt64(1)] = []).Add(r.GetInt64(0));
        var result = new List<long> { root };
        for (var i = 0; i < result.Count; i++)
            if (children.TryGetValue(result[i], out var kids)) result.AddRange(kids.Where(x => !result.Contains(x)));
        return result;
    }

    public int Count(CatalogKind k)
    {
        lock (_gate)
        {
            using var cmd = Db.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM items WHERE kind=$k";
            cmd.Parameters.AddWithValue("$k", (int)k);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }
    }

    public CatalogItem Save(CatalogItem i)
    {
        lock (_gate) return SaveCore(i);
    }

    public void SaveMany(IEnumerable<CatalogItem> items)
    {
        lock (_gate)
        {
            using var tx = Db.BeginTransaction();
            foreach (var i in items) SaveCore(i, tx);
            tx.Commit();
        }
    }

    private CatalogItem SaveCore(CatalogItem i, SqliteTransaction? tx = null)
    {
        if (i.IsStandard || i.Id < 0)
            throw new InvalidOperationException($"Стандартная запись «{i.Name}» только для чтения: скопируйте её в «Мои» (Id = 0).");
        using var cmd = Db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = i.Id == 0
            ? "INSERT INTO items(kind, group_id, code, name, fields, search) VALUES($k,$g,$c,$n,$f,$s); SELECT last_insert_rowid();"
            : "UPDATE items SET kind=$k, group_id=$g, code=$c, name=$n, fields=$f, search=$s WHERE id=$id; SELECT $id;";
        cmd.Parameters.AddWithValue("$k", (int)i.Kind);
        cmd.Parameters.AddWithValue("$g", (object?)i.GroupId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$c", i.Code ?? "");
        cmd.Parameters.AddWithValue("$n", i.Name ?? "");
        cmd.Parameters.AddWithValue("$f", JsonSerializer.Serialize(i.Fields ?? []));
        cmd.Parameters.AddWithValue("$s", BuildSearch(i));
        cmd.Parameters.AddWithValue("$id", i.Id);
        return i with { Id = Convert.ToInt64(cmd.ExecuteScalar()) };
    }

    private static string BuildSearch(CatalogItem i) => BuildSearch(i.Code, i.Name, i.Fields);

    private static string BuildSearch(string? code, string? name, Dictionary<string, string>? fields) =>
        string.Join('\n', new[] { code ?? "", name ?? "" }.Concat((fields ?? []).Values).Select(CatalogText.Normalize));

    private static Dictionary<string, string> ParseFields(string json)
    {
        try { return JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? []; }
        catch (JsonException) { return []; }
    }

    public void Delete(long id)
    {
        lock (_gate)
        {
            using var cmd = Db.CreateCommand();
            cmd.CommandText = "DELETE FROM items WHERE id=$id";
            cmd.Parameters.AddWithValue("$id", id);
            cmd.ExecuteNonQuery();
        }
    }

    public CatalogGroup SaveGroup(CatalogGroup g)
    {
        lock (_gate)
        {
            using var cmd = Db.CreateCommand();
            cmd.CommandText = g.Id == 0
                ? "INSERT INTO groups(kind, parent_id, name) VALUES($k,$p,$n); SELECT last_insert_rowid();"
                : "UPDATE groups SET parent_id=$p, name=$n WHERE id=$id; SELECT $id;";
            cmd.Parameters.AddWithValue("$k", (int)g.Kind);
            cmd.Parameters.AddWithValue("$p", (object?)g.ParentId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$n", g.Name);
            cmd.Parameters.AddWithValue("$id", g.Id);
            return g with { Id = Convert.ToInt64(cmd.ExecuteScalar()) };
        }
    }

    public void DeleteGroup(long id)
    {
        lock (_gate)
        {
            long? parent = null;
            CatalogKind kind;
            using (var cmd = Db.CreateCommand())
            {
                cmd.CommandText = "SELECT kind, parent_id FROM groups WHERE id=$id";
                cmd.Parameters.AddWithValue("$id", id);
                using var r = cmd.ExecuteReader();
                if (!r.Read()) return;
                kind = (CatalogKind)r.GetInt32(0);
                if (!r.IsDBNull(1)) parent = r.GetInt64(1);
            }
            var ids = DescendantIds(kind, id);
            using var tx = Db.BeginTransaction();
            using var cmd2 = Db.CreateCommand();
            cmd2.Transaction = tx;
            cmd2.CommandText = $"UPDATE items SET group_id=$p WHERE group_id IN ({string.Join(",", ids)}); DELETE FROM groups WHERE id IN ({string.Join(",", ids)});";
            cmd2.Parameters.AddWithValue("$p", (object?)parent ?? DBNull.Value);
            cmd2.ExecuteNonQuery();
            tx.Commit();
        }
    }

    public long? EnsureGroupPath(CatalogKind k, string path)
    {
        var parts = (path ?? "").Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return null;
        lock (_gate)
        {
            long? parent = null;
            foreach (var name in parts)
            {
                using var cmd = Db.CreateCommand();
                cmd.CommandText = "SELECT id FROM groups WHERE kind=$k AND name=$n COLLATE " + Collation + " AND " +
                                  (parent is null ? "parent_id IS NULL" : "parent_id=$p");
                cmd.Parameters.AddWithValue("$k", (int)k);
                cmd.Parameters.AddWithValue("$n", name);
                if (parent is not null) cmd.Parameters.AddWithValue("$p", parent.Value);
                var found = cmd.ExecuteScalar();
                if (found is not null) { parent = Convert.ToInt64(found); continue; }
                using var ins = Db.CreateCommand();
                ins.CommandText = "INSERT INTO groups(kind, parent_id, name) VALUES($k,$p,$n); SELECT last_insert_rowid();";
                ins.Parameters.AddWithValue("$k", (int)k);
                ins.Parameters.AddWithValue("$p", (object?)parent ?? DBNull.Value);
                ins.Parameters.AddWithValue("$n", name);
                parent = Convert.ToInt64(ins.ExecuteScalar());
            }
            return parent;
        }
    }

    public void Dispose()
    {
        lock (_gate) { _db?.Dispose(); _db = null; }
    }
}
