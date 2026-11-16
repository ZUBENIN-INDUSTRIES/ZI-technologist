# Размер чертежа КОМПАС как ссылка в технологии — план и границы

Исследование API: `kompas-dimensions.md` рядом. Решения пользователя (2026-11-16):
- способ указания: (А) щелчок по размеру на эскизе-картинке чертежа; (Б) «размер, выделенный в КОМПАС» — вторая кнопка;
- обновление: и кнопкой «Обновить из КОМПАС», и по таймеру с настраиваемым интервалом;
- размер удалён из чертежа → в технологии остаётся последнее значение с пометкой «ссылка потеряна», можно перепривязать;
- КОМПАС — v23 Study; тестовый чертёж — `tests/fixtures/kompas/shaft-dims.cdw`.

## Части и кто что пишет

| Часть | Зона | Модель |
|---|---|---|
| K1 ядро: типы снимка чертежа, ссылка в модели, карта «лист → пиксель», движок сверки | `src/ZiTech.Core/Drawings/`, `src/ZiTech.Core/Text/RichText.cs` (поле ссылки у `DimensionObj`), `src/ZiTech.Core/Model/Resources.cs` (поле источника у `Sketch`), тесты `tests/ZiTech.Tests/Drawings/` | Fable |
| K2 мост: чтение чертежа, габариты надписей, выделенный размер, экспорт PNG | `src/ZiTech.Kompas/`, тесты `tests/ZiTech.Tests/Kompas/` (пропуск без КОМПАС) | Opus |
| K3 интерфейс: слой щелчков на эскизе, кнопка (Б), «Обновить», таймер, пометки в тексте | `src/ZiTech.App/` | Opus |
| K4 документы: скилл `format.md`, AGENTS, ADR, PROGRESS | документы | Sonnet |

## Договор K1 ↔ K2 (пространство имён `ZiTech.Core.Drawings`)

```csharp
/// Прямоугольник в мм листа КОМПАС (начало — низ-лево листа, ось Y вверх).
public readonly record struct RectMm(double X1, double Y1, double X2, double Y2);

/// Вид размера.
public enum DrawingDimensionKind { Linear, Diametral, Radial, Angular, Other }

/// Размер чертежа, как его прочитал мост.
public sealed record DrawingDimension(
    long Id,                 // IDrawingObject1.Id — устойчив внутри файла
    int ViewNumber,          // номер вида
    DrawingDimensionKind Kind,
    int Sign,                // 0 нет, 1 Ø, 2 □, 3 R, 4 M (IDimensionText.Sign)
    double Nominal,          // NominalValue (угол — градусы)
    string NominalText,      // как на чертеже, со знаком ° уже раскрытым
    string Tolerance,        // квалитет «k6» или ""
    double? Upper, double? Lower,   // отклонения, мм (null — нет)
    string Prefix, string Suffix,
    string Anchor,           // отпечаток геометрии привязки в координатах вида, округление 0,01 мм, для запасного сопоставления
    RectMm? TextRect);       // габарит надписи в мм листа (null, если не запрашивали)

/// Снимок чертежа.
public sealed record DrawingSnapshot(
    string Path,
    RectMm DocumentGabarit,  // GetDocumentGabarit — именно его покрывает PNG
    IReadOnlyList<DrawingDimension> Dimensions,
    DateTime ReadAtUtc);
```

Мост (`IKompasBridge`, K2) добавляет:
- `Task<DrawingSnapshot?> ReadDrawingAsync(string cdwPath, bool withTextRects)` — открыть невидимым (или взять уже открытый у пользователя документ с тем же путём — живое состояние), прочитать все виды и размеры, закрыть только то, что открыл сам;
- `Task<(string Path, DrawingDimension Dimension)?> ReadSelectedDimensionAsync()` — первый выделенный размер активного 2D-документа пользователя (учесть: пока открыт скрытый документ, `ActiveDocument` — он);
- `ExportSheetPngAsync` — починить многолистовой чертёж (`MultiPageOutput = 2`), вернуть и картинку, и всё нужное для карты: `Task<(byte[] Png, RectMm Gabarit, double Dpi)?> ExportSheetAsync(string cdwPath, int dpi = 200)`.

