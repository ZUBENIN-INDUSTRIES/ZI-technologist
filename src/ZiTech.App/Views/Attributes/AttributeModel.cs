using ZiTech.App.Shell;

namespace ZiTech.App.Views.Attributes;

/// <summary>
/// Строка атрибута. <paramref name="Key"/> — ключ поля (<c>FieldKeys</c>), он же <c>Hint.Key</c> и ключ автодополнения.
/// <paramref name="Set"/> = null — только чтение; значение, не принятое моделью, строка вернёт на место.
/// <paramref name="Target"/> — объект строки (ресурс в группе операции), для автодополнения; null — объект вкладки.
/// </summary>
public sealed record AttributeRow(string Key, string Label, Func<string?> Get, Action<string?>? Set, string? Unit = null, bool HasCatalog = false, object? Target = null);

/// <summary>Группа строк под общим заголовком.</summary>
public sealed record AttributeGroup(string Title, IReadOnlyList<AttributeRow> Rows);

/// <summary>Источник атрибутов объекта. Источники регистрируются в DI; берутся все, для которых <see cref="AppliesTo"/> истинно.</summary>
public interface IAttributeSource
{
    bool AppliesTo(object? target);
    IReadOnlyList<AttributeGroup> Build(EditorContext ctx);
}
