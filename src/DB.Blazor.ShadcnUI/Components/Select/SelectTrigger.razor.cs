using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SelectTrigger : ShadcnComponent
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
    /// Explicit element id of the trigger; the root's generated id is used when omitted. A
    /// <c>FieldLabel For</c> needs this, because the generated id is not known to the consumer.
    /// </summary>
    [Parameter] public string? Id { get; set; }

    /// <summary>The <c>SelectValue</c> children.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private bool IsDisabled => Disabled || (Root?.Disabled ?? false);

    private Task ToggleAsync() => IsDisabled ? Task.CompletedTask : Root?.ToggleAsync() ?? Task.CompletedTask;

    private Task ClearAsync() => Root?.ClearAsync() ?? Task.CompletedTask;

    /// <summary>
    /// The splatted attributes with the component-owned keys removed: the explicit <c>Id</c>,
    /// <c>Class</c>, <c>Style</c> and <c>aria-label</c> parameters win over a duplicate.
    /// </summary>
    private IReadOnlyDictionary<string, object>? TriggerAttributes
    {
        get
        {
            var attributes = FormAttributeSplat.Without(AdditionalAttributes, "class", "style");
            if (Id is not null || Root?.TriggerId is not null)
            {
                attributes = FormAttributeSplat.Without(attributes, "id");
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
