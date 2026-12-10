# Razor vs React

The component names and visual contract match shadcn/ui, but the API is C#. Use the table below
before translating a React example.

| React shadcn/ui | DB.Blazor.ShadcnUI |
| --- | --- |
| `className="..."` | `Class="..."` on components; `class="..."` on HTML |
| `variant="outline"` | `Variant="ButtonVariant.Outline"` |
| `size="sm"` | `Size="ButtonSize.Sm"` |
| `onClick={fn}` | `OnClick="fn"` (or `OnClick="() => Fn(arg)"`) |
| `disabled` | `Disabled="true"` |
| `value={x} onValueChange={setX}` | `@bind-Value="x"` |
| `defaultValue={x}` | `DefaultValue="x"` |
| `open={o} onOpenChange={setO}` | `Open="o" OpenChanged="..."` or `@bind-Open="o"` |
| `asChild` | no equivalent: put the child component inside the trigger |
| `<Slot>` | `ChildContent` |
| `children` | `ChildContent` |
| `icon={SearchIcon}` | `<ShadcnIcon Name="search" />` or a project icon component |
| `style={{ ... }}` | `Style="..."` only for one-off values; prefer utilities |
| `data-*` / `aria-*` | unmatched attributes splat onto the root element |
| `useState` | a field plus `StateHasChanged()` / an event handler |
| `useEffect` | `OnInitializedAsync` / `OnAfterRenderAsync` / `OnParametersSetAsync` |
| `ref` | `@ref` and `ElementReference` |
| `forwardRef` | `@ref` on the component or `AdditionalAttributes` |
| `cn(...)` | the component's `Class` merge and C# string helpers |

## Generic components

Components with a generic parameter cannot infer `TItem` from their children in Razor, so pass it:

```razor
<Select TItem="string" @bind-Value="_value">...</Select>
<DataTable TItem="Person" Items="_people">...</DataTable>
<Combobox TItem="Country" Items="_countries">...</Combobox>
<Accordion TItem="string" Type="AccordionType.Multiple">...</Accordion>
```

## Link styled as a button

`Button` is a native `<button>` and has no `Href`. For a link, apply the class list:

```razor
<a href="/docs" class="@ButtonVariants.Get(ButtonVariant.Default)">Docs</a>
```

## Events

```razor
<Button OnClick="SaveAsync">Save</Button>
<Input @bind-Value="_name" />
<Switch @bind-Checked="_enabled" />
<Tabs @bind-Value="_tab">...</Tabs>
```

Handlers can be `void` or return `Task`. Use `EventCallback` parameters when writing your own
component that wraps a library component.

## Attributes

Any attribute that is not a `[Parameter]` is splatted onto the root element, so accessibility and
test selectors work as in React:

```razor
<Button aria-label="Close" data-testid="close" id="close-button">×</Button>
```
