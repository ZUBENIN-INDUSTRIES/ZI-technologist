using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Wpf.Ui.Controls;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;
using TextBox = System.Windows.Controls.TextBox;

namespace ZiTech.App.Views.Navigator;

/// <summary>
/// «Сервис → Автонумерация»: вкладки «Операции» (вкл., начать с, шаг, дополнять нолями, знаков) и «Переходы»
/// (вкл., начать с, шаг). ОК недоступна, пока ничего не изменено. Результат — <see cref="Result"/>.
/// </summary>
public partial class NumberingDialog : FluentWindow
{
    private readonly NumberingSettings _initial;

    public NumberingDialog(NumberingSettings current)
    {
        InitializeComponent();
        _initial = NumberingOps.Copy(current);
        Result = NumberingOps.Copy(current);
        OpEnabled.IsChecked = current.Op.Enabled;
        OpStart.Text = current.Op.Start.ToString(CultureInfo.InvariantCulture);
        OpStep.Text = current.Op.Step.ToString(CultureInfo.InvariantCulture);
        OpPad.IsChecked = current.Op.Pad;
        OpDigits.Text = current.Op.Digits.ToString(CultureInfo.InvariantCulture);
        StepEnabled.IsChecked = current.Step.Enabled;
        StepStart.Text = current.Step.Start.ToString(CultureInfo.InvariantCulture);
        StepStep.Text = current.Step.Step.ToString(CultureInfo.InvariantCulture);

        foreach (var cb in new[] { OpEnabled, OpPad, StepEnabled })
        {
            cb.Checked += (_, _) => Validate();
            cb.Unchecked += (_, _) => Validate();
        }
        foreach (var tb in new[] { OpStart, OpStep, OpDigits, StepStart, StepStep })
            tb.TextChanged += (_, _) => Validate();
    }

    /// <summary>Новые настройки (после ОК).</summary>
    public NumberingSettings Result { get; private set; }

    private void Validate()
    {
        var errors = new List<string>();
        int Read(TextBox box, string name, int min)
        {
            if (int.TryParse(box.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && v >= min && v <= 99999) return v;
            errors.Add(name);
            return min;
        }
        var s = new NumberingSettings
        {
            Op = new OperationNumbering
            {
                Enabled = OpEnabled.IsChecked == true,
                Start = Read(OpStart, "«Начать с» (операции)", 0),
                Step = Read(OpStep, "«Шаг» (операции)", 1),
                Pad = OpPad.IsChecked == true,
                Digits = Read(OpDigits, "«Кол-во знаков»", 0),
            },
            Step = new StepNumbering
            {
                Enabled = StepEnabled.IsChecked == true,
                Start = Read(StepStart, "«Начать с» (переходы)", 0),
                Step = Read(StepStep, "«Шаг» (переходы)", 1),
            },
        };
        ErrorText.Text = errors.Count == 0 ? "" : "Проверьте: " + string.Join(", ", errors);
        Result = s;
        OkButton.IsEnabled = errors.Count == 0 && !Same(s, _initial);
    }

    private static bool Same(NumberingSettings a, NumberingSettings b) =>
        (a.Op.Enabled, a.Op.Start, a.Op.Step, a.Op.Pad, a.Op.Digits, a.Step.Enabled, a.Step.Start, a.Step.Step)
        == (b.Op.Enabled, b.Op.Start, b.Op.Step, b.Op.Pad, b.Op.Digits, b.Step.Enabled, b.Step.Start, b.Step.Step);

    private void OnOk(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
