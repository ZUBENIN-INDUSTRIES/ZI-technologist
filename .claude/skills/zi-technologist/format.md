# Формат JSON техпроцесса для `zitagent pack`

## Оглавление

- Корень и что можно не писать
- Шапка ТП и исходные данные
- Узлы дерева: операция, переход, комментарий, ТИ
- Ресурсы: станок, исполнитель, оснастка
- Текст перехода: сегменты
- Режимы и нормы
- Эскизы, чертежи, 3D-модели
- Чего не делать

Готовый пример — `example-process.json` рядом. Полная схема — файл `.zit` любой готовой ТП: `zitagent unpack <файл.zit>`.

## Корень и что можно не писать

Корень — либо сам объект `process`, либо обёртка `{"format":"zit","version":1,"process":{…}}`. Имена полей — camelCase,
значения перечислений — camelCase-строки (`"fixture"`, `"round"`, `"turning"`).

Любое поле можно опустить — подставится умолчание. `id` не писать: создаются сами. `cards` (комплект карт) и `approvals`
(лист согласования) не писать: подставится комплект нового ТП (ТЛ, МК, ОК, КЭ) и пять подписей. `number` у операций и
переходов можно опустить и собрать с `--renumber` (операции 005, 010…, переходы 1, 2…).

## Шапка ТП и исходные данные

```json
"info": { "productDesignation": "АБВГ.715311.002", "productName": "Втулка",
          "documentDesignation": "АБВГ.10101.00002", "organization": "ZI Industries", "note": "" },
"source": {
  "materials": [ { "name": "Круг", "grade": "Сталь 45", "standard": "ГОСТ 1050-2013",
                   "shape": "round", "blankSize": "Ø55×85", "blankLength": null, "blankMass": null } ],
  "part": { "name": "", "designation": "", "mass": 0.9 }
}
```

- `documentDesignation` пустое или «Новая технология» — проверка считает незаполненным.
- `shape`: `none`, `round`, `hexagon`, `sheet`, `forging`, `casting`, `square`, `strip`, `pipe`. Марки и сортамент — `find Material`, `find Blank`.
- Масса детали `part.mass` (кг) нужна для КИМ; масса и норма заготовки считаются программой при открытии карточки материала.

## Узлы дерева: операция, переход, комментарий, ТИ

Тип узла — поле `"$type"` первым: `operation` (только в корне `children`), `step` (в `children` операции),
`comment`, `instruction`.

```json
{ "$type": "operation", "number": "010", "code": "4110", "name": "Токарная", "iotNumber": "",
  "workshop": "", "section": "", "workplace": "", "koid": 1,
  "equipment": [ … ], "workers": [ … ], "tooling": [ … ],
  "children": [ { "$type": "step", … } ], "norm": { … } }

{ "$type": "step", "number": "1", "text": { "segments": [ … ] }, "tooling": [ … ], "mode": { … }, "norm": { … } }

{ "$type": "comment", "text": { "segments": [ … ] } }
```

Код и наименование операции — `find Operation <слово>`; там же `ProfessionCodes` (типовые профессии) и `EquipmentType`.

## Ресурсы: станок, исполнитель, оснастка

```json
"equipment": [ { "code": "16", "name": "Токарно-винторезный станок", "model": "16К20",
                 "cncDevice": "", "inventoryNo": "", "maxSpindleRpm": 1600, "maxPowerKw": 11 } ],
"workers":   [ { "professionCode": "19149", "profession": "Токарь", "grade": "3", "kr": 1, "kpc": 1 } ],
"tooling":   [ { "kind": "fixture", "name": "Патрон 3-кулачковый", "designation": "", "standard": "ГОСТ 2675-80", "quantity": 1 } ]
```

- Станок — `find Equipment <модель или вид>`: `code` — колонка кода, `model`, `maxSpindleRpm` ← `MaxRpm`, `maxPowerKw` ← `MaxPowerKw` (по паспорту проверяются режимы).
- Профессия — `find Profession <слово>`: `professionCode` — код ОК 016-94, разряд `grade` — строка, диапазон в `Grade`. Разряд не обязателен.
- `kind` оснастки: `fixture` (приспособление), `cuttingTool`, `auxTool`, `measuringTool`, `special`, `locksmith`, `material`, `coolant`. Поиск: `find Fixture|CuttingTool|AuxTool|MeasuringTool|Material|Coolant <слово>`.
- Оснастка операции (`operation.tooling`) — то, что стоит всю операцию (патрон, тиски); инструмент перехода — в `step.tooling`.
- Станок не обязателен у операций «Контроль…», «Слесарная…»; профессия обязательна у всех.

