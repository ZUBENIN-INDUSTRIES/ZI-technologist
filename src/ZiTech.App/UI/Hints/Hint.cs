using System.Windows;

namespace ZiTech.App.UI.Hints;

/// <summary>
/// Подсказка по ключу: <c>Hint.Key="operation.code"</c>. Здесь — только объявление свойства
/// (ключ поля = <c>FieldKeys</c>); показ подсказки, тексты и AutomationId добавляет таск подсказок.
/// </summary>
public static class Hint
{
    public static readonly DependencyProperty KeyProperty =
        DependencyProperty.RegisterAttached("Key", typeof(string), typeof(Hint), new PropertyMetadata(null));

    public static string? GetKey(DependencyObject o) => (string?)o.GetValue(KeyProperty);
    public static void SetKey(DependencyObject o, string? value) => o.SetValue(KeyProperty, value);
}
