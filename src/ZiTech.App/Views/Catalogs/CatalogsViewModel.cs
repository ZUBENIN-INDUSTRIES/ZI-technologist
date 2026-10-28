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

    /// <summary>Узел стандартной ветки (корень «Стандартные» и его группы).</summary>
    public bool IsStandard { get; init; }
}

/// <summary>Поле карточки записи.</summary>
public sealed partial class FieldEdit(FieldDef def, string value) : ObservableObject
{
    public FieldDef Def { get; } = def;
    public string Label => Def.Label;

    /// <summary>Ключ поля для подсказок и автодополнения: <c>catalog.{вид}.{поле}</c>.</summary>
    public string FieldKey { get; init; } = "catalog." + def.Key;
    public bool Multiline => Def.Multiline;

    [ObservableProperty]
    private string _value = value;
}

/// <summary>Окно «Справочники»: разделы, дерево групп, таблица записей, карточка, поиск, импорт/экспорт Excel.</summary>
public sealed partial class CatalogsViewModel : ObservableObject
{
    public const string StandardRootTitle = "Стандартные (только чтение)";
    public const string EmptyHint = "Справочник пуст — добавьте запись или импортируйте из Excel";

    private readonly ICatalogStore _store;
    private readonly IStandardCatalog? _standard;
    private readonly IDialogService _dialogs;
    private readonly Func<string, string, string, string?> _prompt;
    private bool _loading;

