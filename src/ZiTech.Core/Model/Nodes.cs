using System.Text.Json.Serialization;
using ZiTech.Core.Text;

namespace ZiTech.Core.Model;

/// <summary>
/// Узел дерева ТП. В JSON (.zit) тип пишется в поле <c>"$type"</c>; новый наследник обязан получить
/// здесь свой <see cref="JsonDerivedTypeAttribute"/>, иначе файл с ним не сохранится.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(Operation), "operation")]
[JsonDerivedType(typeof(Step), "step")]
[JsonDerivedType(typeof(Comment), "comment")]
[JsonDerivedType(typeof(TechInstruction), "instruction")]
public abstract class ProcessNode
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Дочерние узлы (у операции — переходы и комментарии, у перехода — комментарии).
    /// У листовых узлов — новый пустой список при каждом вызове: добавлять в него бессмысленно.
    /// </summary>
    public virtual List<ProcessNode> GetChildren() => [];

    /// <summary>Может ли узел этого типа быть ребёнком данного узла.</summary>
    public virtual bool CanContain(ProcessNode child) => false;
}

/// <summary>Операция.</summary>
public sealed class Operation : ProcessNode
{
    public string Number { get; set; } = "";
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string IotNumber { get; set; } = "";
    public string Workshop { get; set; } = "";
    public string Section { get; set; } = "";
    public string Workplace { get; set; } = "";
    public int Koid { get; set; } = 1;
    public List<Equipment> Equipment { get; set; } = [];
    public List<Worker> Workers { get; set; } = [];
    public List<Tooling> Tooling { get; set; } = [];
    public List<Sketch> Sketches { get; set; } = [];
    /// <summary>Переходы (<see cref="Step"/>) и комментарии (<see cref="Comment"/>).</summary>
    public List<ProcessNode> Children { get; set; } = [];
    public TimeNorm Norm { get; set; } = new();
    /// <summary>Номер задан вручную — автонумерация его не трогает.</summary>
    public bool ManualNumber { get; set; }
    /// <summary>Своя подпись в листе согласования (ключ в <see cref="ApprovalSheet.PerOperation"/>).</summary>
    public Guid? ApprovalOverride { get; set; }

    public override List<ProcessNode> GetChildren() => Children;
    public override bool CanContain(ProcessNode child) => child is Step or Comment;
}

/// <summary>Технологический переход.</summary>
public sealed class Step : ProcessNode
{
    public string Number { get; set; } = "";
    public RichText Text { get; set; } = new();
    public List<Tooling> Tooling { get; set; } = [];
    public CuttingMode Mode { get; set; } = new();
    public TimeNorm Norm { get; set; } = new();
    public bool ManualNumber { get; set; }
    /// <summary>Комментарии к переходу.</summary>
    public List<ProcessNode> Children { get; set; } = [];

    public override List<ProcessNode> GetChildren() => Children;
    public override bool CanContain(ProcessNode child) => child is Comment;
}

/// <summary>Комментарий (в ТП, операции или переходе).</summary>
public sealed class Comment : ProcessNode
{
    public RichText Text { get; set; } = new();
}

/// <summary>Технологическая инструкция (только верхний уровень ТП).</summary>
public sealed class TechInstruction : ProcessNode
{
    public RichText Text { get; set; } = new();
}
