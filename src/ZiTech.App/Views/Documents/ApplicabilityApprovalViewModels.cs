using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Editors;
using ZiTech.Core.Model;
using ZiTech.Documents;

namespace ZiTech.App.Views.Documents;

/// <summary>Матрица «операции × карты» (история 22): флажок — операция попадает в карту.</summary>
public sealed class ApplicabilityViewModel(DocumentViewModel doc) : EditorViewModelBase(doc)
{
    /// <summary>Карты комплекта (столбцы).</summary>
    public IReadOnlyList<CardItemViewModel> Cards => Doc.Process.Cards.Cards.Select((c, i) => new CardItemViewModel(c, i)).ToList();

    /// <summary>Операции ТП (строки): Id и подпись.</summary>
    public IReadOnlyList<(Guid Id, string Label)> Operations =>
        Doc.Process.Operations().Select(o => (o.Id, $"{o.Number} {o.Name}".Trim())).ToList();

    /// <summary>Титульный лист не зависит от операций — его столбец недоступен.</summary>
    public bool CanEdit(Guid cardId) =>
        IsEditable && Doc.Process.Cards.Cards.FirstOrDefault(c => c.Id == cardId)?.FormId != FormIds.TitlePage;

    public bool IsApplicable(Guid cardId, Guid operationId) =>
        Doc.Process.Cards.Cards.FirstOrDefault(c => c.Id == cardId) is { } c && !c.ExcludedOperations.Contains(operationId);

    public void Set(Guid cardId, Guid operationId, bool applicable)
    {
        if (IsApplicable(cardId, operationId) != applicable)
            Doc.Execute(CardSetOps.SetApplicable(cardId, [operationId], applicable));
    }

    /// <summary>Щелчок по заголовку: если на карте есть снятые операции — поставить все, иначе снять все.</summary>
    public void ToggleColumn(Guid cardId)
    {
        var ids = Doc.Process.Operations().Select(o => o.Id).ToList();
        if (ids.Count == 0) return;
        var all = ids.All(id => IsApplicable(cardId, id));
        Doc.Execute(CardSetOps.SetApplicable(cardId, ids, !all));
    }
}

/// <summary>Подпись листа согласования: роль, ФИО, дата.</summary>
public sealed class SignatureRowViewModel(DocumentViewModel doc, Guid? scope, int index) : ObservableObject
{
    private Signature? Sig
    {
        get
        {
            var p = doc.Process;
            var list = scope is { } id ? (p.Approvals.PerOperation.TryGetValue(id, out var l) ? l : null) : p.Approvals.Default;
            return list is not null && index < list.Count ? list[index] : null;
        }
    }

    public bool IsEditable => !doc.IsReadOnly;
    public bool IsCustomRole => Sig is { } s && !ApprovalSheet.DefaultRoles.Contains(s.Role);

    public string Role
    {
        get => Sig?.Role ?? "";
        set
        {
            var v = (value ?? "").Trim();
            if (v.Length > 0 && IsCustomRole && v != Role) doc.Execute(CardSetOps.EditSignature(scope, index, s => s.Role = v));
            else OnPropertyChanged();
        }
    }

    public string Name
    {
        get => Sig?.Name ?? "";
        set { var v = (value ?? "").Trim(); if (v != Name) doc.Execute(CardSetOps.EditSignature(scope, index, s => s.Name = v)); }
    }

    public DateTime? Date
    {
        get => Sig?.Date is { } d ? d.ToDateTime(TimeOnly.MinValue) : null;
        set
        {
            var v = value is { } dt ? DateOnly.FromDateTime(dt) : (DateOnly?)null;
            if (v != Sig?.Date) doc.Execute(CardSetOps.EditSignature(scope, index, s => s.Date = v));
        }
    }

    public void Remove() => doc.Execute(CardSetOps.RemoveRole(scope, index));
    public void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>Один «уровень» листа согласования: ТП или операция.</summary>
public sealed record ApprovalScope(Guid? OperationId, string Label);

/// <summary>Лист согласования (история 23): роли по умолчанию и свои, ФИО, дата; у операции — «как в ТП» или «своя».</summary>
public sealed class ApprovalViewModel : EditorViewModelBase
{
    private Guid? _selectedOp;
    private List<SignatureRowViewModel> _rows = [];
    private Guid? _rowsScope;
    private int _rowsCount = -1;

    public ApprovalViewModel(DocumentViewModel doc) : base(doc) => SyncRows();

    public IReadOnlyList<ApprovalScope> Scopes =>
        [new ApprovalScope(null, "ТП (по умолчанию)"), .. Doc.Process.Operations().Select(o => new ApprovalScope(o.Id, $"{o.Number} {o.Name}".Trim()))];

    public ApprovalScope SelectedScope
    {
        get => Scopes.FirstOrDefault(s => s.OperationId == _selectedOp) ?? Scopes[0];
        set
        {
            _selectedOp = value?.OperationId;
            SyncRows();
            OnPropertyChanged(string.Empty);
        }
    }

    private Operation? Op => _selectedOp is { } id ? Doc.Process.Operations().FirstOrDefault(o => o.Id == id) : null;

    public bool IsOperationScope => Op is not null;

    /// <summary>0 — «Как в ТП», 1 — «Своя».</summary>
    public int ModeIndex
    {
        get => Op?.ApprovalOverride is not null ? 1 : 0;
        set
        {
            if (Op is { } op && (value == 1) != (op.ApprovalOverride is not null))
                Doc.Execute(CardSetOps.SetOwnApproval(op.Id, value == 1));
            else OnPropertyChanged();
        }
    }

    /// <summary>Подписи видны и правятся: у ТП всегда, у операции — только в режиме «Своя».</summary>
    public bool RowsEnabled => IsEditable && (Op is null || Op.ApprovalOverride is not null);

    public IReadOnlyList<SignatureRowViewModel> Rows => _rows;

    /// <summary>Своя роль в конец списка выбранного уровня.</summary>
    public void AddRole(string role = "Новая роль")
    {
        if (RowsEnabled) Doc.Execute(CardSetOps.AddRole(RowScope, role));
    }

    public void Remove(SignatureRowViewModel row)
    {
        if (RowsEnabled && row.IsCustomRole) row.Remove();
    }

    protected override void OnModelChanged()
    {
        if (_selectedOp is not null && Op is null) _selectedOp = null;
        SyncRows();
        base.OnModelChanged();
        foreach (var r in _rows) r.Refresh();
    }

    /// <summary>Чьи подписи показаны: у операции в режиме «Своя» — её собственные, иначе подписи ТП.</summary>
    private Guid? RowScope => Op?.ApprovalOverride is not null ? _selectedOp : null;

    private void SyncRows()
    {
        var p = Doc.Process;
        var scope = RowScope;
        var list = scope is { } id && p.Approvals.PerOperation.TryGetValue(id, out var l) ? l : p.Approvals.Default;
        if (_rowsScope == scope && _rowsCount == list.Count && _rows.Count == list.Count) return;
        _rowsScope = scope;
        _rowsCount = list.Count;
        _rows = Enumerable.Range(0, list.Count).Select(i => new SignatureRowViewModel(Doc, scope, i)).ToList();
    }
}
