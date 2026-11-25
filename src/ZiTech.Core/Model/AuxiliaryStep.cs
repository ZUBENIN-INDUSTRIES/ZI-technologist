namespace ZiTech.Core.Model;

/// <summary>
/// Вспомогательный переход (ГОСТ 3.1109, 3.1702): установка, закрепление, выверка, снятие заготовки и т. п.
/// Признака в модели нет — определяется по первому слову текста перехода. Такому переходу не нужны режим
/// резания и То (Тв — по желанию); проверка и подсказочный маршрут их не требуют.
/// </summary>
public static class AuxiliaryStep
{
    /// <summary>Глаголы вспомогательных переходов в неопределённой форме (первое слово текста).</summary>
    public static readonly IReadOnlySet<string> Verbs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Установить", "Переустановить", "Закрепить", "Открепить", "Раскрепить", "Выверить", "Снять",
        "Повернуть", "Переместить", "Зажать", "Разжать", "Освободить", "Базировать", "Поставить",
    };

    public static bool Is(Step s) => IsText(s.Text.ToPlain());

    /// <summary>Начинается ли текст перехода с глагола вспомогательного перехода.</summary>
    public static bool IsText(string? text)
    {
        var t = (text ?? "").TrimStart();
        var end = 0;
        while (end < t.Length && char.IsLetter(t[end])) end++;
        if (end == 0 || !Verbs.Contains(t[..end].Replace('ё', 'е').Replace('Ё', 'Е'))) return false;
        // «Снять фаску …» — переход обработки резанием, а не снятие детали.
        return !(t[..end].Equals("Снять", StringComparison.OrdinalIgnoreCase)
                 && t[end..].TrimStart().StartsWith("фаск", StringComparison.OrdinalIgnoreCase));
    }
}
