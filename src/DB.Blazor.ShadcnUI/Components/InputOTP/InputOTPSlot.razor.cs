using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class InputOTPSlot : ShadcnComponent
{
    private InputOTP? _owner;

    [CascadingParameter] private InputOTP? Owner { get; set; }

    /// <summary>Zero-based slot index.</summary>
    [Parameter] public int Index { get; set; }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _owner = Owner;
        if (_owner is not null)
        {
            _owner.Changed += OnValueChanged;
        }
    }

    private void OnValueChanged() => _ = InvokeAsync(StateHasChanged);

    /// <inheritdoc />
    public void Dispose()
    {
        if (_owner is not null)
        {
            _owner.Changed -= OnValueChanged;
        }

        GC.SuppressFinalize(this);
    }

    private string? Classes => MergeClass("cn-input-otp-slot relative flex items-center justify-center data-[active=true]:z-10");
}
