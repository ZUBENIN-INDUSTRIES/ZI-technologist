using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;

namespace ZiTech.App.UI.Controls;

/// <summary>
/// Обязательное поле: <c>c:Required.IsRequired="True"</c> на <see cref="TextBox"/> (в том числе <c>ui:TextBox</c>) или
/// <see cref="ComboBox"/> или <see cref="RichTextBox"/>. Пока текст пуст, <see cref="IsMissingProperty"/> = true — стиль поля (<c>ZsInput</c> и
/// неявные стили полей) рисует рамку <c>Zs.Warning</c>, а шаблон поля — пометку «обязательно» внутри справа поверх
/// пустого места: раскладка не сдвигается.
/// </summary>
public static class Required
{
    /// <summary>Текст пометки внутри пустого обязательного поля.</summary>
    public const string MarkText = "обязательно";

    public static readonly DependencyProperty IsRequiredProperty = DependencyProperty.RegisterAttached(
        "IsRequired", typeof(bool), typeof(Required), new PropertyMetadata(false, OnIsRequiredChanged));

    private static readonly DependencyPropertyKey IsMissingKey = DependencyProperty.RegisterAttachedReadOnly(
        "IsMissing", typeof(bool), typeof(Required), new PropertyMetadata(false));

    /// <summary>Поле обязательное и его текст пуст (только пробелы — тоже пуст).</summary>
    public static readonly DependencyProperty IsMissingProperty = IsMissingKey.DependencyProperty;

    public static bool GetIsRequired(DependencyObject d) => (bool)d.GetValue(IsRequiredProperty);
    public static void SetIsRequired(DependencyObject d, bool value) => d.SetValue(IsRequiredProperty, value);
    public static bool GetIsMissing(DependencyObject d) => (bool)d.GetValue(IsMissingProperty);

    /// <summary>Размер шрифта пометки: на 1 меньше шрифта поля.</summary>
    public static IValueConverter SmallerFont { get; } = new FontDelta(-1);

    private static void OnIsRequiredChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        switch (d)
        {
            case TextBox box:
                box.TextChanged -= OnTextChanged;
                if (e.NewValue is true) box.TextChanged += OnTextChanged;
                break;
            case RichTextBox rich:
                rich.TextChanged -= OnTextChanged;
                if (e.NewValue is true) rich.TextChanged += OnTextChanged;
                break;
            case ComboBox combo:
                combo.SelectionChanged -= OnSelectionChanged;
                combo.RemoveHandler(TextBoxBase.TextChangedEvent, (TextChangedEventHandler)OnTextChanged);
                if (e.NewValue is true)
                {
                    combo.SelectionChanged += OnSelectionChanged;
                    combo.AddHandler(TextBoxBase.TextChangedEvent, (TextChangedEventHandler)OnTextChanged);
                }
                break;
        }
        Update(d);
    }

    private static void OnTextChanged(object sender, TextChangedEventArgs e) => Update((DependencyObject)sender);

    private static void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Текст ComboBox обновляется после SelectionChanged — проверить, когда он уже новый.
        var combo = (ComboBox)sender;
        combo.Dispatcher.BeginInvoke(() => Update(combo), System.Windows.Threading.DispatcherPriority.DataBind);
    }

    /// <summary>Пересчитать «пусто» (после смены документа <see cref="RichTextBox"/>).</summary>
    public static void Refresh(DependencyObject d) => Update(d);

    private static void Update(DependencyObject d)
    {
        if (d is RichTextBox rtb)
        {
            // Объект в тексте (размер, шероховатость) — не пустота, даже если видимого текста нет.
            var empty = string.IsNullOrWhiteSpace(new TextRange(rtb.Document.ContentStart, rtb.Document.ContentEnd).Text)
                && !rtb.Document.Blocks.OfType<Paragraph>().SelectMany(p => p.Inlines).OfType<InlineUIContainer>().Any();
            if (GetIsRequired(d) && empty) d.SetValue(IsMissingKey, true);
            else d.ClearValue(IsMissingKey);
            return;
        }
        var text = d switch
        {
            TextBox box => box.Text,
            ComboBox combo => combo.IsEditable ? combo.Text : combo.SelectedItem is null ? "" : combo.Text is { Length: > 0 } t ? t : combo.SelectedItem.ToString(),
            _ => null,
        };
        var missing = GetIsRequired(d) && string.IsNullOrWhiteSpace(text);
        if (missing) d.SetValue(IsMissingKey, true);
        else d.ClearValue(IsMissingKey);
    }

    private sealed class FontDelta(double delta) : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            value is double size ? Math.Max(1, size + delta) : DependencyProperty.UnsetValue;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
