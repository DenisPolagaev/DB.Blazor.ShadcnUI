using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SelectItem<TItem> : ShadcnPart
{
    private Select<TItem>? _root;

    [CascadingParameter] private Select<TItem>? Root { get; set; }

    /// <summary>The value this option represents.</summary>
    [Parameter, EditorRequired] public TItem? Value { get; set; }

    /// <summary>The text for the native option and assistive tech when the children are not plain text.</summary>
    [Parameter] public string? TextValue { get; set; }

    /// <summary>Disables the option.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>
    /// The number of options in the listbox (<c>aria-setsize</c>), so assistive tech reports
    /// "3 of 5000" even while a virtualized list renders only a window of options. <c>0</c> omits
    /// the attribute.
    /// </summary>
    [Parameter]
    public int AriaSetSize { get; set; }

    /// <summary>
    /// The 1-based position of the option in the listbox (<c>aria-posinset</c>). <c>0</c> omits the
    /// attribute.
    /// </summary>
    [Parameter]
    public int AriaPosInSet { get; set; }

    /// <summary>The value <c>aria-setsize</c> receives, or <c>null</c> when the size is unknown.</summary>
    private string? SetSizeText =>
        AriaSetSize > 0 ? AriaSetSize.ToString(CultureInfo.InvariantCulture) : null;

    /// <summary>The value <c>aria-posinset</c> receives, or <c>null</c> when the position is unknown.</summary>
    private string? PositionInSetText =>
        AriaPosInSet > 0 ? AriaPosInSet.ToString(CultureInfo.InvariantCulture) : null;

    private bool Selected => Root?.IsSelected(Value) ?? false;

    private bool IsDisabled => Disabled || (Root?.Disabled ?? false);

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _root = Root;
        if (_root is not null)
        {
            _root.Changed += OnRootChanged;
        }
    }

    /// <inheritdoc />
    protected override void OnParametersSet() => Root?.Register(this);

    private void OnRootChanged() => _ = InvokeAsync(StateHasChanged);

    /// <inheritdoc />
    public void Dispose()
    {
        if (_root is not null)
        {
            _root.Changed -= OnRootChanged;
        }

        Root?.Unregister(this);
        GC.SuppressFinalize(this);
    }

    private Task HandleClickAsync() => IsDisabled ? Task.CompletedTask : Root?.SelectAsync(Value) ?? Task.CompletedTask;

    private string? Classes => MergeClass("cn-select-item relative flex w-full cursor-default items-center outline-hidden select-none data-disabled:pointer-events-none data-disabled:opacity-50 [&_svg]:pointer-events-none [&_svg]:shrink-0");
}
