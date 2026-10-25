namespace ZiTech.Catalogs;

/// <summary>
/// Стандартный слой справочников: встроенные наборы по открытым источникам, только чтение (ADR 0011).
/// Не хранится в <c>catalogs.db</c>, не экспортируется и не правится; Id групп и записей отрицательные и стабильные между запусками.
/// </summary>
public interface IStandardCatalog
{
    /// <summary>Все группы вида плоским списком (дерево — по <see cref="CatalogGroup.ParentId"/>), в порядке данных.</summary>
    IReadOnlyList<CatalogGroup> Groups(CatalogKind kind);

    /// <summary>
    /// Поиск по названию, коду (а затем по полям) без учёта регистра и «ё/е», лучшие по <see cref="CatalogText.Rank"/> первыми;
    /// пустой текст — все записи в порядке данных. <paramref name="groupId"/> — только эта группа и вложенные.
    /// </summary>
    IReadOnlyList<CatalogItem> Search(CatalogKind kind, string text, int limit = 200, long? groupId = null);

    /// <summary>Число записей вида.</summary>
    int Count(CatalogKind kind);

    /// <summary>Источник набора («ОК 016-94», «КТО 1 85 151», …); null — набора нет.</summary>
    string? SourceOf(CatalogKind kind);
}
