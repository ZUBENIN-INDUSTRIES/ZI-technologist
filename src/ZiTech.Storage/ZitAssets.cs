namespace ZiTech.Storage;

/// <summary>
/// Двоичные ресурсы документа (эскизы, чертежи, модели), которые лежат в архиве .zit рядом с process.json.
/// Имя ресурса — путь внутри архива: <c>sketches/&lt;guid&gt;.png</c>, <c>attachments/&lt;guid&gt;.pdf</c>.
/// Это имя и записывается в <c>Sketch.FileName</c> / <c>Attachment.FileName</c>.
/// </summary>
/// <remarks>
/// <see cref="ZitAssets"/> не входит в историю правок: в открытом документе любое изменение
/// (<see cref="Add"/>, <see cref="Set"/>, <see cref="Remove"/>) делайте <b>командой</b> через
/// <c>DocumentViewModel.Execute</c> (Do кладёт байты, Undo убирает) — либо, если отмена не нужна,
/// сразу вызовите <c>History.MarkDirty()</c>. Иначе документ не станет «изменённым»: не появится «•»
/// и Ctrl+S не сохранит картинки.
/// </remarks>
public sealed class ZitAssets
{
    /// <summary>Папка эскизов в архиве.</summary>
    public const string SketchesFolder = "sketches";
    /// <summary>Папка вложений (чертежи, 3D-модели) в архиве.</summary>
    public const string AttachmentsFolder = "attachments";

    private readonly Dictionary<string, byte[]> _items = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Содержимое ресурса; нет такого — <see cref="KeyNotFoundException"/>.</summary>
    public byte[] Get(string fileName) =>
        _items.TryGetValue(Normalize(fileName), out var data) ? data : throw new KeyNotFoundException($"В документе нет файла «{fileName}».");

    public bool Contains(string fileName) => _items.ContainsKey(Normalize(fileName));

    /// <summary>Добавить ресурс под новым уникальным именем; возвращает имя (путь в архиве).</summary>
    /// <param name="data">Содержимое.</param>
    /// <param name="ext">Расширение с точкой или без: «.png», «jpg».</param>
    /// <param name="folder">Папка в архиве: <see cref="SketchesFolder"/> (по умолчанию) или <see cref="AttachmentsFolder"/>.</param>
    public string Add(byte[] data, string ext, string folder = SketchesFolder)
    {
        ext = ext.TrimStart('.').ToLowerInvariant();
        var name = $"{folder}/{Guid.NewGuid():N}" + (ext.Length > 0 ? "." + ext : "");
        _items[name] = data;
        return name;
    }

    /// <summary>Положить ресурс под заданным именем (чтение архива, импорт).</summary>
    public void Set(string fileName, byte[] data) => _items[Normalize(fileName)] = data;

    public void Remove(string fileName) => _items.Remove(Normalize(fileName));

    public IEnumerable<string> Names => _items.Keys;

    private static string Normalize(string name) => name.Replace('\\', '/').TrimStart('/');
}
