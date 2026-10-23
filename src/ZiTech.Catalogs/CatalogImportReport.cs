namespace ZiTech.Catalogs;

/// <summary>Итог импорта справочника из Excel. Плохие строки не прерывают импорт.</summary>
/// <param name="Imported">Сколько записей добавлено или обновлено.</param>
/// <param name="Errors">Сообщения по пропущенным строкам («Строка 5: нет наименования»).</param>
public sealed record CatalogImportReport(int Imported, IReadOnlyList<string> Errors);