    /// <param name="prompt">Запрос строки у пользователя (заголовок, подпись, начальное значение); null — отмена.</param>
    public CatalogsViewModel(ICatalogStore store, IDialogService dialogs, Func<string, string, string, string?> prompt, IStandardCatalog? standard = null)
    {
        _store = store;
        _standard = standard;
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
    [NotifyPropertyChangedFor(nameof(CodeLabel), nameof(NameLabel), nameof(Title), nameof(CodeFieldKey), nameof(NameFieldKey))]
    private KindEntry _selectedKind;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStandardBranch), nameof(CanEdit), nameof(IsCardReadOnly), nameof(StandardNote))]
    [NotifyCanExecuteChangedFor(nameof(AddItemCommand), nameof(SaveItemCommand), nameof(DeleteItemCommand), nameof(AddGroupCommand),
        nameof(RenameGroupCommand), nameof(DeleteGroupCommand), nameof(ImportExcelCommand), nameof(CopyToMineCommand))]
    private GroupNode? _selectedGroup;
    [ObservableProperty] private string _searchText = "";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStandardRecord), nameof(IsCardReadOnly), nameof(StandardNote))]
    [NotifyCanExecuteChangedFor(nameof(CopyToMineCommand), nameof(SaveItemCommand), nameof(DeleteItemCommand))]
    private CatalogItem? _selectedItem;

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
    public string CodeFieldKey => $"catalog.{SelectedKind.Kind}.code";
    public string NameFieldKey => $"catalog.{SelectedKind.Kind}.name";
    public string NameLabel => CatalogSchema.NameLabel(SelectedKind.Kind);
    public string EmptyText => EmptyHint;

    /// <summary>Выбрана ветка «Стандартные (только чтение)»: правка, удаление, импорт недоступны.</summary>
    public bool IsStandardBranch => SelectedGroup?.IsStandard == true;
    public bool CanEdit => !IsStandardBranch;

    /// <summary>Выбрана стандартная запись (в ветке «Стандартные» или среди «Все записи») — только чтение.</summary>
    public bool IsStandardRecord => SelectedItem is { IsStandard: true };

    /// <summary>Своя запись или черновик новой — можно сохранить и удалить.</summary>
    private bool CanEditRecord => CanEdit && !IsStandardRecord;
    public bool IsCardReadOnly => IsStandardBranch || IsStandardRecord;

    /// <summary>Пояснение под карточкой стандартной записи (источник набора).</summary>
    public string StandardNote => IsCardReadOnly
        ? "Стандартная запись — только чтение. " + (_standard?.SourceOf(SelectedKind.Kind) is { Length: > 0 } src ? "Источник: " + src + ". " : "") + "Чтобы править, скопируйте её в «Мои»."
        : "";

    private bool CanCopyToMine => SelectedItem is { IsStandard: true };

    /// <summary>
    /// «Копировать в Мои»: стандартная запись (с полями и группой) становится своей и открывается для правки. Такая же
    /// своя запись (код и наименование) уже есть — открывается она, дубль не создаётся.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanCopyToMine))]
    public void CopyToMine()
    {
        if (!CanCopyToMine || SelectedItem is not { } source) return;
        var kind = SelectedKind.Kind;
        var existing = _store.Search(kind, source.Name, 1000).FirstOrDefault(i =>
            CatalogText.Normalize(i.Name) == CatalogText.Normalize(source.Name) && CatalogText.Normalize(i.Code) == CatalogText.Normalize(source.Code));
        var saved = existing ?? _store.Save(new CatalogItem(0, kind, MineGroupFor(source), source.Code, source.Name, new Dictionary<string, string>(source.Fields)));
        _loading = true;
        try { BuildTree(saved.GroupId); CloseCard(); }
        finally { _loading = false; }
        ReloadItems();
        _loading = true;
        SelectedItem = Items.FirstOrDefault(i => i.Id == saved.Id);
        _loading = false;
        if (SelectedItem is { } item) OpenCard(item);
        Status = existing is null ? $"«{saved.Name}» скопировано в «Мои»." : $"«{saved.Name}» уже есть в «Мои».";
    }

    /// <summary>Группа «Мои» с тем же путём названий, что у стандартной записи.</summary>
    private long? MineGroupFor(CatalogItem source)
    {
        if (_standard is null || source.GroupId is not { } gid) return null;
        var groups = _standard.Groups(source.Kind).ToDictionary(g => g.Id);
        var names = new List<string>();
        for (var cur = groups.GetValueOrDefault(gid); cur is not null; cur = cur.ParentId is { } p ? groups.GetValueOrDefault(p) : null)
            names.Insert(0, cur.Name);
        return names.Count == 0 ? null : _store.EnsureGroupPath(source.Kind, string.Join('/', names));
    }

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

        // Стандартный слой — отдельная ветка рядом с «Мои»: те же группы по виду, правка недоступна.
        if (_standard is { } std && std.Count(SelectedKind.Kind) > 0)
        {
            var standardRoot = new GroupNode(null, StandardRootTitle) { IsStandard = true, IsExpanded = false };
            GroupRoots.Add(standardRoot);
            var sgroups = std.Groups(SelectedKind.Kind);
            var snodes = sgroups.ToDictionary(g => g.Id, g => new GroupNode(g.Id, g.Name) { IsStandard = true, IsExpanded = false });
            foreach (var g in sgroups)
                (g.ParentId is { } p && snodes.TryGetValue(p, out var parent) ? parent : standardRoot).Children.Add(snodes[g.Id]);
            foreach (var (id, node) in snodes) nodes[id] = node;
        }
        SelectedGroup = selectId is { } id2 && nodes.TryGetValue(id2, out var n) ? n : root;
    }

    private void ReloadItems()
    {
        var keepId = SelectedItem?.Id;
        _loading = true;
        try
        {
            Items.Clear();
            if (SelectedGroup is { IsStandard: true } sg && _standard is { } std)
            {
                foreach (var i in std.Search(SelectedKind.Kind, SearchText, 1000, sg.Id)) Items.Add(i);
                IsEmpty = false;
                Status = $"Стандартные: {Items.Count}" + (std.SourceOf(SelectedKind.Kind) is { Length: > 0 } src ? " · " + src : "");
            }
            else if (SelectedGroup is { Id: null } && _standard is { } all)
            {
                // «Все записи»: сначала «Мои», затем стандартные (с меткой «Стандарт», только чтение).
                foreach (var i in _store.Search(SelectedKind.Kind, SearchText, 1000)) Items.Add(i);
                var mine = Items.Count;
                foreach (var i in all.Search(SelectedKind.Kind, SearchText, 1000)) Items.Add(i);
                IsEmpty = _store.Count(SelectedKind.Kind) == 0 && all.Count(SelectedKind.Kind) == 0;
                Status = IsEmpty ? "" : $"Показано: {Items.Count} · Мои: {mine} · Стандарт: {Items.Count - mine}";
            }
            else
            {
                foreach (var i in _store.Search(SelectedKind.Kind, SearchText, 1000, SelectedGroup?.Id)) Items.Add(i);
                IsEmpty = _store.Count(SelectedKind.Kind) == 0;
                Status = IsEmpty ? "" : $"Показано: {Items.Count}";
            }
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
            EditFields.Add(new FieldEdit(def, values.TryGetValue(def.Key, out var v) ? v : "") { FieldKey = $"catalog.{SelectedKind.Kind}.{def.Key}" });
    }

    // ── Команды ──

    /// <summary>Новая запись: пустая карточка; сохраняется кнопкой «Сохранить».</summary>
    [RelayCommand(CanExecute = nameof(CanEdit))]
    public void AddItem()
    {
        if (IsStandardBranch) return;
        _loading = true;
        SelectedItem = null;
        _loading = false;
        _isNew = true;
        EditCode = EditName = "";
        FillFields(new Dictionary<string, string>());
        HasEdit = true;
    }

    [RelayCommand(CanExecute = nameof(CanEditRecord))]
    public void SaveItem()
    {
        if (!HasEdit || !CanEditRecord) return;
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

    [RelayCommand(CanExecute = nameof(CanEditRecord))]
    public void DeleteItem()
    {
        if (!CanEditRecord) return;
        if (SelectedItem is not { } item) { CloseCard(); return; }
        if (!_dialogs.Confirm($"Удалить запись «{item.Name}»?", "Справочники")) return;
        _store.Delete(item.Id);
        CloseCard();
        ReloadItems();
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    public void AddGroup()
    {
        if (IsStandardBranch) return;
        var name = _prompt("Новая группа", "Название группы", "")?.Trim();
        if (string.IsNullOrEmpty(name)) return;
        var parent = SelectedGroup?.Id;
        var g = _store.SaveGroup(new CatalogGroup(0, SelectedKind.Kind, parent, name));
        SelectGroupAfterReload(g.Id);
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    public void RenameGroup()
    {
        if (IsStandardBranch) return;
        if (SelectedGroup is not { Id: { } id } node) return;
        var name = _prompt("Переименовать группу", "Название группы", node.Name)?.Trim();
        if (string.IsNullOrEmpty(name)) return;
        var cur = _store.Groups(SelectedKind.Kind).First(g => g.Id == id);
        _store.SaveGroup(cur with { Name = name });
        SelectGroupAfterReload(id);
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    public void DeleteGroup()
    {
        if (IsStandardBranch) return;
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

    [RelayCommand(CanExecute = nameof(CanEdit))]
    public void ImportExcel()
    {
        if (IsStandardBranch) return;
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
