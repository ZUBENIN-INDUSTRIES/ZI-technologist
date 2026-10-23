using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZiTech.App.Shell;
using ZiTech.Catalogs;

namespace ZiTech.App.Views.Catalogs;

/// <summary>Раздел (вид) в списке слева.</summary>
public sealed record KindEntry(CatalogKind Kind, string Title);

/// <summary>Узел дерева групп; <see cref="Id"/> = null — корень «Все записи».</summary>
public sealed class GroupNode(long? id, string name)
{
    public long? Id { get; } = id;
    public string Name { get; } = name;
    public ObservableCollection<GroupNode> Children { get; } = [];
    public bool IsExpanded { get; set; } = true;
}

/// <summary>Поле карточки записи.</summary>
public sealed partial class FieldEdit(FieldDef def, string value) : ObservableObject
{
    public FieldDef Def { get; } = def;
    public string Label => Def.Label;
    public bool Multiline => Def.Multiline;

    [ObservableProperty]
    private string _value = value;
}

/// <summary>Окно «Справочники»: разделы, дерево групп, таблица записей, карточка, поиск, импорт/экспорт Excel.</summary>
public sealed partial class CatalogsViewModel : ObservableObject
{
    public const string EmptyHint = "Справочник пуст — добавьте запись или импортируйте из Excel";

    private readonly ICatalogStore _store;
    private readonly IDialogService _dialogs;
    private readonly Func<string, string, string, string?> _prompt;
    private bool _loading;

    /// <param name="prompt">Запрос строки у пользователя (заголовок, подпись, начальное значение); null — отмена.</param>
    public CatalogsViewModel(ICatalogStore store, IDialogService dialogs, Func<string, string, string, string?> prompt)
    {
        _store = store;
        _dialogs = dialogs;
        _prompt = prompt;
        Kinds = CatalogSchema.Kinds.Select(k => new KindEntry(k, CatalogSchema.Title(k))).ToList();
        _selectedKind = Kinds[0];
        Reload();
    }

