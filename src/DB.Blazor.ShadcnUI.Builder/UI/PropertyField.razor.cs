using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>The editor of one <see cref="BlockProperty"/>; recurses into groups and collections.</summary>
public partial class PropertyField : ComponentBase
{
    private readonly string _fieldId = "bf" + Guid.NewGuid().ToString("n")[..6];

    /// <summary>The field metadata.</summary>
    [Parameter, EditorRequired]
    public BlockProperty Property { get; set; } = default!;

    /// <summary>The object (or collection item) that holds the value.</summary>
    [Parameter]
    public JsonNode? Container { get; set; }

    /// <summary>The state the edit is reported to.</summary>
    [Parameter, EditorRequired]
    public PageBuilderState State { get; set; } = default!;

    private string FieldId => _fieldId;

    private JsonObject? Owner => Container as JsonObject;

    private JsonNode? Value =>
        Owner is { } owner && owner.TryGetPropertyValue(Property.Name, out var node) ? node : null;

    private string InputType => Property.Kind switch
    {
        BlockPropertyKind.Url => "url",
        BlockPropertyKind.Number => "number",
        _ => "text",
    };

    private JsonObject? ObjectNode => Value as JsonObject;

    private JsonArray? Array => Value as JsonArray;

    /// <summary>Ensures a group or a list has a node to write to before the field renders.</summary>
    protected override void OnParametersSet()
    {
        if (Owner is null)
        {
            return;
        }

        switch (Property.Kind)
        {
            case BlockPropertyKind.Object when Value is not JsonObject:
                Owner[Property.Name] = BlockProperty.CreateObject(Property.Properties);
                break;

            case BlockPropertyKind.Collection or BlockPropertyKind.TextList when Value is not JsonArray:
                Owner[Property.Name] = new JsonArray();
                break;
        }
    }

    private void SetValue(JsonNode? value)
    {
        if (Owner is not null)
        {
            Owner[Property.Name] = value;
        }
    }

    private void Commit() => State.Notify(commit: true);

    private string TextValue
    {
        get
        {
            if (Value is null)
            {
                return string.Empty;
            }

            return Value is JsonValue value && value.TryGetValue<string>(out var text)
                ? text
                : Value.ToJsonString();
        }
    }

    private string InputValue => Property.Kind == BlockPropertyKind.Number
        ? NumberValue.ToString(CultureInfo.InvariantCulture)
        : TextValue;

    private double NumberValue => Value is JsonValue value && value.TryGetValue<double>(out var number)
        ? number
        : double.TryParse(TextValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0d;

    private bool BoolValue => Value is JsonValue value
        ? value.TryGetValue<bool>(out var flag) ? flag : string.Equals(TextValue, "true", StringComparison.OrdinalIgnoreCase)
        : false;

    private string LinesValue =>
        Array is null ? string.Empty : string.Join('\n', Array.Select(node => node?.ToString() ?? string.Empty));

    private void OnTextInput(ChangeEventArgs args)
    {
        var text = args.Value?.ToString();

        if (Property.Kind == BlockPropertyKind.Number)
        {
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
            {
                SetValue(JsonValue.Create(number));
                State.Notify(commit: false);
            }

            return;
        }

        SetValue(JsonValue.Create(text ?? string.Empty));
        State.Notify(commit: false);
    }

    private void OnTextChanged(ChangeEventArgs args)
    {
        SetValue(JsonValue.Create(args.Value?.ToString() ?? string.Empty));
        State.Notify(commit: true);
    }

    private void OnBoolChanged(ChangeEventArgs args)
    {
        SetValue(JsonValue.Create(args.Value is true));
        State.Notify(commit: true);
    }

    private void OnLinesInput(ChangeEventArgs args)
    {
        var lines = (args.Value?.ToString() ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var array = new JsonArray();

        foreach (var line in lines)
        {
            array.Add(JsonValue.Create(line));
        }

        SetValue(array);
        State.Notify(commit: false);
    }

    private void AddItem()
    {
        if (Array is not { } array)
        {
            return;
        }

        array.Add(BlockProperty.CreateObject(Property.Properties));
        State.Notify(commit: true);
    }

    private void RemoveItem(int index)
    {
        if (Array is not { } array || index < 0 || index >= array.Count)
        {
            return;
        }

        array.RemoveAt(index);
        State.Notify(commit: true);
    }

    private void MoveItem(int from, int to)
    {
        if (Array is not { } array || to < 0 || to >= array.Count)
        {
            return;
        }

        var node = array[from];
        array.RemoveAt(from);
        array.Insert(to, node);
        State.Notify(commit: true);
    }
}
