using ZiTech.Core.Editing;
using ZiTech.Core.Model;

namespace ZiTech.Core.Ops;

/// <summary>Команды нумерации: ручной номер, «Перенумеровать», настройки «Автонумерации». Все отменяемы с возвратом прежних номеров.</summary>
public static class NumberingOps
{
    /// <summary>
    /// Номер операции или перехода, введённый вручную («020/1», «1а»): узел помечается <c>ManualNumber</c>
    /// и автонумерация его больше не трогает. Пустой номер возвращает узел автонумерации.
    /// </summary>
    public static IEditCommand SetNumber(Guid nodeId, string number) => new SetNumberCommand(nodeId, number);

    /// <summary>
    /// «Перенумеровать»: снять ручные номера и пронумеровать все операции и переходы по «Начать с» и «Шаг»
    /// (разовое действие — работает и при выключенной автонумерации).
    /// </summary>
    public static IEditCommand Renumber() => new RenumberCommand();

    /// <summary>Сменить настройки автонумерации (копия <paramref name="settings"/>) и применить их.</summary>
    public static IEditCommand SetSettings(NumberingSettings settings) => new SetSettingsCommand(Copy(settings));

    /// <summary>Независимая копия настроек.</summary>
    public static NumberingSettings Copy(NumberingSettings s) => new()
    {
        Op = new OperationNumbering { Enabled = s.Op.Enabled, Start = s.Op.Start, Step = s.Op.Step, Pad = s.Op.Pad, Digits = s.Op.Digits },
        Step = new StepNumbering { Enabled = s.Step.Enabled, Start = s.Step.Start, Step = s.Step.Step },
    };

    private sealed class SetNumberCommand(Guid nodeId, string number) : StructuralCommand
    {
        public override string Title => "Изменить номер";

        protected override void DoCore(TechProcess p)
        {
            var value = (number ?? "").Trim();
            switch (p.Find(nodeId))
            {
                case Operation op: (op.Number, op.ManualNumber) = (value, value.Length > 0); break;
                case Step st: (st.Number, st.ManualNumber) = (value, value.Length > 0); break;
                default: throw new InvalidOperationException("Номер есть только у операции и перехода.");
            }
        }

        protected override void UndoCore(TechProcess p) { }   // номера и флаги вернёт снимок
    }

    private sealed class RenumberCommand : StructuralCommand
    {
        public override string Title => "Перенумеровать";

        protected override void DoCore(TechProcess p)
        {
            foreach (var op in p.Operations())
            {
                op.ManualNumber = false;
                foreach (var st in op.Children.OfType<Step>()) st.ManualNumber = false;
            }
            var forced = Copy(p.Numbering);
            forced.Op.Enabled = true;
            forced.Step.Enabled = true;
            Numbering.Apply(p, forced);
        }

        protected override void UndoCore(TechProcess p) { }
    }

    private sealed class SetSettingsCommand(NumberingSettings settings) : StructuralCommand
    {
        private NumberingSettings? _old;
        public override string Title => "Автонумерация";

        protected override void DoCore(TechProcess p)
        {
            _old = p.Numbering;
            p.Numbering = settings;
        }

        protected override void UndoCore(TechProcess p) => p.Numbering = _old!;
    }
}
