using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using ZiTech.App.ViewModels;
using ZiTech.Core.Editing;

namespace ZiTech.App.Views.Editors;

/// <summary>
/// Основа ViewModel-ей редакторов: правка поля — команда <see cref="ProcessOps.SetProperty(object, string, object?)"/>
/// через <see cref="DocumentViewModel.Execute"/> (отменяема); после любой правки/отмены — перечитать всё
/// (<see cref="DocumentViewModel.Changed"/>). Освобождается оболочкой при смене выбранного объекта.
/// </summary>
public abstract class EditorViewModelBase : ObservableObject, IDisposable
{
    protected EditorViewModelBase(DocumentViewModel doc)
    {
        Doc = doc;
        Doc.Changed += OnDocChanged;
        Doc.PropertyChanged += OnDocPropertyChanged;
    }

    protected DocumentViewModel Doc { get; }

    public bool IsReadOnly => Doc.IsReadOnly;
    public bool IsEditable => !Doc.IsReadOnly;

    /// <summary>Модель изменилась — перечитать поля.</summary>
    protected virtual void OnModelChanged() => OnPropertyChanged(string.Empty);

    private void OnDocChanged(object? sender, EventArgs e) => OnModelChanged();

    private void OnDocPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DocumentViewModel.IsReadOnly))
        {
            OnPropertyChanged(nameof(IsReadOnly));
            OnPropertyChanged(nameof(IsEditable));
        }
    }

    /// <summary>Записать значение свойства модели командой; без изменения — ничего; правка не принята — поле вернётся.</summary>
    protected void Set(object target, string property, object? value)
    {
        var current = target.GetType().GetProperty(property)!.GetValue(target);
        if (Equals(current, value)) return;
        if (!Doc.Execute(ProcessOps.SetProperty(target, property, value))) OnPropertyChanged(string.Empty);
    }

    /// <summary>Текстовое поле (null → пустая строка, пробелы по краям обрезаются).</summary>
    protected void SetText(object target, string property, string? value) => Set(target, property, (value ?? "").Trim());

    /// <summary>Числовое поле с пустым значением (<c>double?</c>); неверное число — поле вернётся.</summary>
    protected void SetNullableNumber(object target, string property, string? text)
    {
        if (Numbers.TryParse(text, out var v)) Set(target, property, v);
        else OnPropertyChanged(string.Empty);
    }

    /// <summary>Обязательное число (<c>double</c>); пусто или неверно — поле вернётся.</summary>
    protected void SetNumber(object target, string property, string? text)
    {
        if (Numbers.TryParse(text, out var v) && v is { } d) Set(target, property, d);
        else OnPropertyChanged(string.Empty);
    }

    /// <summary>Целое ≥ <paramref name="min"/>; неверно — поле вернётся.</summary>
    protected void SetInt(object target, string property, string? text, int min = 0)
    {
        if (int.TryParse((text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && v >= min) Set(target, property, v);
        else OnPropertyChanged(string.Empty);
    }

    public virtual void Dispose()
    {
        Doc.Changed -= OnDocChanged;
        Doc.PropertyChanged -= OnDocPropertyChanged;
    }
}

/// <summary>Числа в полях: точка или запятая, пусто — «не задано».</summary>
public static class Numbers
{
    public static bool TryParse(string? text, out double? value)
    {
        value = null;
        var s = (text ?? "").Trim().Replace(',', '.');
        if (s.Length == 0) return true;
        if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) || double.IsNaN(d) || double.IsInfinity(d)) return false;
        value = d;
        return true;
    }

    /// <summary>Число для показа: до тысячных, с десятичной запятой, как в картах («0,2»).</summary>
    public static string Format(double? v) => v is { } d ? d.ToString("0.###", CultureInfo.InvariantCulture).Replace('.', ',') : "";
}

/// <summary>Привязки клавиш редакторов.</summary>
public static class EditorKeys
{
    /// <summary>F2 — «Выбрать из справочника».</summary>
    public static readonly KeyGesture Catalog = new(Key.F2);
}
