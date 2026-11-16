using ZiTech.Core.Drawings;

namespace ZiTech.Core.Model;

/// <summary>Карточка оборудования операции.</summary>
public sealed class Equipment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Model { get; set; } = "";
    public string CncDevice { get; set; } = "";
    public string InventoryNo { get; set; } = "";
    public double? MaxSpindleRpm { get; set; }
    public double? MaxPowerKw { get; set; }
    /// <summary>а обс, % — по умолчанию для нормирования.</summary>
    public double? ServiceAllowancePct { get; set; }
}

/// <summary>Профессия исполнителя операции.</summary>
public sealed class Worker
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ProfessionCode { get; set; } = "";
    public string Profession { get; set; } = "";
    public string Grade { get; set; } = "";
    public string Sm { get; set; } = "";
    public string Ut { get; set; } = "";
    public int Kr { get; set; } = 1;
    public double Kpc { get; set; } = 1;
}

/// <summary>Вид оснащения (код в картах — в комментарии).</summary>
public enum ToolingKind
{
    /// <summary>ПР — приспособление.</summary>
    Fixture,
    /// <summary>РИ — режущий инструмент.</summary>
    CuttingTool,
    /// <summary>ВИ — вспомогательный инструмент.</summary>
    AuxTool,
    /// <summary>СИ — средство измерения.</summary>
    MeasuringTool,
    /// <summary>СП — специальный.</summary>
    Special,
    /// <summary>СЛ — слесарный.</summary>
    Locksmith,
    Material,
    Coolant,
}

/// <summary>Оснащение: приспособление, инструмент, материал, СОЖ.</summary>
public sealed class Tooling
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public ToolingKind Kind { get; set; }
    public string Name { get; set; } = "";
    public string Designation { get; set; } = "";
    public string Standard { get; set; } = "";
    public double Quantity { get; set; } = 1;
    /// <summary>ЕН — единица нормирования.</summary>
    public double? Unit { get; set; }
    public double? ConsumptionRate { get; set; }
    public string ConsumptionUnit { get; set; } = "";
}

/// <summary>Эскиз операции; картинка — в архиве .zit (<see cref="FileName"/> — имя в ZitAssets).</summary>
public sealed class Sketch
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    /// <summary>Имя ресурса в архиве (например <c>sketches/…png</c>).</summary>
    public string FileName { get; set; } = "";
    /// <summary>
    /// Чертёж КОМПАС, с которого снята картинка: по нему щелчок на эскизе находит размер без запущенного КОМПАС.
    /// null — эскиз не из чертежа (и все старые .zit).
    /// </summary>
    public SketchDrawingSource? Source { get; set; }
    /// <summary>
    /// Векторный снимок листа КОМПАС (EMF) в архиве рядом с картинкой — им эскиз рисуется на экране
    /// (линии постоянной толщины при любом масштабе). Пусто — снимка нет, на экране картинка <see cref="FileName"/>.
    /// В карты всегда печатается картинка.
    /// </summary>
    public string VectorFileName { get; set; } = "";
}

/// <summary>Нормы времени; null — не задано (берётся расчёт).</summary>
public sealed class TimeNorm
{
    public double? To { get; set; }
    public double? Tv { get; set; }
    public double? Ktv { get; set; }
    public double? ServicePct { get; set; }
    public double? RestPct { get; set; }
    public double? Tpz { get; set; }
    public double? BatchSize { get; set; }
    public double? TshtManual { get; set; }
    public double? TshtkManual { get; set; }
}

/// <summary>Режимы перехода.</summary>
public sealed class CuttingMode
{
    /// <summary>"turning" | "drilling" | "milling" | "grinding" | "manual" | "none" или свой вид.</summary>
    public string Kind { get; set; } = "none";
    public Dictionary<string, ModeValue> Values { get; set; } = [];
    public string ModeLine { get; set; } = "";
    public bool ModeLineManual { get; set; }
}

public sealed class ModeValue
{
    public double? Value { get; set; }
    public string Unit { get; set; } = "";
}

/// <summary>Исходные данные ТП.</summary>
public sealed class SourceData
{
    public List<MaterialRow> Materials { get; set; } = [];
    public PartInfo Part { get; set; } = new();
    public List<Attachment> Drawings { get; set; } = [];
    public List<Attachment> Models { get; set; } = [];
}

/// <summary>Форма заготовки для расчёта массы.</summary>
public enum BlankShape
{
    None,
    /// <summary>Прокат круглый.</summary>
    Round,
    /// <summary>Прокат шестигранный.</summary>
    Hexagon,
    /// <summary>Лист.</summary>
    Sheet,
    /// <summary>Поковка (масса вручную).</summary>
    Forging,
    /// <summary>Отливка (масса вручную).</summary>
    Casting,
    /// <summary>Прокат квадратный.</summary>
    Square,
    /// <summary>Полоса («толщина×ширина»).</summary>
    Strip,
    /// <summary>Труба (наружный диаметр, стенка — <see cref="MaterialRow.PipeWall"/> или «D×s» в размере).</summary>
    Pipe,
}

public sealed class MaterialRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Grade { get; set; } = "";
    public string Standard { get; set; } = "";
    public string Hardness { get; set; } = "";
    public string Kd { get; set; } = "";
    public string Unit { get; set; } = "";
    public string BlankCode { get; set; } = "";
    public string BlankSize { get; set; } = "";
    public double? BlankLength { get; set; }
    public double? BlankMass { get; set; }
    public double? Rate { get; set; }
    public double? Kim { get; set; }
    public double? Density { get; set; }
    public BlankShape Shape { get; set; }
    /// <summary>Стандарт сортамента заготовки («ГОСТ 2590-2006»); пусто — не выбран.</summary>
    public string? BlankStandard { get; set; }
    /// <summary>Длина заготовки введена вручную — расчёт её не перетирает.</summary>
    public bool BlankLengthManual { get; set; }
    /// <summary>Толщина стенки трубы, мм (если не задана в размере «D×s»).</summary>
    public double? PipeWall { get; set; }
}

/// <summary>ДСЕ — деталь.</summary>
public sealed class PartInfo
{
    public string Name { get; set; } = "";
    public string Designation { get; set; } = "";
    public double? Volume { get; set; }
    public double? Mass { get; set; }
    public double? Length { get; set; }
    public double? Height { get; set; }
    public double? Width { get; set; }
}

/// <summary>Вложенный файл (чертёж, 3D-модель): содержимое — в архиве под <see cref="FileName"/>.</summary>
public sealed class Attachment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string FileName { get; set; } = "";
    public string OriginalPath { get; set; } = "";
}
