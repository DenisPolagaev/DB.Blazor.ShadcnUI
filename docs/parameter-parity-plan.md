# План: паритет параметров и багфиксы (без новых контролов)

**Статус:** План 1 — реализован (0.6.0); План 2 — релиз 0.7 (приоритетные разделы), 0.8–0.9 — draft
**Дата:** 2026-12-08  
**Версия библиотеки:** 0.5.1 → 0.6.0 (План 1) → 0.7.0 (План 2, приоритет) → 0.8+
**Область:** только существующие компоненты и их публичный API.

## 0. Принципы

1. **Не добавляем новые семейства контролов.** Новые возможности оформляются как:
   - тип/значение enum (`BarcodeType.QrCode`);
   - режим (`Mode`, `Shape`, `Layout`);
   - вариант (`Variant`);
   - композиция существующих компонентов;
   - шаблон/событие (`RenderFragment`, `EventCallback`).
2. **План 1 — только additive changes.** Никаких переименований и удалений. Существующие вызовы не ломаются.
3. **План 2 — параметры, требующие новой механики:** JS, алгоритмы, виртуализация, portal, typed editors. Тоже без новых семейств.
4. **Каждый параметр:** XML-doc + строка в API-таблице + тест.
   - параметр-контракт (Name/Id/Required/AriaLabel) — unit-тест на разметку;
   - поведенческий параметр — bUnit + e2e, если есть интерактив.
5. **Параметры, которые уже работают через `AdditionalAttributes`** (`rows`, `maxlength`, `required`, `autocomplete` и т.п.), добавляем типизированно только для discoverability и единообразия, а не потому что без них нельзя.
6. **Barcode/QR:** `QRCode` — не отдельный контрол, а `BarcodeType.QrCode`. Подробности — в разделе 2.1.

### Базовая линия

- `dotnet build` — 0 warnings, 0 errors.
- `dotnet test` — 2521/2521 passed (~36 s).
- 118 папок компонентов, 504 `.razor`.
- Локализация: `en`, `ru`.

---

# План 1 — «Сейчас»

**Цель:** добавить недостающие параметры, которые не требуют новой механики, и закрыть локальные баги.  
**Результат:** `0.6.0`, additive-only.  
**Оценка:** ~10–14 рабочих дней.

> **Статус реализации:** План 1 выполнен в ветке `0.6.0`.
> Сборка — 0 warnings; unit-тесты — 2433/2433; затронутые e2e-семейства зелёные.
> Реализованы формы (1.2), оверлеи/меню/тосты (1.3), данные/шаблоны/a11y (1.4) и
> подтверждённые багфиксы (1.5): Tree, Combobox, Cascader, DataTable, Toaster, Min/Max/Step,
> `Id`/`Label.For` и precedence `AdditionalAttributes`.
> Остались только пункты, требующие новой механики (портал, виртуализация, typed editors) —
> они отнесены к Плану 2.
> Живая витрина параметров: демо-страница `/docs/parameter-parity`
> (`samples/.../Docs/Guides/ParameterParityGuide.razor`).

## 1.1. Аудит и контракты (1 день)

- [ ] Сгенерировать `docs/parameter-matrix.md`: компонент, все `[Parameter]`, отсутствующие контрактные параметры, наличие тестов.
- [ ] Зафиксировать baseline API рефлексией, чтобы контролировать additive-only diff.
- [ ] Принять три контракта:

### Контракт формы

`Value`, `ValueChanged`, `ValueExpression`, `Name`, `Id`, `Disabled`, `ReadOnly`, `Required`, `AriaLabel`, `Placeholder`, `AutoComplete`, `InputMode`.

### Контракт оверлея

`Open`, `OpenChanged`, `DefaultOpen`, `Disabled`, `Modal`, `CloseOnEscape`, `CloseOnOverlayClick`, `Side`, `Align`, `SideOffset`, `ZIndex`, `AutoFocus`, `AriaLabel`.

