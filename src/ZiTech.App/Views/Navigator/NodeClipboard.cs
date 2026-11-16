using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using ZiTech.App.ViewModels;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;

namespace ZiTech.App.Views.Navigator;

/// <summary>
/// Буфер узлов ТП (одна копия на программу): «Копировать» в одном ТП и «Вставить» в другом.
/// Узлы хранятся текстом <see cref="NodeClipboardFormat"/> — и в памяти, и в системном буфере (формат
/// <see cref="ClipboardFormat"/>), так что вставка работает и между копиями программы. Байты эскизов
/// скопированных операций хранятся только в памяти; из чужой копии программы операция придёт без картинок эскизов.
/// </summary>
public sealed class NodeClipboard
{
    /// <summary>Имя формата в системном буфере Windows.</summary>
    public const string ClipboardFormat = "ZiTech.ProcessNodes";

    private readonly bool _useSystemClipboard;
    private string? _text;
    private Dictionary<string, byte[]> _assets = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="useSystemClipboard">false — только память (тесты).</param>
    public NodeClipboard(bool useSystemClipboard = true) => _useSystemClipboard = useSystemClipboard;

    /// <summary>Положить копию узлов (с байтами их эскизов из документа-источника).</summary>
    public void Copy(DocumentViewModel source, IReadOnlyList<ProcessNode> nodes)
    {
        _text = NodeClipboardFormat.Serialize(nodes);
        _assets = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var sketch in nodes.OfType<Operation>().SelectMany(o => o.Sketches))
            foreach (var name in new[] { sketch.FileName, sketch.VectorFileName })       // картинка и векторный снимок листа
                if (name.Length > 0 && source.Assets.Contains(name))
                    _assets[name] = source.Assets.Get(name);

        if (!_useSystemClipboard) return;
        try
        {
            var data = new DataObject();
            data.SetData(ClipboardFormat, _text);
            data.SetText(string.Join(Environment.NewLine, nodes.Select(NavigatorTree.Label)));
            Clipboard.SetDataObject(data, copy: true);
        }
        catch (Exception ex) when (ex is ExternalException or IOException)
        {
            // Системный буфер занят другой программой — вставка внутри программы всё равно работает из памяти.
        }
    }

    /// <summary>Есть ли что вставить.</summary>
    public bool HasContent => CurrentText() is not null;

    /// <summary>
    /// Узлы из буфера — новые объекты с новыми Id (каждый вызов — свежие); <paramref name="assets"/> — байты эскизов
    /// по именам <see cref="Sketch.FileName"/> (пусто, если буфер пришёл из другой копии программы).
    /// </summary>
    public IReadOnlyList<ProcessNode> Read(out IReadOnlyDictionary<string, byte[]> assets)
    {
        var text = CurrentText();
        assets = text is not null && text == _text ? _assets : new Dictionary<string, byte[]>();
        return text is null ? [] : NodeClipboardFormat.Deserialize(text);
    }

    private string? CurrentText()
    {
        if (_useSystemClipboard)
        {
            try
            {
                if (Clipboard.ContainsData(ClipboardFormat) && Clipboard.GetData(ClipboardFormat) is string s) return s;
            }
            catch (Exception ex) when (ex is ExternalException or IOException) { }
        }
        return _text;
    }
}
