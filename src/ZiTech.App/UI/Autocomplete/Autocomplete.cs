using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Catalogs;
using ZiTech.Catalogs;

namespace ZiTech.App.UI.Autocomplete;

/// <summary>Где вводят: документ и объект поля (операция, исполнитель, станок…) — для советов и заполнения связанных полей.</summary>
public sealed record AutocompleteScope(DocumentViewModel? Document, object? Target);

/// <summary>
/// Автодополнение поля по ключу: <c>Autocomplete.Field="operation.name"</c> (ключ — из <see cref="FieldKeys"/>).
/// Под полем выпадает список с первой буквы и по Ctrl+Space; ↑↓ — выбор, Enter/Tab — принять, Esc — закрыть, F2 — окно
/// справочника. Работает на <see cref="TextBox"/> и на редактируемом <see cref="ComboBox"/> (через его поле ввода).
/// Объект и документ задаёт <see cref="ScopeProperty"/> (наследуется вниз по дереву).
/// </summary>
public static class Autocomplete
{
    public static readonly DependencyProperty FieldProperty =
        DependencyProperty.RegisterAttached("Field", typeof(string), typeof(Autocomplete), new PropertyMetadata(null, OnFieldChanged));

    public static readonly DependencyProperty ScopeProperty =
        DependencyProperty.RegisterAttached("Scope", typeof(AutocompleteScope), typeof(Autocomplete),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits));

    private static readonly DependencyProperty ControllerProperty =
        DependencyProperty.RegisterAttached("Controller", typeof(AutocompleteController), typeof(Autocomplete));

    /// <summary>Строка принята (текст в поле уже стоит): хозяин поля фиксирует значение.</summary>
    public static readonly RoutedEvent AcceptedEvent =
        EventManager.RegisterRoutedEvent("Accepted", RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(Autocomplete));

    /// <summary>Аргументы <see cref="AcceptedEvent"/>: <see cref="Applied"/> — связанные поля уже заполнены в модели.</summary>
    public sealed class AcceptedEventArgs(object source, bool applied) : RoutedEventArgs(AcceptedEvent, source)
    {
        public bool Applied { get; } = applied;
    }

    /// <summary>F2: хозяин поля может выбрать из справочника сам (и пометить событие обработанным).</summary>
    public static readonly RoutedEvent CatalogRequestedEvent =
        EventManager.RegisterRoutedEvent("CatalogRequested", RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(Autocomplete));

    private static Host? _host;

    public static string? GetField(DependencyObject o) => (string?)o.GetValue(FieldProperty);
    public static void SetField(DependencyObject o, string? value) => o.SetValue(FieldProperty, value);
    public static AutocompleteScope? GetScope(DependencyObject o) => (AutocompleteScope?)o.GetValue(ScopeProperty);
    public static void SetScope(DependencyObject o, AutocompleteScope? value) => o.SetValue(ScopeProperty, value);

    /// <summary>Контроллер поля (список, клавиши); null — автодополнение не подключено.</summary>
    public static AutocompleteController? ControllerOf(DependencyObject box) => (AutocompleteController?)box.GetValue(ControllerProperty);

    /// <summary>Службы автодополнения — вызывается при старте программы после построения контейнера.</summary>
    public static void Use(IServiceProvider? services) => _host = services is null ? null : new Host(
        services.GetService<ISuggestionService>(),
        services.GetServices<ISuggestionApplier>().ToList(),
        services.GetService<FieldHistory>(),
        services.GetService<ICatalogPicker>(),
        services.GetService<IStandardCatalog>());

    internal static Host? Current => _host;

    /// <summary>Службы, нужные полям.</summary>
    internal sealed record Host(ISuggestionService? Suggestions, IReadOnlyList<ISuggestionApplier> Appliers, FieldHistory? History,
        ICatalogPicker? Picker, IStandardCatalog? Standard);

    /// <summary>
    /// Применить выбранную строку: у записи справочника связанные поля заполняются одной командой (setText не зовётся —
    /// заполнитель пишет и само поле); иначе (строка из ТП, из истории, нет объекта) вызывается только
    /// <paramref name="setText"/> с текстом строки. true — заполнены связанные поля.
    /// </summary>
    public static bool Apply(string fieldKey, AutocompleteScope? scope, Suggestion s, Action<string> setText)
    {
        if (scope is { Document: { } doc, Target: { } target } && s.Item is not null &&
            (_host?.Appliers ?? DefaultAppliers).LastOrDefault(a => a.CanApply(fieldKey)) is { } applier)
        {
            applier.Apply(fieldKey, target, s, doc);
            return true;
        }
        setText(s.Text);
        return false;
    }

    /// <summary>Заполнители без служб (до <see cref="Use"/>): связанные поля берутся только из выбранной записи.</summary>
    private static readonly IReadOnlyList<ISuggestionApplier> DefaultAppliers =
        [new OperationApplier(null, null), new EquipmentApplier(), new WorkerApplier(), new ToolingApplier(), new MaterialApplier()];

    /// <summary>Строка списка из записи справочника (выбор в окне F2): текст поля — название, код или поле записи.</summary>
    public static Suggestion SuggestionFor(string fieldKey, CatalogItem item)
    {
        var field = FieldKeys.CatalogField(fieldKey);
        var text = field is null ? item.Name
            : field == FieldKeys.CodeField ? item.Code
            : item.Fields.TryGetValue(field, out var v) ? v : item.Name;
        return new Suggestion(text, string.IsNullOrWhiteSpace(item.Code) ? null : item.Code, null,
            item.IsStandard ? SuggestionSource.Standard : SuggestionSource.Mine, item);
    }

    private static void OnFieldChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is not string || d.GetValue(ControllerProperty) is not null) return;
        switch (d)
        {
            case TextBox box:
                d.SetValue(ControllerProperty, new AutocompleteController(box));
                break;
            case ComboBox { IsEditable: true } cb:
                void Attach()
                {
                    cb.ApplyTemplate();
                    if (cb.Template?.FindName("PART_EditableTextBox", cb) is TextBox inner && d.GetValue(ControllerProperty) is null)
                        d.SetValue(ControllerProperty, new AutocompleteController(inner, () => GetField(cb)));
                }
                if (cb.IsLoaded) Attach();
                else cb.Loaded += (_, _) => Attach();
                break;
        }
    }
}
