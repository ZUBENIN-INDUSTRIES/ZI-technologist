window.STATE =
{
  "version": 2,
  "slug": "zi-technologist",
  "dir": "2026-10-23-zi-technologist--wip",
  "title": "ZI-технолог — САПР ТП, аналог Timeline 2013 для Windows 11",
  "mode": "semi",
  "depth": "normal",
  "tier": "T3",
  "briefFile": "2026-10-23-brief.md",
  "memoryFile": "AGENTS.md",
  "memoryOwner": "autopilot",
  "skillDir": "C:/Users/user/.agents/skills/autopilot",
  "baseCommit": null,
  "startedAt": "2026-10-23T17:57:04+05:00",
  "updatedAt": "2026-10-24T00:50:55+05:00",
  "finishedAt": null,
  "stages": [
    {
      "id": "preflight",
      "status": "done",
      "startedAt": "2026-10-23T17:57:04+05:00",
      "finishedAt": "2026-10-23T17:57:16+05:00"
    },
    {
      "id": "manifest",
      "status": "done",
      "startedAt": "2026-10-23T17:57:16+05:00",
      "finishedAt": "2026-10-23T17:57:56+05:00"
    },
    {
      "id": "briefing",
      "status": "done",
      "startedAt": "2026-10-23T17:57:56+05:00",
      "finishedAt": "2026-10-24T00:42:40+05:00"
    },
    {
      "id": "spec",
      "status": "done",
      "startedAt": "2026-10-24T00:42:40+05:00",
      "finishedAt": "2026-10-24T00:47:00+05:00"
    },
    {
      "id": "plan",
      "status": "active",
      "startedAt": "2026-10-24T00:47:00+05:00"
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
    "total": 51,
    "done": 0,
    "inTicket": 49,
    "inSpec": 0,
    "placeholder": 0,
    "deferred": 2,
    "dropped": 0
  },
  "tickets": [
    {
      "id": "01",
      "title": "Каркас: решение, модель ТП, .zit, оболочка окна в стиле ZI-scope",
      "requirements": [
        "R01",
        "R29",
        "R30",
        "R34",
        "R42i",
        "R41i",
        "G06",
        "R31",
        "R07",
        "R08",
        "R35",
        "R36",
        "R37"
      ],
      "blockedBy": [],
      "wave": 1,
      "zone": [
        "ZiTech.sln",
        "src/ZiTech.Core/",
        "src/ZiTech.Storage/",
        "src/ZiTech.App/",
        "tests/ZiTech.Tests/",
        "README.md"
      ],
      "review": "да — фундамент",
      "model": "сильная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "02",
      "title": "Навигатор ТП и редакторы корня, операции, ресурсов",
      "requirements": [
        "R09",
        "R10",
        "R11",
        "R12",
        "R13",
        "A01",
        "G03"
      ],
      "blockedBy": [
        "01"
      ],
      "wave": 2,
      "zone": [
        "src/ZiTech.App/Views/Navigator/",
        "src/ZiTech.App/Views/Editors/",
        "src/ZiTech.Core/Ops/",
        "tests/ZiTech.Tests/Ops/"
      ],
      "review": "да — фундамент",
      "model": "сильная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "03",
      "title": "Текст перехода с размерами, допусками, шероховатостью, резьбой",
      "requirements": [
        "R10",
        "R05"
      ],
      "blockedBy": [
        "02"
      ],
      "wave": 3,
      "zone": [
        "src/ZiTech.Core/Text/",
        "src/ZiTech.App/Views/StepText/",
        "src/ZiTech.App/Views/Dialogs/",
        "tests/ZiTech.Tests/Text/"
      ],
      "review": "нет",
      "model": "сильная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "04",
      "title": "Справочники: SQLite, окно справочников, выбор по F2, Excel",
      "requirements": [
        "R24",
        "R31"
      ],
      "blockedBy": [
        "01"
      ],
      "wave": 2,
      "zone": [
        "src/ZiTech.Catalogs/",
        "src/ZiTech.App/Views/Catalogs/",
        "tests/ZiTech.Tests/Catalogs/"
      ],
      "review": "нет",
      "model": "обычная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "05",
      "title": "Режимы, нормирование, исходные данные, заготовка и КИМ; справочники в карточках",
      "requirements": [
        "R22",
        "R23",
        "G08",
        "G02",
        "R24"
      ],
      "blockedBy": [
        "02",
        "04"
      ],
      "wave": 3,
      "zone": [
        "src/ZiTech.Core/Calc/",
        "src/ZiTech.App/Views/Calc/",
        "src/ZiTech.App/Views/SourceData/",
        "tests/ZiTech.Tests/Calc/"
      ],
      "review": "нет",
      "model": "обычная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "06",
      "title": "Движок карт ГОСТ: МК, ОК, КЭ, ОКК, ТЛ → PDF и XLSX",
      "requirements": [
        "R15",
        "R16",
        "R17",
        "R18",
        "R19",
        "R05",
        "R27",
        "R32"
      ],
      "blockedBy": [
        "01"
      ],
      "wave": 2,
      "zone": [
        "src/ZiTech.Documents/",
        "tests/ZiTech.Tests/Documents/"
      ],
      "review": "да — фундамент",
      "model": "сильная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "07",
      "title": "Комплект карт, применяемость, лист согласования, предпросмотр, «Сформировать»",
      "requirements": [
        "R14",
        "R20",
        "A02",
        "R27",
        "R32"
      ],
      "blockedBy": [
        "02",
        "06"
      ],
      "wave": 3,
      "zone": [
        "src/ZiTech.App/Views/Documents/",
        "tests/ZiTech.Tests/DocumentsUi/"
      ],
      "review": "нет",
      "model": "обычная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "08",
      "title": "Импорт файлов Timeline .tdoc",
      "requirements": [
        "R06"
      ],
      "blockedBy": [
        "01"
      ],
      "wave": 2,
      "zone": [
        "src/ZiTech.Import.Timeline/",
        "tests/ZiTech.Tests/Import/"
      ],
      "review": "нет",
      "model": "сильная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "09",
      "title": "Связь с КОМПАС-3D",
      "requirements": [
        "G05"
      ],
      "blockedBy": [
        "01"
      ],
      "wave": 2,
      "zone": [
        "src/ZiTech.Kompas/",
        "src/ZiTech.App/Views/Kompas/",
        "tests/ZiTech.Tests/Kompas/"
      ],
      "review": "нет",
      "model": "сильная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "10",
      "title": "Эскизы операций и КЭ",
      "requirements": [
        "R25"
      ],
      "blockedBy": [
        "02",
        "09"
      ],
      "wave": 3,
      "zone": [
        "src/ZiTech.App/Views/Sketches/",
        "tests/ZiTech.Tests/Sketches/"
      ],
      "review": "нет",
      "model": "обычная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "11",
      "title": "Проверка ТП, поиск и замена, настройки, автосохранение",
      "requirements": [
        "G02",
        "R26",
        "R41i"
      ],
      "blockedBy": [
        "02"
      ],
      "wave": 3,
      "zone": [
        "src/ZiTech.Core/Validation/",
        "src/ZiTech.Core/Search/",
        "src/ZiTech.App/Views/Check/",
        "src/ZiTech.App/Views/Search/",
        "src/ZiTech.App/Views/Settings/",
        "src/ZiTech.Storage/Autosave/",
        "tests/ZiTech.Tests/Validation/"
      ],
      "review": "нет",
      "model": "обычная",
      "status": "pending",
      "retries": 0,
      "repairs": 0
    },
    {
      "id": "12",
      "title": "Установщик, переносная сборка, соответствие Timeline и заводским САПР",
      "requirements": [
        "R33",
        "R37",
        "R02",
        "G07",
        "G04",
        "R04",
        "R21",
        "R28",
        "G01",
        "R38",
        "R39",
        "R40"
      ],
      "blockedBy": [
        "02",
        "03",
        "04",
        "05",
        "06",
        "07",
        "08",
        "09",
        "10",
        "11"
      ],
      "wave": 4,
      "zone": [
        "installer/",
        "publish.ps1",
        "docs/parity.md",
        "docs/ui-mapping.md",
        "README.md"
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
    "found": 7,
    "fixed": 7,
    "deferred": 0,
    "items": []
  },
  "concerns": [],
  "blind": null,
  "beats": [
    "2026-10-23T17:57:04+05:00",
    "2026-10-23T17:57:16+05:00",
    "2026-10-23T17:57:29+05:00",
    "2026-10-23T17:57:56+05:00",
    "2026-10-23T17:58:29+05:00",
    "2026-10-23T18:01:09+05:00",
    "2026-10-23T18:20:01+05:00",
    "2026-10-24T00:40:57+05:00",
    "2026-10-24T00:42:40+05:00",
    "2026-10-24T00:46:09+05:00",
    "2026-10-24T00:46:59+05:00",
    "2026-10-24T00:47:00+05:00",
    "2026-10-24T00:50:49+05:00",
    "2026-10-24T00:50:50+05:00",
    "2026-10-24T00:50:55+05:00"
  ],
  "rev": 17,
  "waiting": null,
  "waits": [
    {
      "kind": "briefing",
      "from": "2026-10-23T17:58:29+05:00",
      "to": "2026-10-23T18:01:09+05:00"
    },
    {
      "kind": "briefing",
      "from": "2026-10-24T00:40:57+05:00",
      "to": "2026-10-24T00:42:40+05:00"
    }
  ],
  "log": [
    {
      "t": "2026-10-23T17:57:04+05:00",
      "k": "init"
    },
    {
      "t": "2026-10-23T17:57:16+05:00",
      "k": "stage",
      "id": "manifest",
      "act": "start"
    },
    {
      "t": "2026-10-23T17:57:56+05:00",
      "k": "stage",
      "id": "briefing",
      "act": "start"
    },
    {
      "t": "2026-10-23T17:58:29+05:00",
      "k": "ask",
      "kind": "briefing",
      "note": "раунд 1: прокликать Timeline, перенести .tdoc и карты, стек"
    },
    {
      "t": "2026-10-23T18:01:09+05:00",
      "k": "answered",
      "kind": "briefing"
    },
    {
      "t": "2026-10-24T00:40:57+05:00",
      "k": "ask",
      "kind": "briefing",
      "note": "подтвердить опись functions.md и объём: функции платной версии Timeline"
    },
    {
      "t": "2026-10-24T00:42:40+05:00",
      "k": "answered",
      "kind": "briefing"
    },
    {
      "t": "2026-10-24T00:42:40+05:00",
      "k": "gate",
      "g": "G1",
      "ok": false,
      "open": 50,
      "total": 51
    },
    {
      "t": "2026-10-24T00:42:40+05:00",
      "k": "stage",
      "id": "spec",
      "act": "start"
    },
    {
      "t": "2026-10-24T00:46:09+05:00",
      "k": "tier",
      "v": "T3"
    },
    {
      "t": "2026-10-24T00:46:59+05:00",
      "k": "gate",
      "g": "G2",
      "ok": true,
      "found": 7,
      "fixed": 7,
      "deferred": 0
    },
    {
      "t": "2026-10-24T00:47:00+05:00",
      "k": "stage",
      "id": "plan",
      "act": "start"
    },
    {
      "t": "2026-10-24T00:50:49+05:00",
      "k": "tickets",
      "n": 12
    },
    {
      "t": "2026-10-24T00:50:50+05:00",
      "k": "gate",
      "g": "G3",
      "ok": false,
      "problems": 1
    },
    {
      "t": "2026-10-24T00:50:55+05:00",
      "k": "tickets",
      "n": 12
    },
    {
      "t": "2026-10-24T00:50:55+05:00",
      "k": "gate",
      "g": "G3",
      "ok": true,
      "problems": 0
    }
  ],
  "reqList": [
    {
      "id": "R01",
      "text": "«создать свою программу-аналог для Windows 11»",
      "status": "in-ticket"
    },
    {
      "id": "R02",
      "text": "«с полным функционалом Timeline»",
      "status": "in-ticket"
    },
    {
      "id": "R03",
      "text": "«затем расширить её новыми функциями (список пользователь даст)»",
      "status": "deferred",
      "why": "список даст пользователь после паритета (Вне рамок)"
    },
    {
      "id": "R04",
      "text": "«Не декомпилировать и не копировать её код, ресурсы и справочники — только изучать поведение и интерфейс и писать всё своё»",
      "status": "in-ticket"
    },
    {
      "id": "R05",
      "text": "«Сами формы ГОСТ можно воспроизводить: это открытые стандарты»",
      "status": "in-ticket"
    },
    {
      "id": "R06",
      "text": "«Формат .tdoc изучите, чтобы сделать импорт старых файлов в новую программу»",
      "status": "in-ticket"
    },
    {
      "id": "R07",
      "text": "«Верхняя лента: Создать, Открыть, Сохранить, Домой, Сформировать (документацию), Инструменты, Помощь»",
      "status": "in-ticket"
    },
    {
      "id": "R08",
      "text": "«Документы открываются во вкладках»",
      "status": "in-ticket"
    },
    {
      "id": "R09",
      "text": "«Слева дерево ТП: изделие → операции с номерами»",
      "status": "in-ticket"
    },
    {
      "id": "R10",
      "text": "«Внутри операций, видимо, переходы, оборудование, оснастка, инструмент»",
      "status": "in-ticket"
    },
    {
      "id": "R11",
      "text": "«Кнопки добавления, перемещения уровней»",
      "status": "in-ticket"
    },
    {
      "id": "R12",
      "text": "«Справа вкладки «Информация о ТП», «Исходные данные», «Трудовое нормирование»»",
      "status": "in-ticket"
    },
    {
      "id": "R13",
      "text": "«Информация о ТП: обозначение изделия, обозначение техдокументации, стадия проектирования (литеры)»",
      "status": "in-ticket"
    },
    {
      "id": "R14",
      "text": "«Комплект технологических карт, вкладки «Комплект карт», «Применяемость», «Лист согласования»»",
      "status": "in-ticket"
    },
    {
      "id": "R15",
      "text": "«ТЛ (ГОСТ 3.1105-84 ф.3)»",
      "status": "in-ticket"
    },
    {
      "id": "R16",
      "text": "«МК горизонтальная (ГОСТ 3.1118-82 ф.2-1)»",
      "status": "in-ticket"
    },
    {
      "id": "R17",
      "text": "«ОК (ГОСТ 3.1404-86 ф.3-2а)»",
      "status": "in-ticket"
    },
    {
      "id": "R18",
      "text": "«КЭ (ГОСТ 3.1105-84 ф.7-7а)»",
      "status": "in-ticket"
    },
    {
      "id": "R19",
      "text": "«ОК контроля (ГОСТ 3.1502-85)»",
      "status": "in-ticket"
    },
    {
      "id": "R20",
      "text": "«Опции: объединять ОК в один документ, сквозная нумерация, номер первой страницы»",
      "status": "in-ticket"
    },
    {
      "id": "R21",
      "text": "«Составьте docs/functions.md: каждый экран, поле, справочник, кнопка, выходная форма. Получите подтверждение пользователя»",
      "status": "in-ticket"
    },
    {
      "id": "R22",
      "text": "«исходные данные» (экран)",
      "status": "in-ticket"
    },
    {
      "id": "R23",
      "text": "«трудовое нормирование»",
      "status": "in-ticket"
    },
    {
      "id": "R24",
      "text": "«справочники оборудования, инструмента и материалов»",
      "status": "in-ticket"
    },
    {
      "id": "R25",
      "text": "«эскизы»",
      "status": "in-ticket"
    },
    {
      "id": "R26",
      "text": "«Инструменты, настройки»",
      "status": "in-ticket"
    },
    {
      "id": "R27",
      "text": "«вид сформированных карт» — «сравнивать со снимками оригинала»",
      "status": "in-ticket"
    },
    {
      "id": "R28",
      "text": "«Предложите стек и архитектуру и согласуйте с пользователем»",
      "status": "in-ticket"
    },
    {
      "id": "R29",
      "text": "«на современной архитектуре»",
      "status": "in-ticket"
    },
    {
      "id": "R30",
      "text": "«с дизайнкодом как у проекта C:\\my files\\github\\viewer-lumenera-infinity-4»",
      "status": "in-ticket"
    },
    {
      "id": "R31",
      "text": "«хранение в SQLite или JSON-проектах»",
      "status": "in-ticket"
    },
    {
      "id": "R32",
      "text": "«карты ГОСТ в PDF (QuestPDF) и XLSX (ClosedXML)»",
      "status": "in-ticket"
    },
    {
      "id": "R33",
      "text": "«установщик (Inno Setup или MSIX)»",
      "status": "in-ticket"
    },
    {
      "id": "R34",
      "text": "«Всё должно работать офлайн на Windows 11»",
      "status": "in-ticket"
    },
    {
      "id": "R35",
      "text": "«Делайте программу по этапам, каждый этап можно запустить и проверить»",
      "status": "in-ticket"
    },
    {
      "id": "R36",
      "text": "«Ведите git в рабочей папке. Коммит после каждого этапа»",
      "status": "in-ticket"
    },
    {
      "id": "R37",
      "text": "«В README.md описывайте, как собрать и запустить»",
      "status": "in-ticket"
    },
    {
      "id": "R38",
      "text": "«Общение с пользователем — на русском»",
      "status": "in-ticket"
    },
    {
      "id": "R39",
      "text": "«Файлы из ВМ (пример .tdoc, сформированные карты в PDF/Excel/Word, файл справки, если есть) попросите пользователя перенести в рабочую папку»",
      "status": "in-ticket"
    },
    {
      "id": "R40",
      "text": "«Не вводите пароли гостевой ОС и не используйте VBoxManage guestcontrol с учётными данными»",
      "status": "in-ticket"
    },
    {
      "id": "R41i",
      "text": "(подразумевается) собственный формат проекта: создать, сохранить, открыть файл ТП новой программы",
      "status": "in-ticket"
    },
    {
      "id": "R42i",
      "text": "(подразумевается) весь интерфейс программы на русском",
      "status": "in-ticket"
    },
    {
      "id": "G01",
      "text": "«посмтори, может есть готовые опенсорс решения, можешь опираться на них»",
      "status": "in-ticket"
    },
    {
      "id": "G02",
      "text": "«построй переработанную современную, автоматизированную программу»",
      "status": "in-ticket"
    },
    {
      "id": "G03",
      "text": "«схожа по интерфейсу с программами, которые использую на заводах»",
      "status": "in-ticket"
    },
    {
      "id": "G04",
      "text": "«Чтобы после тренировки в этом человек мог адаптироваться к продуктам от сименс, аутодекс, аскон для написания технологий машиностроения»",
      "status": "in-ticket"
    },
    {
      "id": "G05",
      "text": "«надо чтобы была в первую очередь хорошая связка с КОМПАС 3д»",
      "status": "in-ticket"
    },
    {
      "id": "G06",
      "text": "«формат наших файлов будект .zit»",
      "status": "in-ticket"
    },
    {
      "id": "G07",
      "text": "«я разрешаю переструктурировать так, как считаешь нужным. самое главное чтобы с нашей программой можно было получать такойже результат (и лучше)»",
      "status": "in-ticket"
    },
    {
      "id": "G08",
      "text": "(на предложение) расчёт режимов резания, норм времени, заготовки, КИМ и нормы расхода — «ок»",
      "status": "in-ticket"
    },
    {
      "id": "G09",
      "text": "(на предложение) сборочные ТП с операцией «Комплектование» — отложить на следующую очередь — «ок»",
      "status": "deferred",
      "why": "пользователь: «ок» на предложение отложить"
    }
  ],
  "gates": {
    "G1": {
      "ok": false,
      "at": "2026-10-24T00:42:40+05:00",
      "open": 50,
      "total": 51
    },
    "G2": {
      "ok": true,
      "at": "2026-10-24T00:46:59+05:00",
      "found": 7,
      "fixed": 7,
      "deferred": 0
    },
    "G3": {
      "ok": true,
      "at": "2026-10-24T00:50:55+05:00",
      "problems": 0
    }
  },
  "result": null
}