### Контракт отображения

`AriaLabel`/`Role` там, где компонент интерактивен или озвучивается скринридером.

## 1.2. Формы (3–4 дня)

| Компонент | Добавить сейчас |
|---|---|
| `Input` | `Required`, `AriaLabel`, `AutoComplete`, `MaxLength`, `MinLength`, `Pattern`, `SpellCheck`, `AutoFocus` |
| `Textarea` | `Rows`, `MaxLength`, `MinLength`, `Required`, `AriaLabel`, `AutoComplete`, `InputMode`, `Wrap` |
| `NumberField` | `Required`, `Id`, `AutoComplete`, `InputMode` |
| `DatePicker` | `Required`, `Id`, `SecondsStep`, `FooterTemplate` |
| `TimePicker` | `Required`, `Id`, `Clearable` |
| `DurationPicker` | `Required`, `Id`, `AriaLabel` |
| `Select` | `AriaLabel`, `Clearable` |
| `Combobox` | `Name`, `Required`, `Id`, `AriaLabel`, `LoadError`, `ErrorText` |
| `Cascader` | `Required`, `Id`, `LoadError` |
| `NativeSelect` | `Id`, `Required`, `AriaLabel`, `Multiple` |
| `Checkbox`, `Switch`, `RadioGroup` | `Required`, `AriaLabel`, `Id` |
| `Slider`, `Rating` | `Name`, `Required`, `Id` |
| `ColorPicker`, `SignaturePad` | `Name`, `Required`, `Id` |
| `EmojiPicker` | `Name`, `Required`, `Id`, `ReadOnly` |
| `InputOTP` | `Name`, `Required`, `ReadOnly`, `AriaLabel`, `AutoComplete`, `InputMode`, `Pattern` |
| `PhoneInput`, `Mention` | `Required`, `Id`, `AutoComplete` |
| `VoiceInput`, `VoicePicker` | `Disabled`, `ReadOnly`, `Name`, `Required`, `Id` |
| `FileUpload` | `Id`, `Required` (насколько применимо к `InputFile`) |

## 1.3. Оверлеи, меню, тосты (2–3 дня)

| Компонент | Добавить |
|---|---|
| `Popover` | `Modal`, `AutoFocus`, `CloseOnEscape`, `CloseOnOverlayClick`, `ZIndex`, `Disabled`, `AriaLabel` |
| `Tooltip` | `Disabled`, `Arrow`, `Interactive`, `AriaLabel` |
| `HoverCard` | `Disabled`, `AriaLabel` |
| `DropdownMenu`, `ContextMenu`, `Menubar` | `Modal`, `Loop`, `Dir`, `Disabled`, `AriaLabel` |
| `Dialog`, `Sheet`, `AlertDialog`, `Drawer` | `RestoreFocus`, `TrapFocus`, `AriaLabel`, `Dir` — через `ShadcnModalRoot`/options |
| `Toaster` | `Position`, `MaxToasts`, `CloseButton`, `Expand`, `Offset`, `AriaLabel` |

`Open`/`OpenChanged`/`DefaultOpen` уже наследуются от `ShadcnFloatingRoot`/`ShadcnModalRoot`; дублировать не нужно.

## 1.4. Данные, шаблоны, доступность (3 дня)

| Компонент | Добавить |
|---|---|
| `DataTable` | `SelectionMode` (Single/Multiple/CheckBox), `IsLoading`, `RowClick`, `RowDoubleClick`, `CellClick`, `CellContextMenu`, `RowRender`, `ShowHeader` |
| `EventCalendar` | `AppointmentTemplate`, `HeaderTemplate` |
| `Kanban` | `ColumnTemplate`, `CardClicked`, `AddCardText`, `ShowAddCard` |
| `Tree` | `LoadError`, `ChildLoadErrorText`, `ShowExpandAll`, `ItemClick`, `ItemContextMenu` |
| `Gantt` | `TaskTemplate` |
| `Calendar`, `Carousel`, `Resizable`, `ScrollArea`, `Sidebar`, `Stepper`, `Breadcrumb`, `Pagination`, `Progress`, `Spinner`, `Alert` | `AriaLabel`/`Role` там, где отсутствует |
| `MediaPlayer` | `Muted`, `Volume`, `ShowControls`, `ShowTime` |

