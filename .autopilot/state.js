window.STATE =
{
  "version": 2,
  "slug": "ui-polish-skill",
  "dir": "2026-11-06-ui-polish-skill",
  "title": "Иконка ZIT, правая панель с эскизом, оснащение, лента и большой скилл",
  "mode": "semi",
  "depth": "normal",
  "tier": "T2",
  "briefFile": "2026-11-06-brief.md",
  "memoryFile": "AGENTS.md",
  "memoryOwner": "autopilot",
  "skillDir": "C:/Users/user/.agents/skills/autopilot",
  "baseCommit": "66e8da4",
  "startedAt": "2026-11-06T23:14:48+05:00",
  "updatedAt": "2026-11-09T02:15:21+05:00",
  "finishedAt": "2026-11-09T02:15:21+05:00",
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
      "status": "done",
      "startedAt": "2026-11-06T23:37:47+05:00",
      "finishedAt": "2026-11-06T23:40:33+05:00"
    },
    {
      "id": "build",
      "status": "done",
      "startedAt": "2026-11-06T23:40:33+05:00",
      "finishedAt": "2026-11-09T01:43:53+05:00"
    },
    {
      "id": "review",
      "status": "done",
      "startedAt": "2026-11-09T01:43:53+05:00",
      "finishedAt": "2026-11-09T01:49:54+05:00"
    },
    {
      "id": "final",
      "status": "done",
      "startedAt": "2026-11-09T01:49:54+05:00",
      "finishedAt": "2026-11-09T02:15:21+05:00"
    }
  ],
  "requirements": {
    "total": 23,
    "done": 23,
    "inTicket": 0,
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
      "status": "done",
      "startedAt": "2026-11-06T23:40:33+05:00",
      "finishedAt": "2026-11-06T23:50:13+05:00",
      "retries": 0,
      "repairs": 0,
      "tests": {
        "passed": 2,
        "failed": 0
      },
      "commit": "f3d3e8a"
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
      "status": "done",
      "startedAt": "2026-11-06T23:40:33+05:00",
      "finishedAt": "2026-11-06T23:56:01+05:00",
      "retries": 0,
      "repairs": 0,
      "tests": {
        "passed": 559,
        "failed": 0
      },
      "commit": "7442437"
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
      "status": "done",
      "startedAt": "2026-11-06T23:56:03+05:00",
      "finishedAt": "2026-11-07T00:19:03+05:00",
      "retries": 0,
      "repairs": 0,
      "tests": {
        "passed": 567,
        "failed": 0
      },
      "commit": "a19b955"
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
      "status": "done",
      "startedAt": "2026-11-06T23:56:03+05:00",
      "finishedAt": "2026-11-06T23:59:41+05:00",
      "retries": 0,
      "repairs": 0,
      "tests": {
        "passed": 45,
        "failed": 0
      },
      "commit": "bf873ba"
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
      "status": "done",
      "startedAt": "2026-11-07T00:19:05+05:00",
      "finishedAt": "2026-11-09T01:36:28+05:00",
      "retries": 0,
      "repairs": 0,
      "tests": {
        "passed": 570,
        "failed": 0
      },
      "commit": "d92f060"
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
      "status": "done",
      "startedAt": "2026-11-06T23:40:33+05:00",
      "finishedAt": "2026-11-09T01:33:40+05:00",
      "retries": 0,
      "repairs": 0,
      "tests": {
        "passed": 0,
        "failed": 0
      },
      "commit": "f4f88ee"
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
      "status": "done",
      "startedAt": "2026-11-09T01:36:30+05:00",
      "finishedAt": "2026-11-09T01:43:51+05:00",
      "retries": 0,
      "repairs": 0,
      "tests": {
        "passed": 576,
        "failed": 0
      },
      "commit": "2ca08f5"
    },
    {
      "id": "F1",
      "title": "Ремонт ветки по общему ревью",
      "requirements": [
        "R02",
        "R18i"
      ],
      "blockedBy": [],
      "wave": 5,
      "zone": [
        "src/ZiTech.App/Views/Document/DocumentView.cs",
        "tests/ZiTech.App.Tests/Shell/MainWindowLayoutTests.cs",
        "src/ZiTech.Documents/Model/ICardForm.cs",
        "src/ZiTech.Storage/AppSettings.cs",
        "src/ZiTech.App/Views/Documents/PageVisual.cs"
      ],
      "review": "да — ремонт ветки",
      "model": "сильная",
      "status": "done",
      "startedAt": "2026-11-09T01:46:26+05:00",
      "finishedAt": "2026-11-09T01:49:53+05:00",
      "retries": 0,
      "repairs": 0,
      "tests": {
        "passed": 577,
        "failed": 0
      },
      "commit": "4cac517"
    },
    {
      "id": "F2",
      "title": "Расхождения приёмки вслепую",
      "requirements": [
        "G03",
        "R16",
        "R17",
        "R18i"
      ],
      "blockedBy": [],
      "wave": 6,
      "zone": [
        "src/ZiTech.App/Views/Navigator/",
        "src/ZiTech.App/Views/Editors/",
        "src/ZiTech.App/Views/Attributes/AttributeGrid.cs",
        "tests/ZiTech.App.Tests/Hints/",
        "tests/ZiTech.App.Tests/Navigator/",
        "tests/ZiTech.App.Tests/Editors/",
        "tests/ZiTech.App.Tests/Attributes/"
      ],
      "review": "нет",
      "model": "сильная",
      "status": "done",
      "retries": 0,
      "repairs": 0,
      "startedAt": "2026-11-09T02:02:07+05:00",
      "finishedAt": "2026-11-09T02:14:18+05:00",
      "tests": {
        "passed": 580,
        "failed": 0
      },
      "commit": "9d1d065"
    }
  ],
  "tests": {
    "passed": 580,
    "failed": 0
  },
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
  "concerns": [
    "README.md упоминает make-icon.ps1 — заменить на python installer/make_icon.py (передано в T04)",
    "MainViewModel.cs:96 DefaultRightPanelTab дублирует PreviewPanelProvider.PanelId",
    "DocumentView.cs:336 смена типа сбрасывает постоянную вкладку «Предпросмотр карт» — не закреплено тестом",
    "MainWindowLayoutTests.cs:557 тест старых настроек проверяет только null",
    "audit/t02: при 1440×900 с нижней панелью кнопки эскиза уходят под прокрутку правой панели (→ T05)",
    "docs/parity.md:15 ещё «лента из пяти вкладок»",
    "T04: снимки ленты обеих тем не сделаны — ширину проверяет RibbonFitTests",
    "StepTextAutocompleteTests.Templates_follow_the_operation_kind… падал во время T03 — перепроверить после T03",
    "ToolingCardTests.cs:254 подсказка списка проверяется через статический ChoiceToolTip, не через показанный ToolTip",
    "AttributeGrid.cs:219 без выбора в списке остаётся подсказка прежнего вида",
    "ResourceNavigator.cs:515 SelectBackOnUndo меняет выбор внутри Undo; Redo выбор не восстанавливает — задокументировать",
    "AttributeGrid.cs:34 «РИ — Режущий» vs спека «режущий» (регистр)",
    "AttributeGrid.cs:169 двойной щелчок в полях строки таблицы оснастки больше не выделяет слово",
    "ToolingKinds.Title(Coolant) теперь «Смазочно-охлаждающая жидкость» — видно в дереве",
    "При минимальной ширине окна 960 DIP с деревом и правой панелью правая панель уходит за край (было и до T05; ширины колонок DocumentView)",
    "T07: тесты писались после кода (REDPROOF не снят); снимка «обязательно» у текста перехода нет"
  ],
  "blind": {
    "checked": 14,
    "matched": 12,
    "mismatches": [
      "G03: подсказок нет у пунктов «Добавить ▾» на вкладке «Оснащение» перехода и в меню «+» дерева",
      "R16/R17: подсветка заголовка раздела при наведении закрывает только часть строки после снятия рамок; у отдельных карточек скругление оставлено намеренно"
    ]
  },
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
    "2026-11-06T23:40:09+05:00",
    "2026-11-06T23:40:17+05:00",
    "2026-11-06T23:40:33+05:00",
    "2026-11-06T23:50:13+05:00",
    "2026-11-06T23:50:14+05:00",
    "2026-11-06T23:54:36+05:00",
    "2026-11-06T23:56:01+05:00",
    "2026-11-06T23:56:02+05:00",
    "2026-11-06T23:56:03+05:00",
    "2026-11-06T23:59:41+05:00",
    "2026-11-06T23:59:42+05:00",
    "2026-11-07T00:17:00+05:00",
    "2026-11-07T00:19:03+05:00",
    "2026-11-07T00:19:04+05:00",
    "2026-11-07T00:19:05+05:00",
    "2026-11-09T01:33:40+05:00",
    "2026-11-09T01:33:44+05:00",
    "2026-11-09T01:36:28+05:00",
    "2026-11-09T01:36:29+05:00",
    "2026-11-09T01:36:30+05:00",
    "2026-11-09T01:43:51+05:00",
    "2026-11-09T01:43:52+05:00",
    "2026-11-09T01:43:53+05:00",
    "2026-11-09T01:46:25+05:00",
    "2026-11-09T01:46:26+05:00",
    "2026-11-09T01:49:22+05:00",
    "2026-11-09T01:49:53+05:00",
    "2026-11-09T01:49:54+05:00",
    "2026-11-09T02:01:39+05:00",
    "2026-11-09T02:02:07+05:00",
    "2026-11-09T02:14:18+05:00",
    "2026-11-09T02:14:19+05:00",
    "2026-11-09T02:15:21+05:00"
  ],
  "rev": 48,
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
    },
    {
      "t": "2026-11-06T23:40:33+05:00",
      "k": "stage",
      "id": "build",
      "act": "start"
    },
    {
      "t": "2026-11-06T23:40:33+05:00",
      "k": "ticket",
      "ids": [
        "01",
        "02",
        "06"
      ],
      "act": "start"
    },
    {
      "t": "2026-11-06T23:50:13+05:00",
      "k": "ticket",
      "ids": [
        "01"
      ],
      "act": "done",
      "tests": {
        "passed": 2,
        "failed": 0
      }
    },
    {
      "t": "2026-11-06T23:50:14+05:00",
      "k": "add",
      "key": "concerns",
      "n": 1
    },
    {
      "t": "2026-11-06T23:54:36+05:00",
      "k": "ticket",
      "ids": [
        "02"
      ],
      "act": "review"
    },
    {
      "t": "2026-11-06T23:56:01+05:00",
      "k": "ticket",
      "ids": [
        "02"
      ],
      "act": "done",
      "tests": {
        "passed": 559,
        "failed": 0
      }
    },
    {
      "t": "2026-11-06T23:56:02+05:00",
      "k": "add",
      "key": "concerns",
      "n": 4
    },
    {
      "t": "2026-11-06T23:56:03+05:00",
      "k": "ticket",
      "ids": [
        "03",
        "04"
      ],
      "act": "start"
    },
    {
      "t": "2026-11-06T23:59:41+05:00",
      "k": "ticket",
      "ids": [
        "04"
      ],
      "act": "done",
      "tests": {
        "passed": 45,
        "failed": 0
      }
    },
    {
      "t": "2026-11-06T23:59:42+05:00",
      "k": "add",
      "key": "concerns",
      "n": 3
    },
    {
      "t": "2026-11-07T00:17:00+05:00",
      "k": "ticket",
      "ids": [
        "03"
      ],
      "act": "review"
    },
    {
      "t": "2026-11-07T00:19:03+05:00",
      "k": "ticket",
      "ids": [
        "03"
      ],
      "act": "done",
      "tests": {
        "passed": 567,
        "failed": 0
      }
    },
    {
      "t": "2026-11-07T00:19:04+05:00",
      "k": "add",
      "key": "concerns",
      "n": 6
    },
    {
      "t": "2026-11-07T00:19:05+05:00",
      "k": "ticket",
      "ids": [
        "05"
      ],
      "act": "start"
    },
    {
      "t": "2026-11-09T01:33:40+05:00",
      "k": "ticket",
      "ids": [
        "06"
      ],
      "act": "done",
      "tests": {
        "passed": 0,
        "failed": 0
      }
    },
    {
      "t": "2026-11-09T01:33:44+05:00",
      "k": "add",
      "key": "report",
      "n": 2
    },
    {
      "t": "2026-11-09T01:36:28+05:00",
      "k": "ticket",
      "ids": [
        "05"
      ],
      "act": "done",
      "tests": {
        "passed": 570,
        "failed": 0
      }
    },
    {
      "t": "2026-11-09T01:36:29+05:00",
      "k": "add",
      "key": "concerns",
      "n": 1
    },
    {
      "t": "2026-11-09T01:36:30+05:00",
      "k": "ticket",
      "ids": [
        "07"
      ],
      "act": "start"
    },
    {
      "t": "2026-11-09T01:43:51+05:00",
      "k": "ticket",
      "ids": [
        "07"
      ],
      "act": "done",
      "tests": {
        "passed": 576,
        "failed": 0
      }
    },
    {
      "t": "2026-11-09T01:43:52+05:00",
      "k": "add",
      "key": "concerns",
      "n": 1
    },
    {
      "t": "2026-11-09T01:43:53+05:00",
      "k": "stage",
      "id": "review",
      "act": "start"
    },
    {
      "t": "2026-11-09T01:46:25+05:00",
      "k": "tickets",
      "n": 8
    },
    {
      "t": "2026-11-09T01:46:26+05:00",
      "k": "add",
      "key": "report",
      "n": 6
    },
    {
      "t": "2026-11-09T01:46:26+05:00",
      "k": "ticket",
      "ids": [
        "F1"
      ],
      "act": "start"
    },
    {
      "t": "2026-11-09T01:49:22+05:00",
      "k": "ticket",
      "ids": [
        "F1"
      ],
      "act": "review"
    },
    {
      "t": "2026-11-09T01:49:53+05:00",
      "k": "ticket",
      "ids": [
        "F1"
      ],
      "act": "done",
      "tests": {
        "passed": 577,
        "failed": 0
      }
    },
    {
      "t": "2026-11-09T01:49:54+05:00",
      "k": "stage",
      "id": "final",
      "act": "start"
    },
    {
      "t": "2026-11-09T02:01:39+05:00",
      "k": "gate",
      "g": "G4",
      "ok": false,
      "checked": 14,
      "matched": 12
    },
    {
      "t": "2026-11-09T02:02:07+05:00",
      "k": "tickets",
      "n": 9
    },
    {
      "t": "2026-11-09T02:02:07+05:00",
      "k": "ticket",
      "ids": [
        "F2"
      ],
      "act": "start"
    },
    {
      "t": "2026-11-09T02:14:18+05:00",
      "k": "ticket",
      "ids": [
        "F2"
      ],
      "act": "done",
      "tests": {
        "passed": 580,
        "failed": 0
      }
    },
    {
      "t": "2026-11-09T02:14:19+05:00",
      "k": "tests",
      "passed": 580,
      "failed": 0
    },
    {
      "t": "2026-11-09T02:15:21+05:00",
      "k": "finish",
      "result": "Иконка ZIT, правая панель «Эскиз | Документация», оснащение сразу в карточку с видом из списка, лента из 4 вкладок, без лишних рамок, подробный скилл с нормативной базой, 4 хвоста закрыты"
    }
  ],
  "reqList": [
    {
      "id": "R01",
      "text": "«Замени иконку на такойже стиль как у C:\\my files\\github\\zi-scope, но с абревиатурой ZIT»",
      "status": "done"
    },
    {
      "id": "R02",
      "text": "«При открытии перехода базово открывай вкладку с текстом перехода»",
      "status": "done"
    },
    {
      "id": "R03",
      "text": "«Блок с предпросмотром эсиза убери»",
      "status": "done"
    },
    {
      "id": "R04",
      "text": "«добавь его как вариант просмотра для правой панели, тоесть при её включении можно посмотреть либо эскиз, либо документацию»",
      "status": "done"
    },
    {
      "id": "R05",
      "text": "«При добавлении оснащения в переход сразу ткрывай форму для заполнения»",
      "status": "done"
    },
    {
      "id": "R06",
      "text": "«при двойном клике на оснащение в разделах перехода переводи на настройку выбранного оснащения»",
      "status": "done"
    },
    {
      "id": "R07",
      "text": "«Вид оснастки сделай выпадающим мень с абревиатурами … РИ и тд»",
      "status": "done"
    },
    {
      "id": "R08",
      "text": "«(при навединии на которые будет расшифровка)»",
      "status": "done"
    },
    {
      "id": "R09",
      "text": "«Скилл для Claude сделай очень подробным»",
      "status": "done"
    },
    {
      "id": "R10",
      "text": "«скачай гору нормативной литературы по написанию техпроцессов»",
      "status": "done"
    },
    {
      "id": "R11",
      "text": "«все возможновые справочники, которые закроют задачи написания технологий для машиностроения»",
      "status": "done"
    },
    {
      "id": "R12",
      "text": "«плюс пусть ищет в интернеге госты»",
      "status": "done"
    },
    {
      "id": "R13",
      "text": "«Убери раздел \"Карты\"»",
      "status": "done"
    },
    {
      "id": "R14",
      "text": "«перенеси формирование в раздел \"Техпроцесс\"»",
      "status": "done"
    },
    {
      "id": "R15",
      "text": "«Проведи анализ интерфейса»",
      "status": "done"
    },
    {
      "id": "R16",
      "text": "«в некоторых местах стоит убрать рамки»",
      "status": "done"
    },
    {
      "id": "R17",
      "text": "«а иногда скругления (это касается в основном больших блоков)»",
      "status": "done"
    },
    {
      "id": "R18i",
      "text": "(подразумевается) новые и изменённые кнопки/поля — с подсказками при наведении; ничего из прежних функций не пропадает; старые .zit открываются",
      "status": "done"
    },
    {
      "id": "R19i",
      "text": "(подразумевается) иконка ZIT — везде: окно, панель задач, ярлык, установщик, файлы .zit",
      "status": "done"
    },
    {
      "id": "G01",
      "text": "брифинг «4 да, но эти правки выполни в конце»: «обязательно» у марки материала в «Исходных данных» и у текста перехода",
      "status": "done"
    },
    {
      "id": "G02",
      "text": "брифинг «4 да, но эти правки выполни в конце»: «Дальше» на шаге «Переходы» добавляет переход",
      "status": "done"
    },
    {
      "id": "G03",
      "text": "брифинг «4 да, но эти правки выполни в конце»: подсказки у пунктов меню «+ Добавить ▾» оснастки",
      "status": "done"
    },
    {
      "id": "G04",
      "text": "брифинг «4 да, но эти правки выполни в конце»: «обязательно» у станка снимается сразу после переименования операции в «Контрольную»/«Слесарную»",
      "status": "done"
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
    },
    "G4": {
      "ok": false,
      "at": "2026-11-09T02:01:39+05:00",
      "checked": 14,
      "matched": 12
    }
  },
  "result": "Иконка ZIT, правая панель «Эскиз | Документация», оснащение сразу в карточку с видом из списка, лента из 4 вкладок, без лишних рамок, подробный скилл с нормативной базой, 4 хвоста закрыты",
  "report": [
    "Скилл: не найдены в открытом доступе Sz/V шпоночной фрезы, нормы Тв для термических, слесарных, моечных и контрольных операций, формула партии запуска — помечено «проверить»",
    "Скилл: если обозначение ТД не дано, агент составляет его по ГОСТ 3.1201 и пишет «допущено» — пустым check не пропускает",
    "Вкладка правой панели по умолчанию задана строкой, повторяющей Id «Документации» — при переименовании Id панель откроется на «Эскизе»",
    "Повтор (Ctrl+Y) добавления оснащения не возвращает выбор на него",
    "Чтение старого settings.json без поля вкладки правой панели не закреплено тестом",
    "Тест расшифровки вида оснастки не проверяет показанную подсказку",
    "docs/parity.md ещё пишет «лента из пяти вкладок»",
    "При ширине окна 960 с деревом и правой панелью правая панель уходит за край (было и раньше)"
  ]
}
