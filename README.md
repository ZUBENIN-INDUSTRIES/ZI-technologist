# ZI-технолог

САПР ТП для Windows 11: разработка технологических процессов механообработки и комплект технологической
документации по ЕСТД (ГОСТ 3.1xxx). Офлайн, весь интерфейс по-русски, тёмная тема в стиле ZI-scope.
Формат проекта — `.zit` (ZIP: `process.json` + эскизы и вложения).

## Что нужно

- Windows 10/11 x64.
- [.NET SDK 8](https://dotnet.microsoft.com/download/dotnet/8.0) (версия закреплена в `global.json`: 8.0.4xx и новее в линейке 8.0).
- Интернет — только при первой сборке, чтобы NuGet скачал пакеты. Программе сеть не нужна.

## Сборка, проверка, запуск

```powershell
# сборка
dotnet build ZiTech.sln -c Debug

# проверка — одна команда: сборка без предупреждений nullable и все тесты
dotnet build ZiTech.sln -warnaserror:nullable && dotnet test ZiTech.sln

# тесты одной области
dotnet test ZiTech.sln --filter FullyQualifiedName~ZiTech.Tests.Core

# запуск
dotnet run --project src/ZiTech.App
```

Запущенная программа блокирует папку `bin/` — закройте её перед сборкой.
Готовый exe: `src/ZiTech.App/bin/Debug/net8.0-windows/ZI-technologist.exe`.

Параметры командной строки: пути к файлам `.zit` — открыть их; `--settings <путь>` — взять настройки
из своего файла вместо `%AppData%\ZI-technologist\settings.json` (удобно для проверок).

## Где что хранится

| Что | Где |
|---|---|
| настройки, последние файлы | `%AppData%\ZI-technologist\settings.json` |
| автосохранение (восстановление после сбоя) | `%LocalAppData%\ZI-technologist\Recovery` |
| блокировки открытых документов | `%LocalAppData%\ZI-technologist\Locks` |

## Устройство

```
src/ZiTech.Core            модель ТП, правила, расчёты, команды правки (отмена) — без WPF
src/ZiTech.Storage         .zit, настройки, последние файлы, автосохранение, IProcessImporter
src/ZiTech.Catalogs        справочники (SQLite), импорт/экспорт XLSX
src/ZiTech.Documents       карты ГОСТ → модель страниц → PDF / XLSX
src/ZiTech.Import.Timeline чтение .tdoc
src/ZiTech.Kompas          связь с КОМПАС-3D (COM)
src/ZiTech.App             WPF-оболочка: лента, вкладки, панели, тема
tests/ZiTech.Tests         xUnit: Core, Storage, Documents, Import
tests/ZiTech.App.Tests     xUnit: сборка ленты, провайдеры, сценарии оболочки
```

Модуль подключается одной строкой `services.AddXxx()` в `App.ConfigureServices` (`src/ZiTech.App/App.xaml.cs`).
Функции добавляются через точки расширения в `src/ZiTech.App/Shell/`, не правя оболочку:

| Точка | Что даёт |
|---|---|
| `IRibbonContributor` | кнопки ленты (вкладка, группа, иконка Fluent, подсказка, горячая клавиша, меню ▾) |
| `IEditorTabProvider` | вкладки редактора для выбранного объекта (корень ТП, операция, переход…) |
| `INavigatorProvider` | дерево ТП слева (последний зарегистрированный заменяет встроенное) |
| `IBottomPanelProvider`, `IRightPanelProvider` | вкладки нижней и правой панелей |
| `IStatusBarItemProvider` | элементы строки состояния |
| `IProcessImporter` (Storage) | чтение чужих форматов в «Открыть» |
| `IShell` | активный документ, открытие/сохранение, сообщения, служебные вкладки |

Все изменения модели — только через `DocumentViewModel.Execute(IEditCommand)` (готовые команды — `ProcessOps`),
тогда работают «Отменить/Повторить» и пометка «•» у изменённой вкладки.

## Зависимости (лицензии)

WPF-UI (MIT), CommunityToolkit.Mvvm (MIT), Microsoft.Extensions.DependencyInjection (MIT),
Microsoft.Data.Sqlite (MIT), PDFsharp (MIT), ClosedXML (MIT), OpenMcdf (MPL-2.0, без изменений), xUnit (Apache-2.0).
