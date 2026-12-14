using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Picks the model the agent runs: a Button that shows the current model and opens a radio menu of
/// <see cref="AiModelOption"/> entries. Selecting a model raises
/// <see cref="ValueChanged"/> with its <see cref="AiModelOption.Id"/>.
/// </summary>
public partial class AiModelSelector : ShadcnPart
{
    /// <summary>The models offered in the menu, in display order.</summary>
    [Parameter]
    public IReadOnlyList<AiModelOption>? Models { get; set; }

    /// <summary>
    /// Selected model id. Leave it <see langword="null"/> for uncontrolled use (the first model is
    /// selected); assign it together with <see cref="ValueChanged"/> for controlled use.
    /// </summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>Raised with the id of the selected model.</summary>
    [Parameter]
    public EventCallback<string> ValueChanged { get; set; }

    /// <summary>Menu and trigger label; <see langword="null"/> uses the localized "Model".</summary>
    [Parameter]
    public string? Label { get; set; }

    private string _internalValue = string.Empty;

    private string EffectiveValue => Value ?? _internalValue;

    private string LabelText => Label ?? ShadcnLocalizer.Get("Model");

    private AiModelOption? Current => Models is null
        ? null
        : Models.FirstOrDefault(model => string.Equals(model.Id, EffectiveValue, StringComparison.Ordinal));

    private string CurrentName => Current?.Name ?? EffectiveValue;

    private bool GroupByProvider =>
        Models is { Count: > 0 } models && models.All(model => !string.IsNullOrWhiteSpace(model.Provider));

    private IReadOnlyList<string> Providers => Models is null
        ? []
        : Models.Select(model => model.Provider!)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    private IEnumerable<AiModelOption> ModelsOf(string provider) =>
        Models?.Where(model => string.Equals(model.Provider, provider, StringComparison.Ordinal)) ?? [];

    private string TriggerLabel => ShadcnLocalizer.Format("Model: {0}", CurrentName);

    private string? Classes => MergeClass("inline-flex shrink-0 items-center");

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (string.IsNullOrEmpty(_internalValue) && Models is { Count: > 0 })
        {
            _internalValue = Models[0].Id;
        }
    }

    private async Task SelectAsync(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return;
        }

        _internalValue = value;
        await ValueChanged.InvokeAsync(value);
    }
}
