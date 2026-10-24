namespace ZiTech.Core.Model;

/// <summary>Идентификаторы форм карт (<see cref="CardDef.FormId"/>). Сетки форм — в ZiTech.Documents.</summary>
public static class FormIds
{
    /// <summary>Титульный лист, ГОСТ 3.1105-84 ф.2.</summary>
    public const string TitlePage = "TL_3.1105-84_f2";
    /// <summary>Маршрутная карта, ГОСТ 3.1118-82 ф.2/1б (как в образцах; у ф.1 нет снятой сетки).</summary>
    public const string RouteCard = "MK_3.1118-82_f2";
    /// <summary>Операционная карта, ГОСТ 3.1404-86 ф.3/2а.</summary>
    public const string OperationCard = "OK_3.1404-86_f3";
    /// <summary>Карта эскизов, ГОСТ 3.1105-84 ф.7/7а.</summary>
    public const string SketchCard = "KE_3.1105-84_f7";
    /// <summary>Операционная карта технического контроля, ГОСТ 3.1502-85 ф.2/2а.</summary>
    public const string InspectionCard = "OKK_3.1502-85_f2";
}

/// <summary>Комплект карт ТП.</summary>
public sealed class CardSet
{
    /// <summary>Объединять операционные карты в один документ.</summary>
    public bool MergeOperationCards { get; set; }
    public bool ContinuousNumbering { get; set; } = true;
    public int FirstPage { get; set; } = 1;
    public List<CardDef> Cards { get; set; } = [];

    /// <summary>Комплект нового ТП: ТЛ, МК, ОК, КЭ.</summary>
    public static CardSet CreateDefault() => new()
    {
        Cards =
        [
            new CardDef { FormId = FormIds.TitlePage },
            new CardDef { FormId = FormIds.RouteCard },
            new CardDef { FormId = FormIds.OperationCard },
            new CardDef { FormId = FormIds.SketchCard },
        ],
    };
}

/// <summary>Карта комплекта.</summary>
public sealed class CardDef
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string FormId { get; set; } = "";
    /// <summary>Обозначения документа по операциям (ключ — Id операции).</summary>
    public Dictionary<Guid, string> Designations { get; set; } = [];
    public string Designation { get; set; } = "";
    public CardOptions Options { get; set; } = new();
    /// <summary>Операции, снятые с этой карты (применяемость).</summary>
    public HashSet<Guid> ExcludedOperations { get; set; } = [];
}

/// <summary>
/// Параметры карты (опись §8.1). Пока — словарь «имя → значение», чтобы модуль карт мог
/// добавлять параметры, не меняя формат файла; типизированные свойства можно добавить позже.
/// </summary>
public sealed class CardOptions
{
    public Dictionary<string, string> Values { get; set; } = [];
}

/// <summary>Лист согласования.</summary>
public sealed class ApprovalSheet
{
    public List<Signature> Default { get; set; } = [];
    /// <summary>Свои подписи операции (ключ — Id операции).</summary>
    public Dictionary<Guid, List<Signature>> PerOperation { get; set; } = [];

    /// <summary>Роли по умолчанию.</summary>
    public static readonly IReadOnlyList<string> DefaultRoles = ["Разработал", "Проверил", "Н.контр.", "Нач. БТК", "Утвердил"];

    public static ApprovalSheet CreateDefault() => new()
    {
        Default = DefaultRoles.Select(r => new Signature { Role = r }).ToList(),
    };
}

public sealed class Signature
{
    public string Role { get; set; } = "";
    public string Name { get; set; } = "";
    public DateOnly? Date { get; set; }
}

/// <summary>Настройки автонумерации.</summary>
public sealed class NumberingSettings
{
    public OperationNumbering Op { get; set; } = new();
    public StepNumbering Step { get; set; } = new();
}

public sealed class OperationNumbering
{
    public bool Enabled { get; set; } = true;
    public int Start { get; set; } = 5;
    public int Step { get; set; } = 5;
    /// <summary>Дополнять нулями до <see cref="Digits"/> знаков.</summary>
    public bool Pad { get; set; } = true;
    public int Digits { get; set; } = 3;
}

public sealed class StepNumbering
{
    public bool Enabled { get; set; } = true;
    public int Start { get; set; } = 1;
    public int Step { get; set; } = 1;
}
