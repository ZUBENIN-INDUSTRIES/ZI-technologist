# 12 — Установщик, переносная сборка, соответствие Timeline и заводским САПР

**Требования:** R33, R37, R02, G07, G04, R04, R21, R28, G01, R38, R39, R40
**Зависит от:** 02, 03, 04, 05, 06, 07, 09, 10, 11
**Зона:** `installer/` · `publish.ps1` · `src/ZiTech.Import.Timeline/` · `ZiTech.sln` · `src/ZiTech.App/App.xaml.cs` (одна строка) · `docs/parity.md` · `docs/ui-mapping.md` · `README.md`
**Волна:** 4
**Ревью:** нет
**Модель:** обычная

## Что должно заработать

`publish.ps1` собирает self-contained `ZI-technologist.exe` (win-x64) в `dist\`, Inno Setup-скрипт делает установщик с ярлыками, ассоциацией `.zit` и удалением. `docs/parity.md` — каждая функция описи Timeline → где она в ZI-технологе или строка «Вне рамок». `docs/ui-mapping.md` — элементы ZI-технолога ↔ ВЕРТИКАЛЬ / Teamcenter / Fusion.

## Из брифа, дословно

> «установщик (Inno Setup или MSIX)»
> «Чтобы после тренировки в этом человек мог адаптироваться к продуктам от сименс, аутодекс, аскон»
> «самое главное чтобы с нашей программой можно было получать такойже результат (и лучше)»

## Разделы спецификации

Истории 3.1, 31, 32, 34, 35, 35a, 35b.

## Критерии приёмки

- [ ] `publish.ps1` → `dist\ZI-technologist\ZI-technologist.exe` запускается на машине без .NET
- [ ] `installer\ZI-technologist.iss` (Inno Setup 6): Program Files, ярлыки, ассоциация `.zit` с иконкой, деинсталляция; README — как собрать (`winget install JRSoftware.InnoSetup`); сборка проверена, если Inno Setup установлен
- [ ] `docs/parity.md` покрывает все разделы `docs/functions.md` §1–§12
- [ ] `docs/ui-mapping.md` по паттернам `docs/research.md` §3
- [ ] Поиск по репозиторию: нет ресурсов, строк справочников и иконок Timeline (R04)
- [ ] README: сборка, тесты, запуск, установщик, КОМПАС
- [ ] Пустой проект `src/ZiTech.Import.Timeline` и вызов `AddTimelineImport()` удалены из решения (импорт .tdoc снят пользователем); интерфейс `IProcessImporter` остаётся
