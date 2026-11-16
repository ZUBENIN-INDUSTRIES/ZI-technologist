using System.Text.RegularExpressions;
using ZiTech.Core.Model;

namespace ZiTech.Core.Editing;

/// <summary>
/// Хранилище байтов эскизов (в программе — ресурсы .zit). Core не знает про Storage, поэтому команды
/// кладут и забирают картинки через этот интерфейс.
/// </summary>
public interface ISketchStorage
{
    void Put(string fileName, byte[] data);
    void Remove(string fileName);
    byte[]? TryGet(string fileName);
}

/// <summary>Команды правки эскизов операции: добавить, удалить, переставить, заменить картинку. Название листа меняется через <see cref="ProcessOps.SetProperty(object,string,object?)"/>.</summary>
public static class SketchOps
{
    /// <summary>Папка эскизов в архиве .zit.</summary>
    public const string Folder = "sketches";

    private static readonly Regex AutoTitle = new(@"^Эскиз \d+$", RegexOptions.Compiled);

    /// <summary>Добавить эскиз в конец списка операции; имя файла в архиве выбирается здесь.</summary>
    /// <param name="vector">Векторный снимок листа (EMF) — ложится рядом с картинкой (<see cref="Sketch.VectorFileName"/>); null — нет.</param>
    public static AddSketchCommand Add(Guid operationId, byte[] data, string ext, ISketchStorage storage, string? title = null, byte[]? vector = null) =>
        new(operationId, data, ext, storage, title, vector);

    /// <summary>Убрать эскиз из операции вместе с картинкой (отмена возвращает оба).</summary>
    public static IEditCommand Remove(Guid operationId, Sketch sketch, ISketchStorage storage) => new RemoveSketchCommand(operationId, sketch, storage);

    /// <summary>Сдвинуть эскиз на <paramref name="delta"/> позиций (-1 — вверх, +1 — вниз).</summary>
    public static IEditCommand Move(Guid operationId, Sketch sketch, int delta) => new MoveSketchCommand(operationId, sketch, delta);

    public static bool CanMove(Operation op, Sketch sketch, int delta)
    {
        var i = op.Sketches.IndexOf(sketch);
        return i >= 0 && i + delta >= 0 && i + delta < op.Sketches.Count;
    }

    /// <summary>
    /// Подменить картинку эскиза (после правки во внешнем редакторе или пересъёмки листа). Векторный снимок меняется
    /// вместе с ней: <paramref name="vector"/> null — прежний снимок убирается (он от другой картинки).
    /// </summary>
    public static IEditCommand ReplaceData(Sketch sketch, byte[] data, ISketchStorage storage, byte[]? vector = null) =>
        new ReplaceSketchDataCommand(sketch, data, storage, vector);

    /// <summary>Расширение векторного снимка в архиве.</summary>
    public const string VectorExt = "emf";

    /// <summary>Новое имя файла в архиве: <c>sketches/&lt;guid&gt;.ext</c>.</summary>
    public static string NewFileName(string ext)
    {
        ext = ext.TrimStart('.').ToLowerInvariant();
        return $"{Folder}/{Guid.NewGuid():N}" + (ext.Length > 0 ? "." + ext : "");
    }

    private static Operation Find(TechProcess p, Guid id) =>
        p.Operations().FirstOrDefault(o => o.Id == id) ?? throw new InvalidOperationException("Операция не найдена.");

    /// <summary>Названия вида «Эскиз N» пересчитываются по порядку, свои названия остаются.</summary>
    private static List<(Sketch Sketch, string Title)> Renumber(Operation op)
    {
        var before = op.Sketches.Select(s => (s, s.Title)).ToList();
        for (var i = 0; i < op.Sketches.Count; i++)
            if (AutoTitle.IsMatch(op.Sketches[i].Title) || op.Sketches[i].Title.Length == 0)
                op.Sketches[i].Title = $"Эскиз {i + 1}";
        return before;
    }

    private static void Restore(List<(Sketch Sketch, string Title)> titles)
    {
        foreach (var (s, t) in titles) s.Title = t;
    }

    public sealed class AddSketchCommand : IEditCommand
    {
        private readonly Guid _opId;
        private readonly byte[] _data;
        private readonly ISketchStorage _storage;
        private List<(Sketch, string)>? _titles;

        private readonly byte[]? _vector;

        internal AddSketchCommand(Guid opId, byte[] data, string ext, ISketchStorage storage, string? title, byte[]? vector)
        {
            _opId = opId; _data = data; _storage = storage; _vector = vector;
            Sketch = new Sketch { FileName = NewFileName(ext), Title = title ?? "" };
            if (vector is not null) Sketch.VectorFileName = System.IO.Path.ChangeExtension(Sketch.FileName, VectorExt);
        }

