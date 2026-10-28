window.STATE =
{
  "version": 2,
  "slug": "ui-workflow",
  "dir": "2026-10-29-ui-workflow--wip",
  "title": "Ровный интерфейс и сценарий разработки ТП",
  "mode": "semi",
  "depth": "normal",
  "tier": "T2",
  "briefFile": "2026-10-29-brief.md",
  "memoryFile": "AGENTS.md",
  "memoryOwner": "autopilot",
  "skillDir": "C:/Users/user/.agents/skills/autopilot",
  "baseCommit": null,
  "startedAt": "2026-10-29T00:31:05+05:00",
  "updatedAt": "2026-10-29T03:28:24+05:00",
  "finishedAt": null,
  "stages": [
    {
      "id": "preflight",
      "status": "done",
      "startedAt": "2026-10-29T00:31:05+05:00",
      "finishedAt": "2026-10-29T00:31:25+05:00"
    },
    {
      "id": "manifest",
      "status": "done",
      "startedAt": "2026-10-29T00:31:25+05:00",
      "finishedAt": "2026-10-29T00:31:50+05:00"
    },
    {
      "id": "briefing",
      "status": "done",
      "startedAt": "2026-10-29T00:31:50+05:00",
      "finishedAt": "2026-10-29T00:34:55+05:00"
    },
    {
      "id": "spec",
      "status": "done",
      "startedAt": "2026-10-29T00:34:55+05:00",
      "finishedAt": "2026-10-29T03:26:37+05:00"
    },
    {
      "id": "plan",
      "status": "active",
      "startedAt": "2026-10-29T03:26:37+05:00"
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
    "total": 34,
    "done": 0,
    "inTicket": 34,
    "inSpec": 0,
    "placeholder": 0,
    "deferred": 0,
    "dropped": 0
  },
  "tickets": [
    {
      "id": "01",
      "title": "Явные поля, вкладки без наложений, шрифт заголовков",
      "requirements": [
        "R01",
        "R02",
        "R03",
        "R04",
        "R13i",
        "R14i",
        "G01",
        "G02",
        "G05",
        "G06"
      ],
      "blockedBy": [],
      "wave": 1,
      "zone": [
        "src/ZiTech.App/UI/Effects/",
        "src/ZiTech.App/UI/Shell.xaml",
        "src/ZiTech.App/UI/Controls/",
        "src/ZiTech.App/UI/Autocomplete/",
        "src/ZiTech.App/Views/Calc/NormView.cs",
        "src/ZiTech.App/Views/Catalogs/CatalogsView.xaml",
        "src/ZiTech.App/Views/Home/HomeView.xaml",
        "src/ZiTech.App/Views/StepText/RichTextEditor.xaml",
        "src/ZiTech.App/Shell/BuiltIn/ProcessInfoView.xaml",
        "tests/ZiTech.App.Tests/ThemeTests.cs",
        "tests/ZiTech.App.Tests/ThemeRepaintTests.cs",
        "tests/ZiTech.App.Tests/IconContrastTests.cs",
        "tests/ZiTech.App.Tests/Controls/"
      ],
      "review": "да — фундамент",
      "model": "сильная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "02",
      "title": "Панель быстрого доступа и короткая лента",
      "requirements": [
        "G07",
        "G13",
        "G16",
        "G17",
        "G18",
        "A01",
        "R15i",
        "R16i"
      ],
      "blockedBy": [
        "01"
      ],
      "wave": 2,
      "zone": [
        "src/ZiTech.App/Shell/",
        "src/ZiTech.App/UI/Ribbon/",
        "src/ZiTech.App/MainWindow.xaml",
        "src/ZiTech.App/MainWindow.xaml.cs",
        "src/ZiTech.App/ViewModels/",
        "src/ZiTech.App/Views/Calc/CalcRibbon.cs",
        "src/ZiTech.App/Views/Catalogs/CatalogsUiModule.cs",
        "src/ZiTech.App/Views/Documents/DocumentsController.cs",
        "src/ZiTech.App/Views/GlobalSearch/",
        "src/ZiTech.App/Views/Help/",
        "src/ZiTech.App/Views/Kompas/KompasController.cs",
        "src/ZiTech.App/Views/Search/",
        "src/ZiTech.App/Views/Settings/ToolsUiModule.cs",
        "src/ZiTech.App/Views/StepText/StepTextModule.cs",
        "src/ZiTech.App/Views/Navigator/ProcessRibbonContributor.cs",
        "src/ZiTech.App/Views/Home/HomeView.xaml.cs",
        "src/ZiTech.Core/Calc/",
        "src/ZiTech.Storage/AppSettings.cs",
        "tests/ZiTech.Tests/Calc/",
        "tests/ZiTech.App.Tests/RibbonAndProvidersTests.cs",
        "tests/ZiTech.App.Tests/RibbonCommandsTests.cs",
        "tests/ZiTech.App.Tests/ShellFlowTests.cs",
        "tests/ZiTech.App.Tests/CalcUiTests.cs",
        "tests/ZiTech.App.Tests/Shell/"
      ],
      "review": "да — фундамент",
      "model": "сильная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "03",
      "title": "Ресурсы в дереве сворачиваются, без выбора «Вид»",
      "requirements": [
        "G10",
        "G11",
        "R16i"
      ],
      "blockedBy": [
        "01"
      ],
      "wave": 2,
      "zone": [
        "src/ZiTech.App/Views/Navigator/NavigatorTree.cs",
        "src/ZiTech.App/Views/Navigator/ProcessNavigator.cs",
        "src/ZiTech.App/Views/Navigator/NavigatorModule.cs",
        "src/ZiTech.App/Views/Navigator/ProcessActions.cs",
        "tests/ZiTech.App.Tests/NavigatorTests.cs",
        "tests/ZiTech.App.Tests/Navigator/"
      ],
      "review": "нет",
      "model": "обычная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "04",
      "title": "Карточка операции: станок, исполнитель, оснастка в одном месте + эскиз",
      "requirements": [
        "R10",
        "G12",
        "G14",
        "G15",
        "R05",
        "R06",
        "R08",
        "R15i",
        "R16i"
      ],
      "blockedBy": [
        "01"
      ],
      "wave": 2,
      "zone": [
        "src/ZiTech.App/Views/Attributes/",
        "src/ZiTech.App/Views/Editors/OperationResources.cs",
        "src/ZiTech.App/Views/Editors/ResourceCards.cs",
        "src/ZiTech.App/Views/Sketches/",
        "src/ZiTech.App/UI/Autocomplete/Appliers/",
        "notes.md",
        "src/ZiTech.Core/Validation/",
        "tests/ZiTech.Tests/Validation/",
        "tests/ZiTech.App.Tests/Attributes/",
        "tests/ZiTech.App.Tests/EditorsTests.cs",
        "tests/ZiTech.App.Tests/SketchesUiTests.cs"
      ],
      "review": "да — правка ресурсов операции (данные пользователя, undo)",
      "model": "сильная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "05",
      "title": "Подсказочный маршрут разработки ТП",
      "requirements": [
        "R09",
        "R11",
        "R12",
        "G08",
        "G09",
        "R15i"
      ],
      "blockedBy": [
        "02",
        "04"
      ],
      "wave": 3,
      "zone": [
        "src/ZiTech.Core/Workflow/",
        "src/ZiTech.App/Views/Workflow/",
        "src/ZiTech.App/MainWindow.xaml",
        "src/ZiTech.App/MainWindow.xaml.cs",
        "src/ZiTech.App/App.xaml.cs",
        "src/ZiTech.App/Views/Attributes/AttributeSources.cs",
        "tests/ZiTech.Tests/Workflow/",
        "tests/ZiTech.App.Tests/Workflow/"
      ],
      "review": "нет",
      "model": "сильная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "06",
      "title": "Ровные экраны: переход, тексты, карты, настройки, панели",
      "requirements": [
        "R05",
        "R06",
        "R07",
        "R08",
        "G03",
        "G04",
        "G15",
        "R15i"
      ],
      "blockedBy": [
        "01"
      ],
      "wave": 3,
      "zone": [
        "src/ZiTech.App/Views/Document/",
        "src/ZiTech.App/Views/Technology/",
        "src/ZiTech.App/Views/Documents/",
        "DocumentsController.cs",
        "src/ZiTech.App/Views/Settings/SettingsView.xaml",
        "src/ZiTech.App/Views/Settings/SettingsView.xaml.cs",
        "src/ZiTech.App/Views/Calc/ModesView.xaml",
        "src/ZiTech.App/Views/Calc/ModesView.xaml.cs",
        "src/ZiTech.App/Views/Check/",
        "src/ZiTech.App/Views/SourceData/",
        "src/ZiTech.App/Views/StepText/NodeTextView.cs",
        "src/ZiTech.App/Views/StepText/ParametersView.xaml",
        "src/ZiTech.App/Views/Editors/ResourceListView.xaml",
        "src/ZiTech.App/Views/Editors/ResourceListView.xaml.cs",
        "src/ZiTech.App/Views/Home/HomeView.xaml",
        "src/ZiTech.App/Views/Catalogs/",
        "CatalogsUiModule.cs",
        "tests/ZiTech.App.Tests/DocumentsUiTests.cs",
        "tests/ZiTech.App.Tests/ToolsUiTests.cs",
        "tests/ZiTech.App.Tests/Advice/",
        "tests/ZiTech.App.Tests/Screens/"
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
    "found": 9,
    "fixed": 8,
    "deferred": 0,
    "items": [
      "«свернуть все узлы разом» — не просили, не добавлено"
    ]
  },
  "concerns": [],
  "blind": null,
  "beats": [
    "2026-10-29T00:31:05+05:00",
    "2026-10-29T00:31:25+05:00",
    "2026-10-29T00:31:26+05:00",
    "2026-10-29T00:31:50+05:00",
    "2026-10-29T00:31:51+05:00",
    "2026-10-29T00:34:33+05:00",
    "2026-10-29T00:34:55+05:00",
    "2026-10-29T00:57:53+05:00",
    "2026-10-29T01:14:53+05:00",
    "2026-10-29T01:29:58+05:00",
    "2026-10-29T03:25:20+05:00",
    "2026-10-29T03:26:31+05:00",
    "2026-10-29T03:26:37+05:00",
    "2026-10-29T03:28:16+05:00",
    "2026-10-29T03:28:17+05:00",
    "2026-10-29T03:28:24+05:00"
  ],
  "rev": 19,
  "waiting": null,
  "waits": [
    {
      "kind": "briefing",
      "from": "2026-10-29T00:31:51+05:00",
      "to": "2026-10-29T00:34:33+05:00"
    },
    {
      "kind": "spec",
      "from": "2026-10-29T00:57:53+05:00",
      "to": "2026-10-29T01:14:53+05:00"
    }
  ],
  "log": [
    {
      "t": "2026-10-29T00:31:05+05:00",
      "k": "init"
    },
    {
      "t": "2026-10-29T00:31:25+05:00",
      "k": "stage",
      "id": "manifest",
      "act": "start"
    },
    {
      "t": "2026-10-29T00:31:50+05:00",
      "k": "stage",
      "id": "briefing",
      "act": "start"
    },
    {
      "t": "2026-10-29T00:31:51+05:00",
      "k": "ask",
      "kind": "briefing",
      "note": "четыре вопроса — вид сценария, карточка операции, макет до кода, хвосты прошлой сборки"
    },
    {
      "t": "2026-10-29T00:34:33+05:00",
      "k": "answered",
      "kind": "briefing"
    },
    {
      "t": "2026-10-29T00:34:55+05:00",
      "k": "gate",
      "g": "G1",
      "ok": false,
      "open": 20,
      "total": 20
    },
    {
      "t": "2026-10-29T00:34:55+05:00",
      "k": "stage",
      "id": "spec",
      "act": "start"
    },
    {
      "t": "2026-10-29T00:57:53+05:00",
      "k": "ask",
      "kind": "spec",
      "note": "макет нового интерфейса — жду «ок» или правки"
    },
    {
      "t": "2026-10-29T01:14:53+05:00",
      "k": "answered",
      "kind": "spec"
    },
    {
      "t": "2026-10-29T03:25:20+05:00",
      "k": "tier",
      "v": "T2"
    },
    {
      "t": "2026-10-29T03:26:31+05:00",
      "k": "gate",
      "g": "G2",
      "ok": false,
      "found": 9,
      "fixed": 8,
      "deferred": 0
    },
    {
      "t": "2026-10-29T03:26:37+05:00",
      "k": "stage",
      "id": "plan",
      "act": "start"
    },
    {
      "t": "2026-10-29T03:28:16+05:00",
      "k": "tickets",
      "n": 6
    },
    {
      "t": "2026-10-29T03:28:17+05:00",
      "k": "gate",
      "g": "G3",
      "ok": false,
      "problems": 1
    },
    {
      "t": "2026-10-29T03:28:24+05:00",
      "k": "tickets",
      "n": 6
    },
    {
      "t": "2026-10-29T03:28:24+05:00",
      "k": "gate",
      "g": "G3",
      "ok": true,
      "problems": 0
    }
  ],
  "reqList": [
    {
      "id": "R01",
      "text": "«убрать баги с пересекающимися блоками»",
      "status": "in-ticket"
    },
    {
      "id": "R02",
      "text": "«Много где блоки ввода, кнопки и тд пересекают части интерфейса»",
      "status": "in-ticket"
    },
    {
      "id": "R03",
      "text": "«поля для ввода текста должны быть явными, тоесть более контрастными»",
      "status": "in-ticket"
    },
    {
      "id": "R04",
      "text": "«(возьми более тёмные швета которые уже используются)»",
      "status": "in-ticket"
    },
    {
      "id": "R05",
      "text": "«надо переработать интерфейс»",
      "status": "in-ticket"
    },
    {
      "id": "R06",
      "text": "«сейчас много где просто пол экрана не занято»",
      "status": "in-ticket"
    },
    {
      "id": "R07",
      "text": "«гдето наоборот»",
      "status": "in-ticket"
    },
    {
      "id": "R08",
      "text": "«нужна некоторая унификация блоков интерфейса»",
      "status": "in-ticket"
    },
    {
      "id": "R09",
      "text": "«хочется чтобы написание технологии было более понятно»",
      "status": "in-ticket"
    },
    {
      "id": "R10",
      "text": "«сейчас добление профессии в одном блоке, нащначение вы другом. Это бесит»",
      "status": "in-ticket"
    },
    {
      "id": "R11",
      "text": "«на основании нразличных методичек, рекомендаций, учебников и тд продумай сценарий разработки тезнологического процесса»",
      "status": "in-ticket"
    },
    {
      "id": "R12",
      "text": "«чтобы программа интуитивно показывала интерфейсом что нужно сейчас ввести, выбрать и тд»",
      "status": "in-ticket"
    },
    {
      "id": "R13i",
      "text": "(подразумевается, скриншот) выделенная вкладка-«пилюля» («Ресурсы», «Оборудование-Профессия») налезает на рамку контейнера",
      "status": "in-ticket"
    },
    {
      "id": "R14i",
      "text": "(подразумевается) обе темы — тёмная по умолчанию и светлая — после переделки выглядят одинаково исправно",
      "status": "in-ticket"
    },
    {
      "id": "R15i",
      "text": "(подразумевается) подсказки при наведении и при вводе работают на всех новых и перенесённых полях и кнопках",
      "status": "in-ticket"
    },
    {
      "id": "R16i",
      "text": "(подразумевается) старые .zit открываются, ничего из уже сделанного не пропадает",
      "status": "in-ticket"
    },
    {
      "id": "G01",
      "text": "«4 ок» — полосу прокрутки списка подсказок нельзя тянуть мышью",
      "status": "in-ticket"
    },
    {
      "id": "G02",
      "text": "«4 ок» — заголовки размера 14 не следуют настройке шрифта",
      "status": "in-ticket"
    },
    {
      "id": "G03",
      "text": "«4 ок» — предпросмотр карт строится дважды",
      "status": "in-ticket"
    },
    {
      "id": "G04",
      "text": "«4 ок» — «Текст технологии» показывает операции, исключённые из МК",
      "status": "in-ticket"
    },
    {
      "id": "G05",
      "text": "«стиль оставь такойже»",
      "status": "in-ticket"
    },
    {
      "id": "G06",
      "text": "«найди на гитхаб скилл, который поможет тебе в переработке интерфейса … чтобы данный скилл вылечил детские болячки»",
      "status": "in-ticket"
    },
    {
      "id": "G07",
      "text": "«убери функцию скрин 1» — выбор «Компоновка»",
      "status": "in-ticket"
    },
    {
      "id": "G08",
      "text": "«сделай эту полосу опциональной» — полоса шагов включается/выключается",
      "status": "in-ticket"
    },
    {
      "id": "G09",
      "text": "«покажи что это не важная часть дерева, а просто подсказки. Спусти её вниз и явно пометь что это подсказочный маршрут»",
      "status": "in-ticket"
    },
    {
      "id": "G10",
      "text": "«вот эту информацию бы сделать так, чтобы она скрывалась в дереве … можно както свернуть» — станок/профессия/оснастка под операцией",
      "status": "in-ticket"
    },
    {
      "id": "G11",
      "text": "«скрин 4 - убери эту функцию» — «Вид: порядок операций»",
      "status": "in-ticket"
    },
    {
      "id": "G12",
      "text": "«сделай в этой области возможность ппросмотра эскиза для этой операции»",
      "status": "in-ticket"
    },
    {
      "id": "G13",
      "text": "«перенеси строку поиска в самый ввверх, там где вкладки»",
      "status": "in-ticket"
    },
    {
      "id": "G14",
      "text": "«Разряд сделай не обазательно заполняемой»",
      "status": "in-ticket"
    },
    {
      "id": "G15",
      "text": "«всё хорошо» — макет принят",
      "status": "in-ticket"
    },
    {
      "id": "G16",
      "text": "«есть повторяющийся или пустой интерфейс … выведи его (венуть, сохранить открыть и тд) на самой верхней строке, как у инвентора»",
      "status": "in-ticket"
    },
    {
      "id": "G17",
      "text": "«Если после этого в вкладках будет мало функционала, то можещь их обЪединять или придумать логичные новые функции»",
      "status": "in-ticket"
    },
    {
      "id": "G18",
      "text": "«Не плоди бесполезные копирующие кнопки (это касается и приложения в целом), вводи только то, что реально поможет значительно ускорить работу»",
      "status": "in-ticket"
    }
  ],
  "gates": {
    "G1": {
      "ok": false,
      "at": "2026-10-29T00:34:55+05:00",
      "open": 20,
      "total": 20
    },
    "G2": {
      "ok": false,
      "at": "2026-10-29T03:26:31+05:00",
      "found": 9,
      "fixed": 8,
      "deferred": 0
    },
    "G3": {
      "ok": true,
      "at": "2026-10-29T03:28:24+05:00",
      "problems": 0
    }
  },
  "result": null
}