`SelectionMode`, `AppointmentTemplate`, `TaskTemplate`, `ColumnTemplate` — локальные изменения без новой архитектуры, поэтому остаются в Плане 1.

## 1.5. Багфиксы (3 дня)

### Подтверждено по коду

1. **`Tree` — ошибка ленивой загрузки «залипает».**
   - `Tree.razor.cs:436`: при исключении узел помечается загруженным с пустым списком.
   - Исправление: не добавлять в `_loadedLazy` при ошибке; добавить `LoadError`, `ChildLoadErrorText`, retry.

2. **`Combobox` — ошибка `ItemsProvider` проглатывается.**
   - `Combobox.razor.cs:544`: пустой `catch`.
   - Исправление: `LoadError`, `ErrorText`, retry, тест на падающий провайдер.

3. **`Cascader` — ошибка загрузчика не отдаётся наружу.**
   - `Cascader.razor.cs:804`: есть внутренний `_failed`/retry, но нет callback.
   - Исправление: `LoadError`.

### Требует решения/проверки

4. **Controlled/uncontrolled контракт.**
   - Многие компоненты выбирают режим по `ValueChanged.HasDelegate` (`Select.razor.cs:140`, `Tabs`, `Accordion`, `ToggleGroup`, `ShadcnFloatingRoot`, `ShadcnModalRoot`).
   - Если передан `Value`/`Open` без callback, значение игнорируется.
   - Решение: либо задокументировать правило, либо уважать непустой `Value`/`Open`. Покрыть тестами.

5. **`Id` и `Label.For`.**
   - Проверить связку `Label.For` → `Input`/`Select`/`Checkbox`: `id`, `aria-labelledby`, `aria-describedby` при явном `Id`.

6. **`AdditionalAttributes` precedence.**
   - Коллизии `class`, `style`, `id`, `name`, `disabled`, `aria-*`, `pattern` между явными параметрами и splat.
   - Зафиксировать правило «явный параметр/`Class` побеждает» и покрыть тестами.

7. **Min/Max/Step.**
   - `NumberField`, `DatePicker`, `TimePicker`, `Slider`, `Rating`, `Progress`: `Min > Max`, `Step <= 0`, `Max <= 0`, `null`/пустое значение.
   - Часть уже защищена (`Progress`, `Slider`); привести к единому поведению.

8. **`Toaster` timers.**
   - Проверить pause/resume/focus/dispose, удаление тоста во время паузы.
   - Добавить параметры из 1.3.

9. **`DataTable` edge cases.**
   - Selection после фильтра/страницы/группы; экспорт с группировкой и фильтрами; `LoadData` + `TotalCount`; row-edit с `null`/пустыми значениями.

10. **Даты и время.**
    - `DateTimeKind`, `Min`/`Max` с временем, эксклюзивный `End`, DST в `EventCalendar`/`Gantt`.

11. **Оверлеи.**
    - Вложенные Dialog → Sheet → Popover: порядок закрытия, `body` scroll lock, возврат фокуса, `z-index`.
    - Локальные фиксы без portal; полноценный portal — План 2.

12. **Клавиатура и ARIA.**
    - `ContextMenu` по Shift+F10, `Resizable` handle с клавиатуры, `Tooltip` на touch, `Carousel` RTL/reduced motion.
    - Где нужен JS — переносится в План 2.

## 1.6. Релиз (1 день)

