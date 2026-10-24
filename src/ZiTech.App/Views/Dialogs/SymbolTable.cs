using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZiTech.Storage;

namespace ZiTech.App.Views.Dialogs;

/// <summary>Избранные спецсимволы (8 ячеек), хранятся в настройках программы.</summary>
public sealed class SymbolFavorites(AppSettings settings)
{
    public const string Key = "text.symbolFavorites";
    public const int Capacity = 8;
    private static readonly string[] Defaults = ["⌀", "±", "°", "×", "≤", "≥", "~", "∠"];

    public IReadOnlyList<string> Items
    {
        get
        {
            if (!settings.Extra.TryGetValue(Key, out var s) || string.IsNullOrEmpty(s)) return Defaults;
            return s.Split('\u001F', StringSplitOptions.RemoveEmptyEntries).Take(Capacity).ToList();
        }
    }

    /// <summary>Добавить в начало избранного (без повторов, не больше 8) и сохранить настройки.</summary>
    public void Add(string symbol)
    {
        var list = Items.Where(x => x != symbol).Prepend(symbol).Take(Capacity).ToList();
        settings.Extra[Key] = string.Join('\u001F', list);
        try { settings.Save(); }
        catch (Exception) { /* избранное — удобство; ошибка записи настроек не мешает вставке */ }
    }
}

/// <summary>Таблица символов: группы Unicode-знаков, крупный просмотр, избранное, «Закрыть после выбора».</summary>
public sealed partial class SymbolTableViewModel : ObservableObject
{
    private readonly SymbolFavorites _favorites;

    public SymbolTableViewModel(SymbolFavorites favorites)
    {
        _favorites = favorites;
        Favorites = new ObservableCollection<string>(favorites.Items);
        _selected = Favorites.FirstOrDefault() ?? "⌀";
    }

    public sealed record Group(string Title, IReadOnlyList<string> Symbols);

    private static IReadOnlyList<string> Chars(string s) =>
        System.Globalization.StringInfo.GetTextElementEnumerator(s) is var e
            ? Enumerate(e).Where(x => !string.IsNullOrWhiteSpace(x)).ToList() : [];

    private static IEnumerable<string> Enumerate(System.Globalization.TextElementEnumerator e)
    {
        while (e.MoveNext()) yield return e.GetTextElement();
    }

    public static IReadOnlyList<Group> Groups { get; } =
    [
        new("Размеры и допуски", Chars("⌀±∓×°′″≈≠≤≥~∼≅≙∞√∠∢⊥∥‖⌒⌓○◎⌭⌖⏤⏥⌯↗⌰□▭ⓂⓅ")),
        new("Математика", Chars("+−·÷=<>∑∏∫∂∆∇∈∉∩∪⊂⊃∀∃¬∧∨⇒⇔→←↑↓↔‰%²³¹½¼¾⅓⅔")),
        new("Греческие", Chars("αβγδεζηθικλμνξοπρστυφχψωΑΒΓΔΕΖΗΘΙΚΛΜΝΞΟΠΡΣΤΥΦΧΨΩ")),
        new("Прочие", Chars("§№©®™•…«»„“”‹›†‡¶①②③④⑤⑥⑦⑧⑨⑩⑪⑫⑬⑭⑮⑯⑰⑱⑲⑳")),
    ];

    public ObservableCollection<string> Favorites { get; }

    [ObservableProperty] private string _selected;
    [ObservableProperty] private bool _closeAfterSelect = true;

    /// <summary>Код выбранного символа (U+2300).</summary>
    public string Code => string.Join(" ", Selected.EnumerateRunes().Select(r => $"U+{r.Value:X4}"));

    partial void OnSelectedChanged(string value) => OnPropertyChanged(nameof(Code));

    [RelayCommand]
    private void AddFavorite()
    {
        _favorites.Add(Selected);
        Favorites.Clear();
        foreach (var f in _favorites.Items) Favorites.Add(f);
    }
}
