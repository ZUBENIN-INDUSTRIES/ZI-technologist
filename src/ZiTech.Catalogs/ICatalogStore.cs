namespace ZiTech.Catalogs;

/// <summary>Хранилище справочников.</summary>
public interface ICatalogStore
{
    /// <summary>Все группы вида (плоским списком; дерево — по <see cref="CatalogGroup.ParentId"/>).</summary>
    IReadOnlyList<CatalogGroup> Groups(CatalogKind k);

    /// <summary>
    /// Поиск по коду, наименованию и полям без учёта регистра (в том числе кириллицы); пустой текст — все записи.
    /// <paramref name="groupId"/> задан — только записи этой группы и вложенных.
    /// </summary>
    IReadOnlyList<CatalogItem> Search(CatalogKind k, string text, int limit = 200, long? groupId = null);

    /// <summary>Число записей вида.</summary>
    int Count(CatalogKind k);

    /// <summary>Добавить (Id = 0) или обновить запись; возвращает сохранённую.</summary>
    CatalogItem Save(CatalogItem i);

    /// <summary>Сохранить пачку записей одной транзакцией (импорт).</summary>
    void SaveMany(IEnumerable<CatalogItem> items);

    void Delete(long id);

    /// <summary>Добавить (Id = 0) или переименовать/переместить группу.</summary>
    CatalogGroup SaveGroup(CatalogGroup g);

    /// <summary>Удалить группу с вложенными; записи переходят в родительскую группу удаляемой.</summary>
    void DeleteGroup(long id);

    /// <summary>Найти или создать группу по пути «Родитель/Дочерняя»; пустой путь — null.</summary>
    long? EnsureGroupPath(CatalogKind k, string path);
}
