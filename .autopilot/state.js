window.STATE =
{
  "version": 2,
  "slug": "ui-hints-standards",
  "dir": "2026-10-26-ui-hints-standards--wip",
  "title": "Новый интерфейс, подсказки и справочники стандартов",
  "mode": "semi",
  "depth": "normal",
  "tier": "T3",
  "briefFile": "2026-10-26-brief.md",
  "memoryFile": "AGENTS.md",
  "memoryOwner": "autopilot",
  "skillDir": "C:/Users/user/.claude/skills/autopilot",
  "baseCommit": null,
  "startedAt": "2026-10-26T02:48:48+05:00",
  "updatedAt": "2026-10-26T03:09:03+05:00",
  "finishedAt": null,
  "stages": [
    {
      "id": "preflight",
      "status": "done",
      "startedAt": "2026-10-26T02:48:48+05:00",
      "finishedAt": "2026-10-26T02:48:56+05:00"
    },
    {
      "id": "manifest",
      "status": "done",
      "startedAt": "2026-10-26T02:48:56+05:00",
      "finishedAt": "2026-10-26T02:49:26+05:00"
    },
    {
      "id": "briefing",
      "status": "done",
      "startedAt": "2026-10-26T02:49:26+05:00",
      "finishedAt": "2026-10-26T02:54:46+05:00"
    },
    {
      "id": "spec",
      "status": "done",
      "startedAt": "2026-10-26T02:54:46+05:00",
      "finishedAt": "2026-10-26T03:05:17+05:00"
    },
    {
      "id": "plan",
      "status": "active",
      "startedAt": "2026-10-26T03:05:17+05:00"
    },
    {
      "id": "build",
      "status": "pending"
    },
    {
      "id": "review",
      "status": "pending"
    },
    {
      "id": "final",
      "status": "pending"
    }
  ],
  "requirements": {
    "total": 20,
    "done": 1,
    "inTicket": 19,
    "inSpec": 0,
    "placeholder": 0,
    "deferred": 0,
    "dropped": 0
  },
  "tickets": [
    {
      "id": "01",
      "title": "Тёмная и светлая тема, шрифт везде",
      "requirements": [
        "R01.1",
        "G02",
        "R17i"
      ],
      "blockedBy": [],
      "wave": 1,
      "zone": [
        "src/ZiTech.App/UI/",
        "src/ZiTech.App/App.xaml",
        "*.xaml",
        "src/ZiTech.Storage/AppSettings.cs",
        "src/ZiTech.App/Views/Settings/",
        "tests/ZiTech.App.Tests/"
      ],
      "review": "да — фундамент",
      "model": "сильная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "02",
      "title": "Данные стандартных справочников",
      "requirements": [
        "R05",
        "R06",
        "R07",
        "R08",
        "R09",
        "R12",
        "R13",
        "R15"
      ],
      "blockedBy": [],
      "wave": 1,
      "zone": [
        "src/ZiTech.Catalogs/StandardData/",
        "docs/standards.md"
      ],
      "review": "нет",
      "model": "сильная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "03",
      "title": "Стандартный слой справочников, поиск подсказок, советник",
      "requirements": [
        "R10",
        "R04",
        "R15",
        "G01"
      ],
      "blockedBy": [],
      "wave": 1,
      "zone": [
        "src/ZiTech.Catalogs/Standard/",
        "src/ZiTech.Catalogs/Suggest/",
        "src/ZiTech.Catalogs/SqliteCatalogStore.cs",
        "src/ZiTech.Catalogs/CatalogModels.cs",
        "src/ZiTech.Catalogs/CatalogsModule.cs",
        "src/ZiTech.Catalogs/CatalogSuggestions.cs",
        "src/ZiTech.Catalogs/ZiTech.Catalogs.csproj",
        "src/ZiTech.Core/Model/TechProcess.cs",
        "DismissedAdvice",
        "tests/ZiTech.Tests/Catalogs/",
        "docs/adr/"
      ],
      "review": "да — фундамент",
      "model": "сильная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "04",
      "title": "Окно по макету",
      "requirements": [
        "R01",
        "R01.2",
        "R01.3"
      ],
      "blockedBy": [
        "01",
        "03"
      ],
      "wave": 2,
      "zone": [
        "src/ZiTech.App/MainWindow.*",
        "src/ZiTech.App/Shell/",
        "src/ZiTech.App/UI/Ribbon/",
        "src/ZiTech.App/Views/Document/",
        "src/ZiTech.App/Views/Navigator/",
        "src/ZiTech.App/Views/Documents/",
        "src/ZiTech.App/Views/Kompas/",
        "src/ZiTech.App/Views/Technology/",
        "src/ZiTech.App/Views/GlobalSearch/",
        "src/ZiTech.App/App.xaml.cs",
        "tests/ZiTech.App.Tests/ShellFlowTests.cs",
        "tests/ZiTech.App.Tests/NavigatorTests.cs",
        "tests/ZiTech.App.Tests/RibbonAndProvidersTests.cs",
        "tests/ZiTech.App.Tests/CompositionTests.cs",
        "tests/ZiTech.App.Tests/Shell/"
      ],
      "review": "да — фундамент",
      "model": "сильная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "05",
      "title": "Вкладка «Атрибуты»",
      "requirements": [
        "R01.3",
        "R01"
      ],
      "blockedBy": [
        "04"
      ],
      "wave": 3,
      "zone": [
        "src/ZiTech.App/Views/Attributes/",
        "src/ZiTech.App/Views/Editors/",
        "src/ZiTech.App/Views/Calc/OperationInfo*",
        "App.xaml.cs",
        "src/ZiTech.App/UI/Hints/Hint.cs",
        "src/ZiTech.App/UI/Autocomplete/Autocomplete.cs",
        "tests/ZiTech.App.Tests/EditorsTests.cs",
        "tests/ZiTech.App.Tests/Attributes/"
      ],
      "review": "нет",
      "model": "обычная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "06",
      "title": "Подсказки при вводе везде",
      "requirements": [
        "R04",
        "R10",
        "R11",
        "R06"
      ],
      "blockedBy": [
        "03",
        "05"
      ],
      "wave": 4,
      "zone": [
        "src/ZiTech.App/UI/Autocomplete/",
        "src/ZiTech.App/Views/Catalogs/",
        "src/ZiTech.App/Views/StepText/",
        "src/ZiTech.App/Views/Calc/",
        "Suggest.Field",
        "ISuggestionSource",
        "Views/Editors/",
        "Views/Attributes/",
        "tests/ZiTech.App.Tests/",
        "Views/SourceData/"
      ],
      "review": "нет",
      "model": "обычная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "07",
      "title": "Выбор заготовки и материала с автоматическим расчётом",
      "requirements": [
        "R12",
        "R13",
        "R14"
      ],
      "blockedBy": [
        "03",
        "05",
        "06"
      ],
      "wave": 5,
      "zone": [
        "src/ZiTech.Core/Calc/",
        "src/ZiTech.Core/Model/",
        "MaterialRow",
        "BlankShape",
        "src/ZiTech.App/Views/SourceData/",
        "IAttributeSource",
        "src/ZiTech.Documents/",
        "tests/ZiTech.Tests/Calc/",
        "tests/ZiTech.App.Tests/"
      ],
      "review": "нет",
      "model": "обычная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "08",
      "title": "Советы «после этой операции обычно следует…»",
      "requirements": [
        "R15",
        "R11"
      ],
      "blockedBy": [
        "03",
        "04"
      ],
      "wave": 3,
      "zone": [
        "src/ZiTech.App/Views/Check/",
        "src/ZiTech.App/Views/Navigator/ProcessActions.cs",
        "ProcessRibbonContributor",
        "tests/ZiTech.App.Tests/Advice/"
      ],
      "review": "нет",
      "model": "обычная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "09",
      "title": "Подсказки при наведении на всё",
      "requirements": [
        "R02",
        "R03",
        "G03"
      ],
      "blockedBy": [
        "04",
        "05",
        "06",
        "07",
        "08"
      ],
      "wave": 6,
      "zone": [
        "src/ZiTech.App/UI/Hints/",
        "hints.ru.json",
        "Hint.Key",
        "src/ZiTech.App/Shell/Ribbon.cs",
        "HintKey",
        "tests/ZiTech.App.Tests/"
      ],
      "review": "нет",
      "model": "обычная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    }
  ],
  "tests": null,
  "debt": {
    "placeholders": [],
    "assumptions": [],
    "emptyEnv": []
  },
  "additions": [],
  "coverage": {
    "found": 6,
    "fixed": 6,
    "deferred": 0,
    "items": []
  },
  "concerns": [],
  "blind": null,
  "beats": [
    "2026-10-26T02:48:48+05:00",
    "2026-10-26T02:48:56+05:00",
    "2026-10-26T02:49:10+05:00",
    "2026-10-26T02:49:26+05:00",
    "2026-10-26T02:49:38+05:00",
    "2026-10-26T02:54:44+05:00",
    "2026-10-26T02:54:46+05:00",
    "2026-10-26T03:05:16+05:00",
    "2026-10-26T03:05:17+05:00",
    "2026-10-26T03:08:35+05:00",
    "2026-10-26T03:08:36+05:00",
    "2026-10-26T03:08:37+05:00",
    "2026-10-26T03:09:02+05:00",
    "2026-10-26T03:09:03+05:00"
  ],
  "rev": 15,
  "waiting": null,
  "waits": [
    {
      "kind": "briefing",
      "from": "2026-10-26T02:49:38+05:00",
      "to": "2026-10-26T02:54:44+05:00"
    }
  ],
  "log": [
    {
      "t": "2026-10-26T02:48:48+05:00",
      "k": "init"
    },
    {
      "t": "2026-10-26T02:48:56+05:00",
      "k": "stage",
      "id": "manifest",
      "act": "start"
    },
    {
      "t": "2026-10-26T02:49:26+05:00",
      "k": "stage",
      "id": "briefing",
      "act": "start"
    },
    {
      "t": "2026-10-26T02:49:38+05:00",
      "k": "ask",
      "kind": "briefing",
      "note": "четыре вопроса — тема, верх окна, стандартные справочники, хвосты прошлой сборки"
    },
    {
      "t": "2026-10-26T02:54:44+05:00",
      "k": "answered",
      "kind": "briefing"
    },
    {
      "t": "2026-10-26T02:54:46+05:00",
      "k": "gate",
      "g": "G1",
      "ok": false,
      "open": 19,
      "total": 20
    },
    {
      "t": "2026-10-26T02:54:46+05:00",
      "k": "stage",
      "id": "spec",
      "act": "start"
    },
    {
      "t": "2026-10-26T03:05:16+05:00",
      "k": "gate",
      "g": "G2",
      "ok": true,
      "found": 6,
      "fixed": 6,
      "deferred": 0
    },
    {
      "t": "2026-10-26T03:05:17+05:00",
      "k": "stage",
      "id": "plan",
      "act": "start"
    },
    {
      "t": "2026-10-26T03:08:35+05:00",
      "k": "tier",
      "v": "T3"
    },
    {
      "t": "2026-10-26T03:08:36+05:00",
      "k": "tickets",
      "n": 9
    },
    {
      "t": "2026-10-26T03:08:37+05:00",
      "k": "gate",
      "g": "G3",
      "ok": false,
      "problems": 3
    },
    {
      "t": "2026-10-26T03:09:02+05:00",
      "k": "tickets",
      "n": 9
    },
    {
      "t": "2026-10-26T03:09:03+05:00",
      "k": "gate",
      "g": "G3",
      "ok": true,
      "problems": 0
    }
  ],
  "reqList": [
    {
      "id": "R01",
      "text": "«Мне понравился макет, приступай» — окно переделано по макету (компоновка ВЕРТИКАЛЬ + Easy Plan + Fusion)",
      "status": "in-ticket"
    },
    {
      "id": "R02",
      "text": "«при наведении на любую кнопк - выходила подсказка с очень простым понятным описанием функции»",
      "status": "in-ticket"
    },
    {
      "id": "R03",
      "text": "«или значение поля для ввода» — подсказка при наведении на поле ввода",
      "status": "in-ticket"
    },
    {
      "id": "R04",
      "text": "«при вводе всегда выходили подстаказки по типу пишешь \"Ток\" а там уже внизу в списке выходит \"Токарь\"»",
      "status": "in-ticket"
    },
    {
      "id": "R05",
      "text": "«найди список стандартных операций … и интегрируй»",
      "status": "in-ticket"
    },
    {
      "id": "R06",
      "text": "«и переходов»",
      "status": "in-ticket"
    },
    {
      "id": "R07",
      "text": "«а также коды профессий»",
      "status": "in-ticket"
    },
    {
      "id": "R08",
      "text": "«и станков»",
      "status": "in-ticket"
    },
    {
      "id": "R09",
      "text": "«и подобное»",
      "status": "in-ticket"
    },
    {
      "id": "R10",
      "text": "«чтобы эта инфа была не просто справочной, а выходила в подсказках и можно было делать выбор»",
      "status": "in-ticket"
    },
    {
      "id": "R11",
      "text": "«Придумай как это сделать удобно»",
      "status": "in-ticket"
    },
    {
      "id": "R12",
      "text": "«сделай выбор стандартных заготовок»",
      "status": "in-ticket"
    },
    {
      "id": "R13",
      "text": "«сталей и тд»",
      "status": "in-ticket"
    },
    {
      "id": "R14",
      "text": "«и расчёт производи автоматически»",
      "status": "in-ticket"
    },
    {
      "id": "R15",
      "text": "«после некоторых операций … намёк, мол \"после этой операции возможно следует эта\"» — не обязательная операция",
      "status": "in-ticket"
    },
    {
      "id": "R16",
      "text": "«Выполни с автопилотом»",
      "status": "done"
    },
    {
      "id": "R17i",
      "text": "(подразумевается) всё, что было, продолжает работать: 319 тестов, .zit, карты ГОСТ, КОМПАС, установщик",
      "status": "in-ticket"
    },
    {
      "id": "G01",
      "text": "«4 ок» — справочники: сортировка и группы различают регистр кириллицы (SqliteCatalogStore)",
      "status": "in-ticket"
    },
    {
      "id": "G02",
      "text": "«4 ок» — размер шрифта из настроек не применяется к диалогам и окну справочников",
      "status": "in-ticket"
    },
    {
      "id": "G03",
      "text": "«4 ок» — поля редакторов недоступны UI Automation",
      "status": "in-ticket"
    }
  ],
  "gates": {
    "G1": {
      "ok": false,
      "at": "2026-10-26T02:54:46+05:00",
      "open": 19,
      "total": 20
    },
    "G2": {
      "ok": true,
      "at": "2026-10-26T03:05:16+05:00",
      "found": 6,
      "fixed": 6,
      "deferred": 0
    },
    "G3": {
      "ok": true,
      "at": "2026-10-26T03:09:03+05:00",
      "problems": 0
    }
  },
  "result": null
}
