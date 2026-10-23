using ZiTech.Core.Model;

namespace ZiTech.Storage;

/// <summary>Результат импорта чужого файла: ТП, его ресурсы и журнал предупреждений (что не прочитано).</summary>
public sealed record ImportResult(TechProcess Process, ZitAssets Assets, IReadOnlyList<string> Warnings);

/// <summary>
/// Точка расширения «Открыть/Импорт»: читатель файлов другого формата (например .tdoc Timeline).
/// Регистрируется в DI: <c>services.AddSingleton&lt;IProcessImporter, МойИмпортёр&gt;()</c>.
/// Диалог «Открыть» показывает фильтр каждого импортёра; результат открывается новой
/// несохранённой вкладкой (сохранение — уже в .zit).
/// </summary>
public interface IProcessImporter
{
    /// <summary>Подпись фильтра в диалоге, например «Timeline 2013 (*.tdoc)».</summary>
    string Name { get; }

    /// <summary>Расширения с точкой в нижнем регистре, например <c>[".tdoc"]</c>.</summary>
    IReadOnlyList<string> Extensions { get; }

    /// <summary>
    /// Прочитать файл. Частично прочитанное — в <see cref="ImportResult.Warnings"/>;
    /// не прочитать совсем — <see cref="InvalidDataException"/> с понятным пользователю текстом.
    /// </summary>
    ImportResult Import(string path);
}
