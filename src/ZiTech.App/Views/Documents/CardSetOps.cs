using System.Text.Json;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Documents;
using ZiTech.Storage;

namespace ZiTech.App.Views.Documents;

/// <summary>
/// Правка комплекта карт и листа согласования (история 21–23). Каждая правка — одна отменяемая команда:
/// перед первым выполнением и после него снимается слепок <see cref="CardSet"/>, <see cref="ApprovalSheet"/> и
/// «своих подписей» операций, отмена/повтор возвращают слепок в те же объекты (ссылки на <c>p.Cards</c> и
/// <c>p.Approvals</c> не меняются). Другие команды на эти объекты не нацеливаются.
/// </summary>
public static class CardSetOps
{
    /// <summary>Выполнить произвольную правку комплекта/листа согласования одной отменяемой командой.</summary>
    public static IEditCommand Edit(string title, Action<TechProcess> mutate) => new SnapshotCommand(title, mutate);

    public static IEditCommand SetMerge(bool value) => Edit("Объединять ОК", p => p.Cards.MergeOperationCards = value);

    public static IEditCommand SetContinuousNumbering(bool value) => Edit("Сквозная нумерация", p => p.Cards.ContinuousNumbering = value);

    public static IEditCommand SetFirstPage(int value) => Edit("Номер первой страницы", p => p.Cards.FirstPage = Math.Max(1, value));

    /// <summary>Добавить карту по шаблону (в конец комплекта). Результат — Id новой карты.</summary>
    public static IEditCommand AddCard(string formId, Action<Guid>? created = null) => Edit("Добавить карту", p =>
    {
        var card = new CardDef { FormId = formId };
        p.Cards.Cards.Add(card);
        created?.Invoke(card.Id);
    });

    public static IEditCommand RemoveCard(Guid cardId) => Edit("Удалить карту", p => p.Cards.Cards.RemoveAll(c => c.Id == cardId));

    /// <summary>Сдвинуть карту на <paramref name="delta"/> позиций (−1 выше, +1 ниже).</summary>
    public static IEditCommand MoveCard(Guid cardId, int delta) => Edit("Переместить карту", p =>
    {
        var list = p.Cards.Cards;
        var i = list.FindIndex(c => c.Id == cardId);
        var j = i + delta;
        if (i < 0 || j < 0 || j >= list.Count) return;
        (list[i], list[j]) = (list[j], list[i]);
    });

    /// <summary>Правка карты по Id.</summary>
    public static IEditCommand EditCard(Guid cardId, string title, Action<CardDef> change) => Edit(title, p =>
    {
        if (p.Cards.Cards.FirstOrDefault(c => c.Id == cardId) is { } c) change(c);
    });

    /// <summary>Правка параметров карты (опись §8.1) через <see cref="CardSettings"/>.</summary>
    public static IEditCommand EditOptions(Guid cardId, Action<CardSettings> change) => EditCard(cardId, "Параметры карты", c =>
    {
        var s = CardSettings.From(c.Options);
        change(s);
        s.WriteTo(c.Options);
    });

    public static IEditCommand SetDesignation(Guid cardId, Guid? operationId, string value) => EditCard(cardId, "Обозначение документа", c =>
    {
        value = (value ?? "").Trim();
        if (operationId is not { } id) c.Designation = value;
        else if (value.Length == 0) c.Designations.Remove(id);
        else c.Designations[id] = value;
    });

    /// <summary>Применяемость: поставить/снять операции на карте. Столбец целиком — все операции ТП.</summary>
    public static IEditCommand SetApplicable(Guid cardId, IReadOnlyCollection<Guid> operationIds, bool applicable) =>
        EditCard(cardId, "Применяемость", c =>
        {
            foreach (var id in operationIds)
                if (applicable) c.ExcludedOperations.Remove(id);
                else c.ExcludedOperations.Add(id);
        });

    // ── Лист согласования. scope == null — ТП, иначе Id операции с «своей» подписью ──

    private static List<Signature> Signatures(TechProcess p, Guid? scope)
    {
        if (scope is not { } id) return p.Approvals.Default;
        if (!p.Approvals.PerOperation.TryGetValue(id, out var list))
            p.Approvals.PerOperation[id] = list = p.Approvals.Default.Select(Copy).ToList();
        return list;
    }

    private static Signature Copy(Signature s) => new() { Role = s.Role, Name = s.Name, Date = s.Date };

    public static IEditCommand EditSignature(Guid? scope, int index, Action<Signature> change) => Edit("Лист согласования", p =>
    {
        var list = Signatures(p, scope);
        if (index >= 0 && index < list.Count) change(list[index]);
    });

    public static IEditCommand AddRole(Guid? scope, string role) => Edit("Добавить роль", p => Signatures(p, scope).Add(new Signature { Role = role }));

    public static IEditCommand RemoveRole(Guid? scope, int index) => Edit("Удалить роль", p =>
    {
        var list = Signatures(p, scope);
        if (index >= 0 && index < list.Count) list.RemoveAt(index);
    });

    /// <summary>Режим операции: «своя» подпись (копия подписей ТП, если своей ещё нет) или «как в ТП».</summary>
    public static IEditCommand SetOwnApproval(Guid operationId, bool own) => Edit("Подписи операции", p =>
    {
        var op = p.Operations().FirstOrDefault(o => o.Id == operationId);
        if (op is null) return;
        if (own)
        {
            Signatures(p, operationId);
            op.ApprovalOverride = operationId;
        }
        else op.ApprovalOverride = null;
    });

    // ── Слепок ──

    private sealed record Snapshot(CardSet Cards, ApprovalSheet Approvals, Dictionary<Guid, Guid?> Overrides);

    private static string Snap(TechProcess p) => JsonSerializer.Serialize(
        new Snapshot(p.Cards, p.Approvals, p.Operations().ToDictionary(o => o.Id, o => o.ApprovalOverride)), ZitFile.JsonOptions);

    private static void Restore(TechProcess p, string json)
    {
        var s = JsonSerializer.Deserialize<Snapshot>(json, ZitFile.JsonOptions)!;
        p.Cards.MergeOperationCards = s.Cards.MergeOperationCards;
        p.Cards.ContinuousNumbering = s.Cards.ContinuousNumbering;
        p.Cards.FirstPage = s.Cards.FirstPage;
        p.Cards.Cards = s.Cards.Cards;
        p.Approvals.Default = s.Approvals.Default;
        p.Approvals.PerOperation = s.Approvals.PerOperation;
        foreach (var op in p.Operations())
            op.ApprovalOverride = s.Overrides.TryGetValue(op.Id, out var o) ? o : null;
    }

    private sealed class SnapshotCommand(string title, Action<TechProcess> mutate) : IEditCommand
    {
        private string? _before, _after;

        public string Title => title;

        public void Do(TechProcess p)
        {
            if (_after is null)
            {
                _before = Snap(p);
                mutate(p);
                _after = Snap(p);
            }
            else Restore(p, _after);
        }

        public void Undo(TechProcess p) => Restore(p, _before!);
    }
}