- [x] `dotnet build` — 0 warnings.
- [x] `dotnet test` — все старые + новые (2433/2433).
- [x] e2e по затронутым семействам (формы, оверлеи, DataTable, Kanban, EventCalendar, MediaPlayer, API).
- [x] Обновить API-таблицы и README (38 модулей / 526 KB → 237 KB; API Reference генерируется из XML-doc).
- [x] Additive-only migration notes (README, раздел «Parameter parity»).

### Definition of Done для Плана 1

- У каждого нового публичного параметра есть XML-doc и строка в API-таблице.
- Для каждого поведенческого параметра есть тест.
- Ни один существующий вызов не сломан.
- Build/test/e2e зелёные.

---

# План 2 — «Потом»

**Цель:** параметры и режимы, которые включают новую механику: JS, алгоритмы, виртуализацию, portal, typed editors. Новых семейств по-прежнему нет.  
**Оценка:** ~6–10 недель; можно резать на релизы `0.7`–`0.9`.

> **Статус релиза 0.7.0:** реализованы `2.1 QR/Barcode` (полный QR-энкодер),
> `2.2 DataTable` (shift-range, select-all по фильтру, `Column.Type`, settings, responsive,
> limited column virtualization), `2.3 Select/Combobox/DatePicker/TimePicker` (multi/filter/
> virtualization, DateRender/Inline/Multiple/YearRange/ParseInput), большая часть `2.4`
> (поиск Tree, debounce/лимит/виртуализация Cascader без drag-and-drop), `2.6` (Alert/Prompt/
> OpenSide/Refresh, Tooltip/ContextMenu services, opt-in portal для Dialog/Tooltip/ContextMenu)
> и пакетная часть `2.8` (иконка, `snupkg`, `PackageProjectUrl`).
> Сборка — 0 warnings, unit — 2521/2521, e2e — 490/490 (известные flake проходят на retry).
> Живая витрина: `/docs/release-07`.
> `2.5` (EventCalendar/Gantt/Pivot depth), `2.7` (editors/charts/media depth), Tree drag-and-drop,
> typed DataAnnotations row editing и полноценная JS-виртуализация колонок остаются на 0.8–0.9.

## 2.1. Barcode: 2D / QR как тип существующего контрола

**Публичный API остаётся один:**

```razor
<Barcode Type="BarcodeType.Code128" Value="1234567890" />

<Barcode Type="BarcodeType.QrCode"
         Value="https://example.com"
         ErrorCorrection="QrErrorCorrection.Q"
         Width="160px" Height="160px" />
```

- [ ] `BarcodeType` += `QrCode` (позже `DataMatrix`, `Aztec`, `Pdf417`).
- [ ] `BarcodeGeometry` — union: `LinearBarcodeGeometry` (бары) / `MatrixBarcodeGeometry` (модули).
- [ ] `BarcodeSvgRenderer`: 1D — `<rect>`, 2D — один `<path>` с run-length и `shape-rendering="crispEdges"`.
- [ ] QR-энкодер: версии 1–40, ECC L/M/Q/H, numeric/alphanumeric/byte, Reed–Solomon, маски, format/version info.
- [ ] Параметры `ErrorCorrection`, `QrVersion` (auto).
- [ ] `BarHeight` игнорируется для 2D; `QuietZoneModules` переиспользуется (минимум 4).
- [ ] `Height` по умолчанию `null`: 1D fallback `80px`, 2D — квадрат по ширине.
- [ ] Тесты: golden-матрицы + декодирование `ZXing.Net` только в тестовом проекте.
- [ ] Docs: одна страница Barcode с вкладками 1D/2D.

Оценка: ~1–2 недели, в основном энкодер и тесты.

## 2.2. DataTable — глубокая доводка

