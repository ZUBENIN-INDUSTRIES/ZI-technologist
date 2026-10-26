using System.Windows;

namespace ZiTech.App.UI.Autocomplete;

/// <summary>
/// Автодополнение поля по ключу: <c>Autocomplete.Field="operation.name"</c>. Здесь — только объявление свойства
/// (ключ поля = <c>FieldKeys</c>); список подсказок и выбор из него добавляет таск автодополнения.
/// </summary>
public static class Autocomplete
{
    public static readonly DependencyProperty FieldProperty =
        DependencyProperty.RegisterAttached("Field", typeof(string), typeof(Autocomplete), new PropertyMetadata(null));

    public static string? GetField(DependencyObject o) => (string?)o.GetValue(FieldProperty);
    public static void SetField(DependencyObject o, string? value) => o.SetValue(FieldProperty, value);
}
