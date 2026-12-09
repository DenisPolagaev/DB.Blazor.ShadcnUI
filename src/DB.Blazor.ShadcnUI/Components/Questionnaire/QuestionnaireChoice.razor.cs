using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Questionnaire.Choice</c>: a native radio/checkbox wrapped in a
/// <c>&lt;label data-slot="questionnaire-choice"&gt;</c>. The choice renders the hidden input, the
/// indicator, the label and the shortcut exactly like the styled tsx component.
/// </summary>
public partial class QuestionnaireChoice : ShadcnComponent, IDisposable
{
    private bool? _lastChecked;
    private bool _lastDisabled;
    private string? _lastValue;
    private bool _initialized;

    [CascadingParameter]
    private QuestionnaireItem? Item { get; set; }

    /// <summary>The submitted value of this choice.</summary>
    [Parameter]
    public string Value { get; set; } = "";

    /// <summary>Controlled checked state; when <c>null</c> the choice reads the questionnaire store.</summary>
    [Parameter]
    public bool? Checked { get; set; }

    /// <summary>Selects the choice when it first renders (uncontrolled default).</summary>
    [Parameter]
    public bool DefaultChecked { get; set; }

    /// <summary>Disables this choice without disabling the item.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Raised with the next checked state before the questionnaire store is updated.</summary>
    [Parameter]
    public EventCallback<bool> OnChange { get; set; }

    /// <summary>The choice label (usually a span with the label and a description).</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>The value of this choice.</summary>
    internal string ChoiceValue => Value;

    /// <summary>Disabled by itself or by the owning item.</summary>
    internal bool EffectiveDisabled => Disabled || Item is { Disabled: true };

    /// <summary>True when the owning item accepts multiple answers.</summary>
    internal bool Multiple => Item?.Multiple ?? false;

    /// <summary>The native input type derived from the item's <c>Multiple</c>.</summary>
    internal string ChoiceType => Multiple ? "checkbox" : "radio";

    /// <summary>The current checked state.</summary>
    internal bool IsChecked
    {
        get
        {
            if (Item is not { } item)
            {
                return false;
            }

            if (Checked is bool controlled)
            {
                return item.Status != QuestionnaireItemStatus.Skipped && controlled;
            }

            return item.Owner?.IsChoiceSelected(item.Name, Value) ?? false;
        }
    }

    /// <summary>The displayed shortcut key, or <c>null</c> when shortcuts are off or the choice is disabled.</summary>
    internal string? Shortcut => Item?.ShortcutFor(this);

    /// <summary>Applies the next checked state from the input, then records it in the root.</summary>
    internal async Task SetCheckedAsync(bool selected)
    {
        if (EffectiveDisabled)
        {
            return;
        }

        await OnChange.InvokeAsync(selected);

        if (Item is { } item && item.Owner is { } owner)
        {
            await owner.SetChoiceAsync(item.Name, Value, selected, Multiple);
        }
    }

    /// <summary>Keyboard-shortcut activation: radios are selected, checkboxes are toggled.</summary>
    internal async Task ActivateFromShortcutAsync()
    {
        if (EffectiveDisabled)
        {
            return;
        }

        await SetCheckedAsync(Multiple ? !IsChecked : true);
    }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _lastDisabled = Disabled;
        _lastValue = Value;

        if (Item is { } item)
        {
            if (DefaultChecked)
            {
                item.Owner?.SetChoiceDefault(item.Name, Value, Multiple);
            }

            item.RegisterChoice(this);

            if (item.Owner is { } owner)
            {
                owner.Changed += OnRootChanged;
            }
        }
    }

    private void OnRootChanged() => _ = InvokeAsync(StateHasChanged);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        var layoutChanged = _lastDisabled != Disabled ||
                            !string.Equals(_lastValue, Value, StringComparison.Ordinal);

        _lastDisabled = Disabled;
        _lastValue = Value;

        if (layoutChanged)
        {
            Item?.Owner?.NotifyChanged();
        }

        if (!_initialized)
        {
            _initialized = true;
            _lastChecked = Checked;

            if (Checked is bool initial)
            {
                Sync(initial);
            }

            return;
        }

        if (Checked == _lastChecked)
        {
            return;
        }

        _lastChecked = Checked;

        if (Checked is bool value)
        {
            Sync(value);
        }
    }

    private void Sync(bool selected)
    {
        if (Item is not { } item || item.Owner is not { } owner)
        {
            return;
        }

        owner.SyncChoice(item.Name, Value, selected, Multiple);
        owner.NotifyChanged();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Item is { } item)
        {
            item.UnregisterChoice(this);

            if (item.Owner is { } owner)
            {
                owner.Changed -= OnRootChanged;
            }
        }

        GC.SuppressFinalize(this);
    }


    private string? Classes => MergeClass(
        "cn-questionnaire-choice group/questionnaire-choice relative flex min-h-11 cursor-pointer items-start text-start transition-colors outline-none select-none " +
        "data-disabled:pointer-events-none data-disabled:cursor-not-allowed data-disabled:opacity-50");

}