Ядро (K1) добавляет:
- `SheetPixelMap(RectMm gabarit, double dpi, int pixelWidth, int pixelHeight)` — `ToPixel(x, y)`, `ToPixelRect(RectMm)`, `HitTest(...)`; формула из исследования (поле ≈0,5 мм, центрирование по ширине, Y вниз);
- ссылка у размера в тексте: `DimensionObj.Link : DrawingLink?` (необязательное, старые `.zit` открываются) — откуда (`SketchId` эскиза и путь `.cdw`), `ObjectId`, `ViewNumber`, `Kind`, `Anchor`, `Status` (`Ok | Changed | Lost`), `CheckedAtUtc`; значения размера в самом `DimensionObj` — последний снимок;
- источник у эскиза: `Sketch.Source : SketchDrawingSource?` — путь `.cdw`, dpi, габарит документа и список «Id размера → прямоугольник надписи в мм» на момент снимка картинки;
- `DimensionSync`: по процессу и функции `string → DrawingSnapshot?` строит план: для каждой ссылки — без изменений / изменился (что именно) / потерян / перепривязан запасным сопоставлением (тот же вид + вид размера + Anchor, ровно один кандидат), и одну команду правки (один шаг отмены), которая обновляет значения и статусы; плюс создание `DimensionObj` со ссылкой из `DrawingDimension` (номинал, Ø/R, квалитет, отклонения как в чертеже).

Печать в картах: размер со ссылкой печатается как обычный размер (ссылка не видна).

## Статус (для продолжения после сжатия контекста)

- ✔ Исследование — коммит `67fbe3b`; ✔ автосохранение файла проекта — `1da2b07` (отдельная просьба пользователя).
- ✔ K1 ядро — `f19bf70`; ✔ K2 мост — `a6d00fe` (проверка 326 + 318 зелёная).
- ✔ K3 интерфейс — `07adff7`; ✔ K4 документы — сделан.
- Заметки K1/K2 для K3: угловые и `Other` размеры ссылкой не делаются (`LinkedDimensionFactory.Create` → null); `DrawingLinkStatus.Changed` снимается командой `DimensionSync.Acknowledge`; ориентироваться на `SyncPlan.HasChanges`/`Command`, не на статусы; `DimensionSync` не обновляет `Sketch.Source` и PNG — это K3 (через `ExportSheetAsync` + `SketchDrawingSource.From`); `ReadSelectedDimensionAsync` отвечает «КОМПАС занят», пока открыт скрытый документ — не вызывать параллельно с чтением; тесты моста — в `tests/ZiTech.App.Tests/Kompas/`.
- Дальше K3 (Opus, `src/ZiTech.App`):
  - на эскизе из КОМПАС (вкладка «Эскизы» и «Эскиз» правой панели) режим «Размеры чертежа»: подсветка прямоугольников при наведении, щелчок вставляет размер-ссылку в текст текущего перехода (в позицию курсора, иначе в конец);
  - кнопка (Б) «Размер из КОМПАС» — вставить выделенный в КОМПАС размер;
  - «Обновить из КОМПАС» (кнопка в ленте/QAT по правилам без дублей) + настройка `AppSettings.KompasSyncMinutes` (0 = выкл.) — план DimensionSync → одна команда; при изменениях пересъёмка картинки эскиза и `Sketch.Source`; отчёт в «Сообщения»;
  - пометки в тексте перехода у ссылок: изменён / потерян (с действием «перепривязать» — щелчок по размеру на эскизе); подсказки ко всему новому.
- Затем K4 (Sonnet): скилл `format.md` (поле ссылки), AGENTS.md, ADR, PROGRESS; приёмка в живом КОМПАС на `shaft-dims.cdw`.
- Fable — только на сложном (K1 сделан на нём); остальное Opus/Sonnet. Новые приёмы КОМПАС можно дописывать в скилл `C:\my files\github\skill-in-using-claude-with-kompas` (опционально).