    public IReadOnlyList<KindEntry> Kinds { get; }
    public ObservableCollection<GroupNode> GroupRoots { get; } = [];
    public ObservableCollection<CatalogItem> Items { get; } = [];
    public ObservableCollection<FieldEdit> EditFields { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CodeLabel), nameof(NameLabel), nameof(Title))]
    private KindEntry _selectedKind;

    [ObservableProperty] private GroupNode? _selectedGroup;
    [ObservableProperty] private string _searchText = "";
    [ObservableProperty] private CatalogItem? _selectedItem;

    [ObservableProperty] private string _editCode = "";
    [ObservableProperty] private string _editName = "";

    /// <summary>Карточка открыта: выбрана запись или заведён черновик новой.</summary>
    [ObservableProperty] private bool _hasEdit;

    /// <summary>Раздел вообще без записей — показывается подсказка.</summary>
    [ObservableProperty] private bool _isEmpty;

    [ObservableProperty] private string _status = "";

    private bool _isNew;

    public string Title => SelectedKind.Title;
    public string CodeLabel => CatalogSchema.CodeLabel(SelectedKind.Kind);
    public string NameLabel => CatalogSchema.NameLabel(SelectedKind.Kind);
    public string EmptyText => EmptyHint;

    partial void OnSelectedKindChanged(KindEntry value) { SearchText = ""; Reload(); }
    partial void OnSelectedGroupChanged(GroupNode? value) { if (!_loading) ReloadItems(); }
    partial void OnSearchTextChanged(string value) { if (!_loading) ReloadItems(); }

    partial void OnSelectedItemChanged(CatalogItem? value)
    {
        if (_loading) return;
        if (value is null) { CloseCard(); return; }
        OpenCard(value);
    }

    // ── Загрузка ──

    /// <summary>Перечитать группы и записи текущего раздела.</summary>
    public void Reload()
    {
        _loading = true;
        try
        {
            var keep = SelectedGroup?.Id;
            BuildTree(keep);
            CloseCard();
        }
        finally { _loading = false; }
        ReloadItems();
    }

    private void BuildTree(long? selectId)
    {
        GroupRoots.Clear();
        var root = new GroupNode(null, "Все записи");
        GroupRoots.Add(root);
        var groups = _store.Groups(SelectedKind.Kind);
        var nodes = groups.ToDictionary(g => g.Id, g => new GroupNode(g.Id, g.Name));
        foreach (var g in groups)
            (g.ParentId is { } p && nodes.TryGetValue(p, out var parent) ? parent : root).Children.Add(nodes[g.Id]);
        SelectedGroup = selectId is { } id && nodes.TryGetValue(id, out var n) ? n : root;
    }

    private void ReloadItems()
    {
        var keepId = SelectedItem?.Id;
        _loading = true;
        try
        {
            Items.Clear();
            foreach (var i in _store.Search(SelectedKind.Kind, SearchText, 1000, SelectedGroup?.Id)) Items.Add(i);
            IsEmpty = _store.Count(SelectedKind.Kind) == 0;
            Status = IsEmpty ? "" : $"Показано: {Items.Count}";
            SelectedItem = keepId is { } k ? Items.FirstOrDefault(i => i.Id == k) : null;
            if (SelectedItem is null && !_isNew) CloseCard();
        }
        finally { _loading = false; }
    }

    // ── Карточка ──

    private void OpenCard(CatalogItem item)
    {
        _isNew = false;
        EditCode = item.Code;
        EditName = item.Name;
        FillFields(item.Fields);
        HasEdit = true;
    }

    private void CloseCard()
    {
        _isNew = false;
        EditCode = EditName = "";
        EditFields.Clear();
        HasEdit = false;
    }

    private void FillFields(IReadOnlyDictionary<string, string> values)
    {
        EditFields.Clear();
        foreach (var def in CatalogSchema.Fields(SelectedKind.Kind))
            EditFields.Add(new FieldEdit(def, values.TryGetValue(def.Key, out var v) ? v : ""));
    }

    // ── Команды ──

    /// <summary>Новая запись: пустая карточка; сохраняется кнопкой «Сохранить».</summary>
    [RelayCommand]
    public void AddItem()
    {
        _loading = true;
        SelectedItem = null;
        _loading = false;
        _isNew = true;
        EditCode = EditName = "";
        FillFields(new Dictionary<string, string>());
        HasEdit = true;
    }

    [RelayCommand]
    public void SaveItem()
    {
        if (!HasEdit) return;
        var name = EditName.Trim();
        if (name.Length == 0) { _dialogs.Error($"Заполните поле «{NameLabel}»."); return; }
        var fields = EditFields.Where(f => !string.IsNullOrWhiteSpace(f.Value)).ToDictionary(f => f.Def.Key, f => f.Value.Trim());
        var saved = _isNew || SelectedItem is null
            ? _store.Save(new CatalogItem(0, SelectedKind.Kind, SelectedGroup?.Id, EditCode.Trim(), name, fields))
            : _store.Save(SelectedItem with { Code = EditCode.Trim(), Name = name, Fields = fields });
        _isNew = false;
        ReloadItems();
        _loading = true;
        SelectedItem = Items.FirstOrDefault(i => i.Id == saved.Id);
        _loading = false;
        if (SelectedItem is null) CloseCard();
    }

    [RelayCommand]
    public void DeleteItem()
    {
        if (SelectedItem is not { } item) { CloseCard(); return; }
        if (!_dialogs.Confirm($"Удалить запись «{item.Name}»?", "Справочники")) return;
        _store.Delete(item.Id);
        CloseCard();
        ReloadItems();
    }

    [RelayCommand]
    public void AddGroup()
    {
        var name = _prompt("Новая группа", "Название группы", "")?.Trim();
        if (string.IsNullOrEmpty(name)) return;
        var parent = SelectedGroup?.Id;
        var g = _store.SaveGroup(new CatalogGroup(0, SelectedKind.Kind, parent, name));
        SelectGroupAfterReload(g.Id);
    }

    [RelayCommand]
    public void RenameGroup()
    {
        if (SelectedGroup is not { Id: { } id } node) return;
        var name = _prompt("Переименовать группу", "Название группы", node.Name)?.Trim();
        if (string.IsNullOrEmpty(name)) return;
        var cur = _store.Groups(SelectedKind.Kind).First(g => g.Id == id);
        _store.SaveGroup(cur with { Name = name });
        SelectGroupAfterReload(id);
    }

    [RelayCommand]
    public void DeleteGroup()
    {
        if (SelectedGroup is not { Id: { } id } node) return;
        if (!_dialogs.Confirm($"Удалить группу «{node.Name}» со вложенными? Записи останутся в родительской группе.", "Справочники")) return;
        _store.DeleteGroup(id);
        SelectGroupAfterReload(null);
    }

    private void SelectGroupAfterReload(long? id)
    {
        _loading = true;
        try { BuildTree(id); CloseCard(); }
        finally { _loading = false; }
        ReloadItems();
    }

    [RelayCommand]
    public void ImportExcel()
    {
        var path = _dialogs.OpenFile("Excel (*.xlsx)|*.xlsx");
        if (path is null) return;
        var report = CatalogExcel.Import(_store, SelectedKind.Kind, path);
        Reload();
        var text = $"Импортировано записей: {report.Imported}.";
        if (report.Errors.Count == 0) { _dialogs.Info(text, "Импорт справочника"); return; }
        const int shown = 15;
        var lines = string.Join('\n', report.Errors.Take(shown));
        var more = report.Errors.Count > shown ? $"\n…и ещё {report.Errors.Count - shown}" : "";
        _dialogs.Info($"{text}\nПропущено строк: {report.Errors.Count}.\n\n{lines}{more}", "Импорт справочника");
    }

    [RelayCommand]
    public void ExportExcel()
    {
        var path = _dialogs.SaveFile("Excel (*.xlsx)|*.xlsx", SelectedKind.Title + ".xlsx");
        if (path is null) return;
        TryWrite(() => CatalogExcel.Export(_store, SelectedKind.Kind, path), path);
    }

    [RelayCommand]
    public void ExportTemplate()
    {
        var path = _dialogs.SaveFile("Excel (*.xlsx)|*.xlsx", SelectedKind.Title + " — шаблон.xlsx");
        if (path is null) return;
        TryWrite(() => CatalogExcel.ExportTemplate(SelectedKind.Kind, path), path);
    }

    private void TryWrite(Action write, string path)
    {
        try { write(); Status = $"Сохранено: {Path.GetFileName(path)}"; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _dialogs.Error($"Не удалось записать файл: {e.Message}");
        }
    }
}