- [ ] Поведение `SelectionMode`: shift-range, select-all по фильтру, сохранение между страницами.
- [x] `VirtualizeColumns`, `VisibleColumnCount`, `ColumnWindow`, `ColumnWindowChanged`.
- [ ] `Responsive`/card mode.
- [ ] Composite cells (`rowspan`/`colspan`).
- [ ] `Column.Type` как метаданные → автофильтр, авторедактор, формат.
- [ ] Typed editors + `EditContext`/DataAnnotations в row-edit.
- [ ] `LoadChildData` parity и `LoadSettings`/`SaveSettings`.
- [ ] `DropDownDataGrid` как режим `Combobox`/`Select`, не новый контрол.

## 2.3. Select / Combobox / DatePicker

- [ ] `Select`: `Multiple`, `AllowFiltering`, `SelectAll`, `Clear`, `Virtualize`, `ItemsProvider`, `MaxSelectedLabels`.
- [ ] `Combobox`: виртуализация и select-all.
- [ ] `DatePicker`: `DateRender` (через него disabled dates), `DisabledDays`, `Inline`, `Multiple`, `InitialViewDate`, `YearRange`, `FooterTemplate`, кастомный `ParseInput`.
- [ ] `TimePicker`: `Inline`, `ShowTimeOkButton`.

## 2.4. Tree / Cascader

- [ ] `Tree`: поиск/фильтр, контекстное меню через сервис, drag-and-drop, виртуализация.
- [ ] `Cascader`: виртуализация, поиск по большим наборам.

## 2.5. EventCalendar / Gantt / PivotTable

- [ ] `EventCalendar`: `SlotSelect`, timezone, resources, recurrence, `SlotTemplate`.
- [ ] `Gantt`: resource lanes, baseline, critical path, типы зависимостей (SS/FF/SF), year view, drag-to-link.
- [ ] `PivotTable`: field picker, drill-down, интерактивная фильтрация.

## 2.6. Архитектура оверлеев и сервисы

- [ ] Portal/top-layer для Dialog/Popover/Tooltip/Select: нативный `<dialog>`/Popover API или portal-host в `<body>`.
- [ ] Единый стек модалок: nested focus trap, scroll lock, возврат фокуса.
- [ ] `TooltipService`, `ContextMenuService`.
- [ ] `IShadcnDialogService`: `AlertAsync`, `PromptAsync`, `OpenSideAsync`, `Refresh`.
- [ ] Opt-in `Portal`/`Container` параметр у оверлеев.

## 2.7. Редакторы, визуализация, медиа

- [ ] `RichTextEditor`: цвета, шрифты, выравнивание, отступы, загрузка изображений, merge/format таблиц.
- [ ] `Spreadsheet`: merged cells, conditional formatting, validation UI, charts/images, формулы `SUMIF/COUNTIF/VLOOKUP/INDEX/MATCH` + текстовые/датовые.
- [ ] `Chart`: scatter/bubble/candlestick/waterfall/funnel/heatmap/treemap/sankey/box plot, zoom/pan, анимации, `LoadData`, dual axes/log scale.
- [ ] `FileUpload`: прямой `Url`/`Method`/headers со stream-загрузкой и прогрессом.
- [ ] `MediaPlayer`: captions/subtitles, качество, fullscreen, keyboard.

## 2.8. Инфраструктура

- [ ] `IsTrimmable`, `EnableTrimAnalyzer`, `ILLink.Descriptors.xml`, trim-тест.
- [ ] `.snupkg`, иконка пакета, `PackageProjectUrl`.
- [ ] Локализация `de/es/fr/it/pt/ja/zh` к существующим `en/ru`.
- [ ] Генератор API-справочника вместо runtime-рефлексии в демо.
- [ ] `net9.0`, если нужен для старых потребителей.

## 2.9. Расширения вместо новых контролов

