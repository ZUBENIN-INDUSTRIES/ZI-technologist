using System.Text.Json;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;

namespace ZiTech.Core.Ops;

/// <summary>
/// Команды правки списков карточек (оборудование, профессии, оснащение операции и перехода).
/// Порядок в списке = порядок в картах. Команда держит ссылку на список модели, поэтому её надо
/// создавать от списка, который сейчас лежит в узле (<c>op.Equipment</c>, <c>step.Tooling</c>…).
/// </summary>
public static class ResourceOps
{
    /// <summary>Добавить карточку в конец списка (или в позицию <paramref name="index"/>).</summary>
    public static IEditCommand Add<T>(List<T> list, T item, int? index = null) where T : class =>
        new AddCommand<T>(list, item, index);

    /// <summary>Удалить карточку.</summary>
    public static IEditCommand Remove<T>(List<T> list, T item) where T : class => new RemoveCommand<T>(list, item);

    /// <summary>Сдвинуть карточку: −1 — выше, +1 — ниже (за край — без изменений).</summary>
    public static IEditCommand Move<T>(List<T> list, T item, int delta) where T : class => new MoveCommand<T>(list, item, delta);

    /// <summary>Копия карточки (<see cref="Equipment"/>, <see cref="Worker"/>, <see cref="Tooling"/>) с новым Id — для «Объектов из ТП».</summary>
    public static T Copy<T>(T item) where T : class
    {
        var copy = JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(item, NodeCloner.JsonOptions), NodeCloner.JsonOptions)!;
        switch (copy)
        {
            case Equipment e: e.Id = Guid.NewGuid(); break;
            case Worker w: w.Id = Guid.NewGuid(); break;
            case Tooling t: t.Id = Guid.NewGuid(); break;
        }
        return copy;
    }

    private sealed class AddCommand<T>(List<T> list, T item, int? index) : IEditCommand where T : class
    {
        public string Title => "Добавить карточку";
        public void Do(TechProcess p) => list.Insert(Math.Clamp(index ?? list.Count, 0, list.Count), item);
        public void Undo(TechProcess p) => list.Remove(item);
    }

    private sealed class RemoveCommand<T>(List<T> list, T item) : IEditCommand where T : class
    {
        private int _index;
        public string Title => "Удалить карточку";

        public void Do(TechProcess p)
        {
            _index = list.IndexOf(item);
            if (_index < 0) throw new InvalidOperationException("Карточка не найдена.");
            list.RemoveAt(_index);
        }

        public void Undo(TechProcess p) => list.Insert(Math.Min(_index, list.Count), item);
    }

    private sealed class MoveCommand<T>(List<T> list, T item, int delta) : IEditCommand where T : class
    {
        private int _from, _to;
        public string Title => delta < 0 ? "Карточку выше" : "Карточку ниже";

        public void Do(TechProcess p)
        {
            _from = list.IndexOf(item);
            if (_from < 0) throw new InvalidOperationException("Карточка не найдена.");
            _to = Math.Clamp(_from + delta, 0, list.Count - 1);
            Shift(_from, _to);
        }

        public void Undo(TechProcess p) => Shift(_to, _from);

        private void Shift(int from, int to)
        {
            if (from == to) return;
            var x = list[from];
            list.RemoveAt(from);
            list.Insert(to, x);
        }
    }
}
