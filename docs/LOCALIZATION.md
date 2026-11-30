# Localization

`DB.Blazor.ShadcnUI` routes every user-visible string — labels, `aria-label`s, `title`s,
placeholders, screen-reader text and the language-dependent number/date formats — through
`DB.Blazor.ShadcnUI.ShadcnLocalizer`. English is always the default, so tests and hosts on a
non-English machine keep the shipped markup unless they opt in.

## Setting the culture

```csharp
using System.Globalization;
using DB.Blazor.ShadcnUI;

// Explicit culture (the normal choice for a single-language host).
ShadcnLocalizer.Culture = new CultureInfo("ru");

// Or follow the ambient UI culture, e.g. after ASP.NET Core request localization.
ShadcnLocalizer.UseCurrentCulture();

// Back to English.
ShadcnLocalizer.UseEnglish();
```

Components call `ShadcnLocalizer.Get(...)`, `ShadcnLocalizer.Format(...)` and
`ShadcnLocalizer.CurrentCulture`; no component owns a culture of its own.

### Per-request culture in Blazor Server

The localizer is process-wide static state, so set it once per circuit/request before the first
component renders, from a layout or a small component near the root:

```razor
@* MainLayout.razor *@
@code {
    protected override void OnInitialized() => ShadcnLocalizer.UseCurrentCulture();
}
```

`CurrentUICulture` then comes from the host: configure `RequestLocalizationMiddleware`
(`app.UseRequestLocalization(...)`) or set `CultureInfo.CurrentUICulture` in your own middleware
before the circuit starts. Avoid changing the culture of an already-running circuit with several
users, because the static value is shared.

### Direction

`ShadcnLocalizer.IsRightToLeft` reports whether the current culture is RTL; the RTL-aware class
lists (`cn-rtl-flip`, logical properties) already use it through CSS.

## Keys, values and fallback

Keys are stable identifiers. The neutral (English) `.resx` stores the English source text as the
value:

```xml
<data name="Close" xml:space="preserve">
  <value>Close</value>
</data>
<data name="QuestionOf" xml:space="preserve">
  <value>Question {0} of {1}</value>
</data>
```

Simple labels use the English literal as the key (`Close`, `Copy`, `Copied`, `Next`, `Previous`);
formatted or context-sensitive strings use a short semantic key (`QuestionOf`, `GraphGanttRange`).
The lookup is case-insensitive, so do not add keys that differ only by case.

A missing resource **falls back to the key**, which is why the English default never fails and a
new component can be localized incrementally. For formatted strings the key is the format string,
for example `ShadcnLocalizer.Format("QuestionOf", current, total)` renders `Question 1 of 3`
until the key exists in the active culture's `.resx`.

## Resource files

| File | Purpose |
| --- | --- |
| `src/DB.Blazor.ShadcnUI/Resources/ShadcnStrings.resx` | Neutral English strings (default) |
| `src/DB.Blazor.ShadcnUI/Resources/ShadcnStrings.ru.resx` | Russian strings |

Keep a key in both files. The Russian file may reorder `{0}`/`{1}` placeholders; it must keep every
placeholder and its number.

## Number and date formatting

User-visible numbers and dates use `ShadcnLocalizer.CurrentCulture` (not
`CultureInfo.InvariantCulture`). Machine values — ids, `data-*`, SVG coordinates, CSS values and
numeric ARIA attributes such as `aria-valuenow` — intentionally stay invariant.

## Translation workflow

1. Add or change the English string in the component through `Get`/`Format`, then add the same key
   to `ShadcnStrings.resx`.
2. Copy the key to `ShadcnStrings.ru.resx` and translate the value naturally; keep placeholders,
   punctuation that belongs to the source language out of the translation, and the UI tone
   (imperative buttons, short ARIA labels).
3. Build the library (`dotnet build src/DB.Blazor.ShadcnUI/DB.Blazor.ShadcnUI.csproj`) — the
   `.resx` files are embedded as satellite resources.
4. Run `LocalizationTests` and the full test project. The default (`UseEnglish`) output must stay
   byte-compatible, so an English assertion failing means a key or value was added that changes the
   shipped markup.
5. Prefer editing the `.resx` in an editor that escapes special characters; `{`, `}` and `%` are
   literal in values, `{0}` is a format hole.
