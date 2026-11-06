window.STATE =
{
  "version": 2,
  "slug": "ui-polish-skill",
  "dir": "2026-11-06-ui-polish-skill--wip",
  "title": "Иконка ZIT, правая панель с эскизом, оснащение, лента и большой скилл",
  "mode": "semi",
  "depth": "normal",
  "tier": "T2",
  "briefFile": "2026-11-06-brief.md",
  "memoryFile": "AGENTS.md",
  "memoryOwner": "autopilot",
  "skillDir": "C:/Users/user/.agents/skills/autopilot",
  "baseCommit": null,
  "startedAt": "2026-11-06T23:14:48+05:00",
  "updatedAt": "2026-11-06T23:40:09+05:00",
  "finishedAt": null,
  "stages": [
    {
      "id": "preflight",
      "status": "done",
      "startedAt": "2026-11-06T23:14:48+05:00",
      "finishedAt": "2026-11-06T23:15:05+05:00"
    },
    {
      "id": "manifest",
      "status": "done",
      "startedAt": "2026-11-06T23:15:05+05:00",
      "finishedAt": "2026-11-06T23:15:26+05:00"
    },
    {
      "id": "briefing",
      "status": "done",
      "startedAt": "2026-11-06T23:15:26+05:00",
      "finishedAt": "2026-11-06T23:24:46+05:00"
    },
    {
      "id": "spec",
      "status": "done",
      "startedAt": "2026-11-06T23:24:46+05:00",
      "finishedAt": "2026-11-06T23:37:47+05:00"
    },
    {
      "id": "plan",
      "status": "active",
      "startedAt": "2026-11-06T23:37:47+05:00"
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
    "total": 23,
    "done": 0,
    "inTicket": 23,
    "inSpec": 0,
    "placeholder": 0,
    "deferred": 0,
    "dropped": 0
  },
  "tickets": [
    {
      "id": "01",
      "title": "Иконка ZIT в стиле ZI-scope везде",
      "requirements": [
        "R01",
        "R19i"
      ],
      "blockedBy": [],
      "wave": 1,
      "zone": [
        "installer/",
        "src/ZiTech.App/ZiTech.App.csproj",
        "src/ZiTech.App/MainWindow.xaml",
        "tests/ZiTech.App.Tests/Shell/AppIconTests.cs"
      ],
      "review": "нет",
      "model": "обычная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "02",
      "title": "Переход открывается на тексте; эскиз — вкладкой правой панели",
      "requirements": [
        "R02",
        "R03",
        "R04",
        "R18i"
      ],
      "blockedBy": [],
      "wave": 1,
      "zone": [
        "src/ZiTech.App/Views/Document/",
        "src/ZiTech.App/Views/Sketches/",
        "src/ZiTech.App/Views/Attributes/AttributesTab.cs",
        "src/ZiTech.App/Views/Attributes/AttributeModel.cs",
        "src/ZiTech.App/Views/Attributes/AttributeGrid.cs",
        "src/ZiTech.App/Views/Documents/PreviewView.cs",
        "src/ZiTech.App/Views/Documents/DocumentsController.cs",
        "src/ZiTech.App/Shell/IShell.cs",
        "src/ZiTech.App/MainWindow.xaml.cs",
        "src/ZiTech.App/ViewModels/MainViewModel.cs",
        "src/ZiTech.Storage/AppSettings.cs",
        "tests/ZiTech.App.Tests/Sketches/",
        "tests/ZiTech.App.Tests/Shell/MainWindowLayoutTests.cs",
        "tests/ZiTech.App.Tests/Document/"
      ],
      "review": "да — фундамент",
      "model": "сильная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "03",
      "title": "Оснащение: сразу в карточку, двойной щелчок, вид — выпадающим списком",
      "requirements": [
        "R05",
        "R06",
        "R07",
        "R08",
        "R18i"
      ],
      "blockedBy": [
        "02"
      ],
      "wave": 2,
      "zone": [
        "src/ZiTech.App/Views/Attributes/",
        "src/ZiTech.App/Views/Editors/",
        "src/ZiTech.App/Views/Navigator/ProcessRibbonContributor.cs",
        "src/ZiTech.App/Views/Workflow/WorkflowNavigator.cs",
        "src/ZiTech.Core/Ops/ProcessObjects.cs",
        "tests/ZiTech.App.Tests/Attributes/",
        "tests/ZiTech.App.Tests/Editors/",
        "tests/ZiTech.Tests/Ops/"
      ],
      "review": "да — фундамент",
      "model": "сильная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "04",
      "title": "Лента без вкладки «Карты»: формирование на «Техпроцессе»",
      "requirements": [
        "R13",
        "R14",
        "R18i"
      ],
      "blockedBy": [
        "02"
      ],
      "wave": 2,
      "zone": [
        "src/ZiTech.App/Shell/Ribbon.cs",
        "src/ZiTech.App/Views/Documents/DocumentsController.cs",
        "tests/ZiTech.App.Tests/Shell/RibbonLayoutTests.cs",
        "tests/ZiTech.App.Tests/Shell/RibbonFitTests.cs",
        "tests/ZiTech.App.Tests/Shell/RibbonCommandsTests.cs",
        "docs/adr/"
      ],
      "review": "нет",
      "model": "обычная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "05",
      "title": "Анализ интерфейса: лишние рамки и скругления больших блоков",
      "requirements": [
        "R15",
        "R16",
        "R17"
      ],
      "blockedBy": [
        "02",
        "03",
        "04"
      ],
      "wave": 3,
      "zone": [
        "src/ZiTech.App/UI/Effects/",
        "src/ZiTech.App/UI/Shell.xaml",
        "src/ZiTech.App/Views/",
        "tests/ZiTech.App.Tests/ThemeTests.cs",
        ".autopilot/2026-11-06-ui-polish-skill--wip/audit/"
      ],
      "review": "нет",
      "model": "сильная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "06",
      "title": "Подробный скилл zi-technologist с нормативной базой машиностроения",
      "requirements": [
        "R09",
        "R10",
        "R11",
        "R12"
      ],
      "blockedBy": [],
      "wave": 1,
      "zone": [
        ".claude/skills/zi-technologist/"
      ],
      "review": "нет",
      "model": "сильная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "07",
      "title": "Хвосты прошлой сборки",
      "requirements": [
        "G01",
        "G02",
        "G03",
        "G04"
      ],
      "blockedBy": [
        "05"
      ],
      "wave": 4,
      "zone": [
        "src/ZiTech.App/Views/SourceData/",
        "src/ZiTech.App/Views/StepText/",
        "src/ZiTech.App/UI/Controls/Required.cs",
        "src/ZiTech.App/Views/Workflow/",
        "src/ZiTech.App/Views/Attributes/AttributeGrid.cs",
        "tests/ZiTech.App.Tests/Hints/HintCoverageTests.cs",
        "tests/ZiTech.App.Tests/Workflow/",
        "tests/ZiTech.App.Tests/Attributes/",
        "tests/ZiTech.App.Tests/Controls/"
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
    "found": 4,
    "fixed": 4,
    "deferred": 0,
    "items": []
  },
  "concerns": [],
  "blind": null,
  "beats": [
    "2026-11-06T23:14:48+05:00",
    "2026-11-06T23:15:05+05:00",
    "2026-11-06T23:15:06+05:00",
    "2026-11-06T23:15:26+05:00",
    "2026-11-06T23:15:27+05:00",
    "2026-11-06T23:24:45+05:00",
    "2026-11-06T23:24:46+05:00",
    "2026-11-06T23:37:38+05:00",
    "2026-11-06T23:37:47+05:00",
    "2026-11-06T23:37:48+05:00",
    "2026-11-06T23:40:09+05:00"
  ],
  "rev": 13,
  "waiting": null,
  "waits": [
    {
      "kind": "briefing",
      "from": "2026-11-06T23:15:27+05:00",
      "to": "2026-11-06T23:24:45+05:00"
    }
  ],
  "log": [
    {
      "t": "2026-11-06T23:14:48+05:00",
      "k": "init"
    },
    {
      "t": "2026-11-06T23:15:05+05:00",
      "k": "stage",
      "id": "manifest",
      "act": "start"
    },
    {
      "t": "2026-11-06T23:15:26+05:00",
      "k": "stage",
      "id": "briefing",
      "act": "start"
    },
    {
      "t": "2026-11-06T23:15:27+05:00",
      "k": "ask",
      "kind": "briefing",
      "note": "четыре вопроса — охват скилла, форма оснащения, рамки без макета, хвосты прошлой сборки"
    },
    {
      "t": "2026-11-06T23:24:45+05:00",
      "k": "answered",
      "kind": "briefing"
    },
    {
      "t": "2026-11-06T23:24:46+05:00",
      "k": "gate",
      "g": "G1",
      "ok": false,
      "open": 23,
      "total": 23
    },
    {
      "t": "2026-11-06T23:24:46+05:00",
      "k": "stage",
      "id": "spec",
      "act": "start"
    },
    {
      "t": "2026-11-06T23:37:38+05:00",
      "k": "gate",
      "g": "G2",
      "ok": true,
      "found": 4,
      "fixed": 4,
      "deferred": 0
    },
    {
      "t": "2026-11-06T23:37:47+05:00",
      "k": "stage",
      "id": "plan",
      "act": "start"
    },
    {
      "t": "2026-11-06T23:37:48+05:00",
      "k": "tier",
      "v": "T2"
    },
    {
      "t": "2026-11-06T23:40:09+05:00",
      "k": "tickets",
      "n": 7
    },
    {
      "t": "2026-11-06T23:40:09+05:00",
      "k": "gate",
      "g": "G3",
      "ok": true,
      "problems": 0
    }
  ],
  "reqList": [
    {
      "id": "R01",
      "text": "«Замени иконку на такойже стиль как у C:\\my files\\github\\zi-scope, но с абревиатурой ZIT»",
      "status": "in-ticket"
    },
    {
      "id": "R02",
      "text": "«При открытии перехода базово открывай вкладку с текстом перехода»",
      "status": "in-ticket"
    },
    {
      "id": "R03",
      "text": "«Блок с предпросмотром эсиза убери»",
      "status": "in-ticket"
    },
    {
      "id": "R04",
      "text": "«добавь его как вариант просмотра для правой панели, тоесть при её включении можно посмотреть либо эскиз, либо документацию»",
      "status": "in-ticket"
    },
    {
      "id": "R05",
      "text": "«При добавлении оснащения в переход сразу ткрывай форму для заполнения»",
      "status": "in-ticket"
    },
    {
      "id": "R06",
      "text": "«при двойном клике на оснащение в разделах перехода переводи на настройку выбранного оснащения»",
      "status": "in-ticket"
    },
    {
      "id": "R07",
      "text": "«Вид оснастки сделай выпадающим мень с абревиатурами … РИ и тд»",
      "status": "in-ticket"
    },
    {
      "id": "R08",
      "text": "«(при навединии на которые будет расшифровка)»",
      "status": "in-ticket"
    },
    {
      "id": "R09",
      "text": "«Скилл для Claude сделай очень подробным»",
      "status": "in-ticket"
    },
    {
      "id": "R10",
      "text": "«скачай гору нормативной литературы по написанию техпроцессов»",
      "status": "in-ticket"
    },
    {
      "id": "R11",
      "text": "«все возможновые справочники, которые закроют задачи написания технологий для машиностроения»",
      "status": "in-ticket"
    },
    {
      "id": "R12",
      "text": "«плюс пусть ищет в интернеге госты»",
      "status": "in-ticket"
    },
    {
      "id": "R13",
      "text": "«Убери раздел \"Карты\"»",
      "status": "in-ticket"
    },
    {
      "id": "R14",
      "text": "«перенеси формирование в раздел \"Техпроцесс\"»",
      "status": "in-ticket"
    },
    {
      "id": "R15",
      "text": "«Проведи анализ интерфейса»",
      "status": "in-ticket"
    },
    {
      "id": "R16",
      "text": "«в некоторых местах стоит убрать рамки»",
      "status": "in-ticket"
    },
    {
      "id": "R17",
      "text": "«а иногда скругления (это касается в основном больших блоков)»",
      "status": "in-ticket"
    },
    {
      "id": "R18i",
      "text": "(подразумевается) новые и изменённые кнопки/поля — с подсказками при наведении; ничего из прежних функций не пропадает; старые .zit открываются",
      "status": "in-ticket"
    },
    {
      "id": "R19i",
      "text": "(подразумевается) иконка ZIT — везде: окно, панель задач, ярлык, установщик, файлы .zit",
      "status": "in-ticket"
    },
    {
      "id": "G01",
      "text": "брифинг «4 да, но эти правки выполни в конце»: «обязательно» у марки материала в «Исходных данных» и у текста перехода",
      "status": "in-ticket"
    },
    {
      "id": "G02",
      "text": "брифинг «4 да, но эти правки выполни в конце»: «Дальше» на шаге «Переходы» добавляет переход",
      "status": "in-ticket"
    },
    {
      "id": "G03",
      "text": "брифинг «4 да, но эти правки выполни в конце»: подсказки у пунктов меню «+ Добавить ▾» оснастки",
      "status": "in-ticket"
    },
    {
      "id": "G04",
      "text": "брифинг «4 да, но эти правки выполни в конце»: «обязательно» у станка снимается сразу после переименования операции в «Контрольную»/«Слесарную»",
      "status": "in-ticket"
    }
  ],
  "gates": {
    "G1": {
      "ok": false,
      "at": "2026-11-06T23:24:46+05:00",
      "open": 23,
      "total": 23
    },
    "G2": {
      "ok": true,
      "at": "2026-11-06T23:37:38+05:00",
      "found": 4,
      "fixed": 4,
      "deferred": 0
    },
    "G3": {
      "ok": true,
      "at": "2026-11-06T23:40:09+05:00",
      "problems": 0
    }
  },
  "result": null
}
