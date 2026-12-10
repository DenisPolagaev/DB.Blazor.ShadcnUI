# Forms

## Use the field primitives

```razor
@* Incorrect: div layout and no accessible label. *@
<div class="space-y-4">
    <label>Email</label>
    <Input @bind-Value="_email" />
</div>

@* Correct. *@
<FieldGroup>
    <Field>
        <FieldLabel For="email">Email</FieldLabel>
        <Input Id="email" @bind-Value="_model.Email" />
        <FieldDescription>We will never share it.</FieldDescription>
    </Field>
</FieldGroup>
```

`FieldGroup` is the vertical stack; `Field` is one row. Use `FieldSet` + `FieldLegend` for a group
of related checkboxes or radios.

## Validation

```razor
<EditForm Model="_model" OnValidSubmit="SubmitAsync">
    <DataAnnotationsValidator />
    <FieldGroup>
        <Field>
            <FieldLabel For="email">Email</FieldLabel>
            <Input Id="email" @bind-Value="_model.Email" />
            <FieldError For="() => _model.Email" />
        </Field>
    </FieldGroup>
    <Button Type="submit">Save</Button>
</EditForm>
```

Renderless validators are available when data annotations are not enough:

```razor
<ShadcnLengthValidator For="() => _model.Name" Minimum="2" Maximum="40" />
<ShadcnRangeValidator For="() => _model.Age" Minimum="18" Maximum="120" />
<ShadcnCustomValidator For="() => _model.Code" Validate="IsValidCode" />
```

`FieldError` reads the ambient `EditContext`; do not duplicate error state in a local string unless
the form is not an `EditForm`.

## Choose the right control

| Value | Control |
| --- | --- |
| Short text | `Input` |
| Long text | `Textarea` |
| A few known options | `Select` (or `NativeSelect` in a plain HTML form) |
| Searchable options | `Combobox` |
| 2–7 visual choices | `ToggleGroup` |
| Two states | `Switch` or `Checkbox` |
| One of many, always visible | `RadioGroup` |
| Number with formatting/clamping | `NumberField` |
| Phone with country code | `PhoneInput` |
| Date / date range | `DatePicker` / `DateRangePicker` |
| Time | `TimePicker` |
| One-time code | `InputOTP` |
| Single value in a range | `Slider` |

## Input groups

Buttons and icons inside an input use `InputGroup`; do not absolutely position them over a raw
`Input`:

```razor
<InputGroup>
    <InputGroupAddon><ShadcnIcon Name="search" /></InputGroupAddon>
    <InputGroupInput Placeholder="Search..." @bind-Value="_query" />
    <InputGroupButton><Button Size="ButtonSize.Sm">Go</Button></InputGroupButton>
</InputGroup>
```

## Validation state

```razor
<Field data-invalid="@(!_isValid)">
    <FieldLabel>Email</FieldLabel>
    <Input aria-invalid="@(!_isValid)" @bind-Value="_email" />
    <FieldError>Enter a valid email.</FieldError>
</Field>
```
