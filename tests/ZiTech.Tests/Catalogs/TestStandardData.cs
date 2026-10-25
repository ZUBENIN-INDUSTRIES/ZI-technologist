using ZiTech.Catalogs;

namespace ZiTech.Tests.Catalogs;

/// <summary>Свои тестовые наборы стандартного слоя (не зависят от данных StandardData/*.json).</summary>
internal static class TestStandardData
{
    public const string Operation = """
        { "kind": "Operation", "source": "КТО 1 85 151 (тест)",
          "groups": [
            { "name": "Обработка резанием", "items": [
              { "code": "4110", "name": "Токарная", "fields": { "ProfessionCodes": "19149", "EquipmentType": "Токарный", "StepKind": "turning" } },
              { "code": "4114", "name": "Токарно-винторезная", "fields": { "ProfessionCodes": "19149", "StepKind": "turning" } },
              { "code": "4260", "name": "Фрезерная", "fields": { "ProfessionCodes": "19479", "StepKind": "milling" } } ],
              "groups": [ { "name": "Сверлильные", "items": [ { "code": "4120", "name": "Сверлильная" } ] } ] },
            { "name": "Слесарные", "items": [
              { "code": "0108", "name": "Слесарная", "fields": { "ProfessionCodes": "18466" } },
              { "code": "0200", "name": "Контрольная" } ] } ] }
        """;

    public const string Profession = """
        { "kind": "Profession", "source": "ОК 016-94 (тест)",
          "groups": [ { "name": "Станочники", "items": [
            { "code": "19151", "name": "Токарь-карусельщик", "fields": { "Grade": "2–6" } },
            { "code": "19149", "name": "Токарь", "fields": { "Grade": "2–6" } },
            { "code": "19479", "name": "Фрезеровщик", "fields": { "Grade": "2–6" } },
            { "code": "18466", "name": "Слесарь механосборочных работ", "fields": { "Grade": "2–6" } } ] } ] }
        """;

    public const string Equipment = """
        { "kind": "Equipment", "source": "Паспорта станков (тест)",
          "groups": [ { "name": "Токарные", "items": [
            { "code": "16", "name": "Станок токарно-винторезный", "fields": { "Model": "16К20", "MaxRpm": "1600", "MaxPowerKw": "11" } },
            { "code": "16", "name": "Станок токарно-винторезный", "fields": { "Model": "16К20Ф3", "MaxRpm": "2000" } } ] } ] }
        """;

    public const string Blank = """
        { "kind": "Blank", "source": "ГОСТ 2590-2006 (тест)",
          "groups": [ { "name": "Прокат", "items": [
            { "code": "", "name": "Круг горячекатаный", "fields": { "Shape": "Round", "Standard": "ГОСТ 2590-2006", "Sizes": "45; 48; 50; 52" } },
            { "code": "", "name": "Шестигранник", "fields": { "Shape": "Hexagon", "Standard": "ГОСТ 2879-2006", "Sizes": "46; 50" } } ] } ] }
        """;

    public const string NextOperation = """
        { "kind": "NextOperation", "source": "Типовые маршруты (тест)",
          "groups": [ { "name": "Правила", "items": [
            { "name": "После резания — слесарная", "fields": { "After": "Токарн; Фрезерн", "Suggest": "Слесарная", "SuggestCode": "0108", "Why": "снять заусенцы" } },
            { "name": "После слесарной — контроль", "fields": { "After": "Слесарн", "Suggest": "Контрольная", "SuggestCode": "0200", "Why": "проверить размеры" } } ] } ] }
        """;

    public static IEnumerable<KeyValuePair<string, string>> All() =>
    [
        new("Operation.json", Operation), new("Profession.json", Profession), new("Equipment.json", Equipment),
        new("Blank.json", Blank), new("NextOperation.json", NextOperation),
    ];

    public static EmbeddedStandardCatalog Catalog() => new(All());
}
