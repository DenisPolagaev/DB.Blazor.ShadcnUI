using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SelectTrigger : ShadcnPart
{
    [CascadingParameter] private ISelectContext? Root { get; set; }

    [Inject] private IJSRuntime Js { get; set; } = default!;

    private ElementReference _trigger;
    private IJSObjectReference? _module;
    private ISelectContext? _root;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _root = Root;
        if (_root is not null)
        {
            _root.Changed += OnRootChanged;
        }
    }

    private void OnRootChanged() => _ = InvokeAsync(StateHasChanged);

    /// <summary>Trigger height: <c>default</c> or <c>sm</c>.</summary>
    [Parameter] public SelectSize Size { get; set; } = SelectSize.Default;

    /// <summary>Disables the trigger in addition to the root's <c>Select.Disabled</c>.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>
    /// Explicit element id of the trigger; when omitted the root's control id is used — an explicit
    /// select <c>Id</c>, the enclosing <c>Field</c>'s control id, or the generated trigger id. A
    /// <c>FieldLabel For</c> needs no explicit value because the field supplies the id.
    /// </summary>
    [Parameter] public string? Id { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // The floating panel anchors to the trigger's DOM id; with an explicit trigger id the
        // root's control id belongs to another (or a non-existent) element, so publish it here.
        Root?.RegisterTriggerElementId(Id);
    }

    private bool IsDisabled => Disabled || (Root?.Disabled ?? false);

    private Task ToggleAsync() => IsDisabled ? Task.CompletedTask : Root?.ToggleAsync() ?? Task.CompletedTask;

    private Task ClearAsync() => Root?.ClearAsync() ?? Task.CompletedTask;

    /// <summary>
    /// The splatted attributes with the component-owned keys removed: the explicit <c>Id</c>,
    /// <c>Class</c>, <c>Style</c>, <c>aria-label</c> and the field-derived
    /// <c>aria-describedby</c> parameters win over a duplicate.
    /// </summary>
    private IReadOnlyDictionary<string, object>? TriggerAttributes
    {
        get
        {
            var attributes = FormAttributeSplat.Without(AdditionalAttributes, "class", "style");
            if (Id is not null || Root?.ControlId is not null)
            {
                attributes = FormAttributeSplat.Without(attributes, "id");
            }

            if (Root?.DescribedBy is not null)
            {
                attributes = FormAttributeSplat.Without(attributes, "aria-describedby");
            }

            return Root?.AriaLabel is null
                ? attributes
                : FormAttributeSplat.Without(attributes, "aria-label");
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js);
            await ShadcnJs.InvokeVoidAsync(_module, "bindSelectTrigger", _trigger);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        if (_root is not null)
        {
            _root.Changed -= OnRootChanged;
        }

        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    private string? Classes => MergeClass("cn-select-trigger flex w-fit items-center justify-between whitespace-nowrap outline-none disabled:cursor-not-allowed disabled:opacity-50 *:data-[slot=select-value]:line-clamp-1 *:data-[slot=select-value]:flex *:data-[slot=select-value]:items-center [&_svg]:pointer-events-none [&_svg]:shrink-0");
}