| Что раньше называлось «новым» | Правильнее |
|---|---|
| `QRCode` | `BarcodeType.QrCode` |
| `Gauge` (Arc/Linear/Radial) | `Progress` с расширенными `Shape`/`Scale`/`Ranges`/`Pointer`, либо `ChartRadial` |
| `RangeNavigator` | режим `Chart` или расширение `Slider` |
| `PickList` | композиция двух `Sortable` + `Button` (блок), либо `Sortable Mode=Transfer` |
| `TileLayout` | режим `Resizable`/`Sortable` (grid layout) |
| `DropDownDataGrid` | режим `Combobox` с `ContentTemplate`/`ItemsProvider` внутри |
| `DataList` | режим `DataTable` (`Layout=List`) или блок |
| `SplitButton` | композиция `ButtonGroup` + `DropdownMenu` (блок) |
| `FabMenu` | режим `Dock`/`ActionBar` |
| `Gravatar` | helper/`Avatar` с Gravatar-URL, не контрол |
| `GoogleMap`, `SSRSViewer` | внешние интеграции, отдельные опциональные пакеты — не ядро UI |
| AI-контролы | существующие `Message`/`PromptInput`/`ResponseStream` + сервис, без новых UI-семейств |

Отдельный контрол оправдан только если меняется семантика, ARIA-модель или состояние, и это нельзя выразить режимом/типом/композицией.

---

# 3. Порядок и оценка

| Этап | Содержание | Оценка |
|---|---|---|
| 1.1 | Аудит и контракты | 1 день |
| 1.2 | Формы | 3–4 дня |
| 1.3 | Оверлеи/меню/тосты | 2–3 дня |
| 1.4 | Данные/шаблоны/A11y | 3 дня |
| 1.5 | Багфиксы | 3 дня |
| 1.6 | Релиз 0.6.0 | 1 день |
| 2.1 | Barcode 2D / QR | 1–2 недели |
| 2.2 | DataTable deep | 2–3 недели |
| 2.3 | Select/Combobox/DatePicker | 1–2 недели |
| 2.4 | Tree/Cascader | 1 неделя |
| 2.5 | EventCalendar/Gantt/Pivot | 2–3 недели |
| 2.6 | Overlays/services | 2–3 недели |
| 2.7 | Editors/visuals/media | 3–4 недели |
| 2.8 | Infrastructure | 1–2 недели |

Приоритет внутри Плана 2: `2.2 DataTable` → `2.3 Select/DatePicker` → `2.6 portal` → `2.1 QR` → остальное.

# 4. Definition of Done (общая)

- [ ] Публичный API additive-only в Плане 1; в Плане 2 — с явной заметкой о поведении.
- [ ] XML-doc у каждого публичного члена.
- [ ] API-таблица обновлена.
- [ ] bUnit на каждый параметр/баг.
- [ ] e2e на интерактив.
- [ ] `dotnet build` 0 warnings.
- [ ] `dotnet test` зелёный.
- [ ] README/миграционные заметки обновлены.

# 5. Риски

1. **`AdditionalAttributes` vs явные параметры** — неправильный приоритет ломает `class`/`style`. Сначала тесты, потом изменения.
2. **Controlled/uncontrolled** — смена поведения может сломать существующих потребителей. Решение принимать явно, с major/minor.
3. **RenderFragment-параметры** (`AppointmentTemplate`, `TaskTemplate`) меняют разметку — нужны snapshot-тесты.
4. **Portal** — может сломать CSS/stacking у потребителей; делать opt-in.
5. **QR-энкодер** — сложный алгоритм; без декодирующих тестов нельзя считать готовым.
6. **Локализация** — добавлять ключи, не ломая fallback на английский.

# 6. Открытые вопросы

- [ ] `Value` без `ValueChanged`: считать controlled или игнорировать? Нужно единое правило.
- [ ] `Height` у `Barcode`: менять default на `null` или добавить `Square`?
- [ ] `SelectionMode` в `DataTable`: Single/Multiple/CheckBox — достаточно или нужен ещё `None`?
- [ ] `Progress` vs отдельный `Gauge`: где граница «режима» и «нового семейства»?
- [ ] Нужен ли `net9.0` для потребителей?