## Текст перехода: сегменты

Текст — список сегментов. Простой вариант — один `run` с готовой фразой. Размеры и шероховатости лучше объектами:
тогда в картах они печатаются по ЕСКД (Ø, допуск, значок Ra).

| `$type` | Поля |
|---|---|
| `run` | `text`, `bold` |
| `dimension` | `nominal` (число), `diameter` (Ø), `deviation` («h9», «H7»), `grade` (квалитет числом), `hole`, `upper`/`lower` (числовые отклонения, мм) |
| `roughness` | `parameter` («Ra», «Rz»), `value` |
| `thread` | `type` («M»), `diameter`, `pitch`, `tolerance` («6g»), `leftHand`, `internal`, `length` |
| `angle` | `degrees`, `minutes`, `seconds` |
| `formTolerance` | `symbol`, `value`, `bases` |
| `quantity` | `value`, `unit`, `upper`, `lower` |

Типовые формулировки — `find StepTemplate <глагол>` («Точить поверхность …», «Сверлить отверстие …»): `{…}` в шаблоне —
место для размера.

## Режимы и нормы

```json
"mode": { "kind": "turning", "values": {
  "D": { "value": 55, "unit": "мм" }, "L": { "value": 80, "unit": "мм" }, "l1": { "value": 3, "unit": "мм" },
  "t": { "value": 2.5, "unit": "мм" }, "i": { "value": 1, "unit": "" },
  "So": { "value": 0.3, "unit": "мм/об" }, "V": { "value": 120, "unit": "м/мин" } } }
```

- `kind` и его параметры — `zitagent modes` (`turning`, `drilling`, `milling`, `grinding`, …; `none` — без режима).
- Задай исходные (D, L, l1, t, i, So, V) — `pack --recalc` досчитает n, Sм, To и строку режима теми же формулами, что
  кнопка «Рассчитать» в программе, и проверит n и N по паспорту станка.
- Норма операции: `"norm": { "tv": 0.8, "tpz": 12, "batchSize": 50 }` — Тв, Тп.з. (мин), партия; То берётся из переходов,
  Тшт считает программа. `tshtManual` — только если Тшт задано вручную.

## Эскизы, чертежи, 3D-модели

Только если у агента есть сами файлы картинок (JPG/PNG от пользователя, извлечённые из старого ТП и т.п.).
Рисовать или придумывать эскиз нельзя. Нет файлов — поле не заполняй: эскиз добавит технолог в программе.

`.zit` — ZIP: `process.json` и рядом ресурсы. Картинку описывают ссылкой в JSON и кладут в архив под тем же именем.

```json
"source": {
  "drawings": [ { "title": "Чертеж 1", "fileName": "attachments/3f2a…c1.png", "originalPath": "Вал.png" } ],
  "models":   [ { "title": "3D модель 1", "fileName": "attachments/9b7e…04.png" } ]
},
{ "$type": "operation", …, "sketches": [ { "title": "Эскиз 1", "fileName": "sketches/5d1c…a8.jpg" } ] }
```

- `fileName` — путь в архиве: эскизы операции — `sketches/<guid>.<расширение>`, чертежи и модели — `attachments/<guid>.<расширение>`.
  Guid — любой новый (32 hex без дефисов), расширение — как у исходного файла в нижнем регистре.
- `pack` ссылки сохраняет, а сами файлы не кладёт. После `pack` допиши их в архив под теми же именами и запусти `check`:

```python
import zipfile
files = {"sketches/5d1c…a8.jpg": r"C:\…\эскиз 005.jpg"}       # имя в архиве -> файл на диске
with zipfile.ZipFile("out.zit", "a", zipfile.ZIP_DEFLATED) as z:
    have = set(z.namelist())
    for arc, path in files.items():
        if arc not in have: z.write(path, arc)
    proc = z.read("process.json").decode("utf-8-sig")
assert all(a in proc for a in files), "ссылка на картинку потерялась"
```

- Проверка: у операции с эскизом пропадает замечание «нет эскиза, а карта эскизов включена в комплект».
- Повторный `pack` пересоздаёт архив без картинок — после него допиши их снова.

## Чего не делать

- Не выдумывать коды профессий, операций, станков: только из `find`. Нет в справочнике — оставь `code`/`professionCode` пустым и скажи пользователю.
- Не писать `id`, `cards`, `approvals` вручную.
- Не ссылаться в `sketches`/`drawings`/`models` на файл, которого нет в архиве: ссылка будет битой.
- Не ставить `modeLineManual: true` — тогда строку режима программа не пересчитывает.