        /// <summary>Добавляемый эскиз (доступен сразу после создания команды).</summary>
        public Sketch Sketch { get; }
        public string Title => "Добавить эскиз";

        public void Do(TechProcess p)
        {
            var op = Find(p, _opId);
            _storage.Put(Sketch.FileName, _data);
            if (_vector is not null) _storage.Put(Sketch.VectorFileName, _vector);
            op.Sketches.Add(Sketch);
            if (Sketch.Title.Length == 0) Sketch.Title = $"Эскиз {op.Sketches.Count}";
            _titles = Renumber(op);
        }

        public void Undo(TechProcess p)
        {
            var op = Find(p, _opId);
            op.Sketches.Remove(Sketch);
            _storage.Remove(Sketch.FileName);
            if (_vector is not null) _storage.Remove(Sketch.VectorFileName);
            if (_titles != null) Restore(_titles.Where(t => t.Item1 != Sketch).ToList());
        }
    }

    private sealed class RemoveSketchCommand(Guid opId, Sketch sketch, ISketchStorage storage) : IEditCommand
    {
        private int _index;
        private byte[]? _data, _vector;
        private List<(Sketch, string)>? _titles;
        public string Title => "Удалить эскиз";

        public void Do(TechProcess p)
        {
            var op = Find(p, opId);
            _index = op.Sketches.IndexOf(sketch);
            if (_index < 0) return;
            _titles = op.Sketches.Select(s => (s, s.Title)).ToList();
            _data = storage.TryGet(sketch.FileName);
            _vector = sketch.VectorFileName.Length > 0 ? storage.TryGet(sketch.VectorFileName) : null;
            op.Sketches.RemoveAt(_index);
            storage.Remove(sketch.FileName);
            if (_vector != null) storage.Remove(sketch.VectorFileName);
            Renumber(op);
        }

        public void Undo(TechProcess p)
        {
            if (_index < 0 || _titles == null) return;
            var op = Find(p, opId);
            if (_data != null) storage.Put(sketch.FileName, _data);
            if (_vector != null) storage.Put(sketch.VectorFileName, _vector);
            op.Sketches.Insert(Math.Min(_index, op.Sketches.Count), sketch);
            Restore(_titles);
        }
    }

    private sealed class MoveSketchCommand(Guid opId, Sketch sketch, int delta) : IEditCommand
    {
        private int _from = -1, _to;
        private List<(Sketch, string)>? _titles;
        public string Title => "Переставить эскиз";

        public void Do(TechProcess p)
        {
            var op = Find(p, opId);
            _from = op.Sketches.IndexOf(sketch);
            _to = _from + delta;
            if (_from < 0 || _to < 0 || _to >= op.Sketches.Count) { _from = -1; return; }
            _titles = op.Sketches.Select(s => (s, s.Title)).ToList();
            op.Sketches.RemoveAt(_from);
            op.Sketches.Insert(_to, sketch);
            Renumber(op);
        }

        public void Undo(TechProcess p)
        {
            if (_from < 0 || _titles == null) return;
            var op = Find(p, opId);
            op.Sketches.Remove(sketch);
            op.Sketches.Insert(_from, sketch);
            Restore(_titles);
        }
    }

    private sealed class ReplaceSketchDataCommand(Sketch sketch, byte[] data, ISketchStorage storage, byte[]? vector) : IEditCommand
    {
        private byte[]? _old, _oldVector;
        private string? _oldVectorName, _newVectorName;
        public string Title => "Обновить эскиз";

        public void Do(TechProcess p)
        {
            _old ??= storage.TryGet(sketch.FileName);
            storage.Put(sketch.FileName, data);

            if (_oldVectorName is null)
            {
                _oldVectorName = sketch.VectorFileName;
                _oldVector = _oldVectorName.Length > 0 ? storage.TryGet(_oldVectorName) : null;
                _newVectorName = vector is null ? ""
                    : _oldVectorName.Length > 0 ? _oldVectorName
                    : System.IO.Path.ChangeExtension(sketch.FileName, VectorExt);
            }
            if (_oldVectorName.Length > 0 && _newVectorName != _oldVectorName) storage.Remove(_oldVectorName);
            if (vector is not null) storage.Put(_newVectorName!, vector);
            sketch.VectorFileName = _newVectorName!;
        }

        public void Undo(TechProcess p)
        {
            if (_old != null) storage.Put(sketch.FileName, _old);
            if (_oldVectorName is null) return;
            if (_newVectorName!.Length > 0 && _newVectorName != _oldVectorName) storage.Remove(_newVectorName);
            if (_oldVectorName.Length > 0 && _oldVector != null) storage.Put(_oldVectorName, _oldVector);
            sketch.VectorFileName = _oldVectorName;
        }
    }
}
