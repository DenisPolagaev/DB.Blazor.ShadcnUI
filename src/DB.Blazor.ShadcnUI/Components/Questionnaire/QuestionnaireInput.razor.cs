using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class QuestionnaireInput : ShadcnComponent
{
    private string? _uncontrolledValue;
    private string? _lastValue;
    private bool _initialized;

    [CascadingParameter] private QuestionnaireItem? Item { get; set; }

    /// <summary>Native input type, <c>text</c> by default.</summary>
    [Parameter] public string Type { get; set; } = "text";

    /// <summary>Two-way bound freeform value.</summary>
    [Parameter] public string? Value { get; set; }

    /// <summary>Value change callback, fired on <c>input</c> like the browser's live editing.</summary>
    [Parameter] public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>Initial value of an uncontrolled input.</summary>
    [Parameter] public string? DefaultValue { get; set; }

    /// <summary>Disables the input without disabling the item.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Placeholder text.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    private bool EffectiveDisabled => Disabled || Item is { Disabled: true };

    private string? CurrentValue => Value ?? _uncontrolledValue;

    private bool Filled => !string.IsNullOrWhiteSpace(CurrentValue);

    private string? Classes => MergeClass(
        "cn-questionnaire-input min-h-11 w-full min-w-0 transition-[color,box-shadow,background-color] outline-none " +
        "disabled:pointer-events-none disabled:cursor-not-allowed disabled:opacity-50 sm:min-h-0 " +
        "selection:bg-primary selection:text-primary-foreground placeholder:text-muted-foreground");

    private async Task HandleInputAsync(ChangeEventArgs args)
    {
        var value = args.Value?.ToString();
        _uncontrolledValue = value;
        await ValueChanged.InvokeAsync(value);

        if (Item is { } item && item.Owner is { } owner)
        {
            await owner.SetInputAsync(item.Name, value);
        }
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (args.Key != "Enter" || args.AltKey || args.ShiftKey)
        {
            return;
        }

        if (Filled && Item?.Owner is { } owner)
        {
            await owner.ConfirmCurrentAsync();
        }
    }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _uncontrolledValue = DefaultValue;

        if (Item is { } item)
        {
            if (!string.IsNullOrWhiteSpace(DefaultValue))
            {
                item.Owner?.SetInputDefault(item.Name, DefaultValue);
            }

            item.RegisterInput();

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
        if (!_initialized)
        {
            _initialized = true;
            _lastValue = Value;

            if (Value is not null && Item is { } initialItem)
            {
                initialItem.Owner?.SyncInput(initialItem.Name, Value);
                initialItem.Owner?.NotifyChanged();
            }

            return;
        }

        if (string.Equals(Value, _lastValue, StringComparison.Ordinal))
        {
            return;
        }

        _lastValue = Value;

        if (Value is not null && Item is { } item)
        {
            if (item.Owner is { } owner)
            {
                owner.SyncInput(item.Name, Value);
                owner.NotifyChanged();
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Item is { } item)
        {
            item.UnregisterInput();

            if (item.Owner is { } owner)
            {
                owner.Changed -= OnRootChanged;
            }
        }

        GC.SuppressFinalize(this);
    }
}
