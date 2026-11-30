using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>InputOTP</c>. Radix renders one real input and mirrors its characters into slots;
/// the Blazor port keeps that shape: the input is transparent and the slots paint the value.
/// </summary>
/// <remarks>
/// <c>input-otp</c> never lets a collapsed caret sit between characters: the caret always covers one
/// slot, so typing over an existing character replaces it. <c>dp-shadcn.js</c> normalises the real
/// input's selection that way and reports it through <see cref="SetSelection"/>; the slots then paint
/// the active range and the fake caret exactly like the React slot context.
/// </remarks>
public partial class InputOTP : ShadcnComponent, IAsyncDisposable
{
    private string? _internalValue;
    private bool _focused;
    private int? _selectionStart;
    private int? _selectionEnd;
    private ElementReference _input;
    private DotNetObjectReference<InputOTP>? _self;
    private IJSObjectReference? _module;

    /// <summary>Raised when the value or focus changes; the slots re-render from it.</summary>
    internal event Action? Changed;

    /// <summary>Two-way bound value (<c>@bind-Value</c>).</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>Value change callback.</summary>
    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>Number of slots.</summary>
    [Parameter]
    public int Length { get; set; } = 6;

    /// <summary>Disables the control.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The current value, controlled or internal.</summary>
    public string Current => Value ?? _internalValue ?? string.Empty;

    /// <summary>The start of the slot range the caret covers, or <c>null</c> while blurred.</summary>
    public int? SelectionStart => _selectionStart;

    /// <summary>The end of the slot range the caret covers, or <c>null</c> while blurred.</summary>
    public int? SelectionEnd => _selectionEnd;

    /// <summary>The character of the slot at <paramref name="index"/>.</summary>
    public string CharAt(int index) => index >= 0 && index < Current.Length ? Current[index].ToString() : string.Empty;

    /// <summary>True when the slot is part of the range the caret covers (input-otp's <c>isActive</c>).</summary>
    public bool IsActive(int index)
    {
        if (!_focused || _selectionStart is not { } start || _selectionEnd is not { } end)
        {
            return false;
        }

        return start == end ? index == start : index >= start && index < end;
    }

    /// <summary>True when the active slot is empty and therefore paints the fake caret.</summary>
    public bool HasFakeCaret(int index) => IsActive(index) && CharAt(index).Length == 0;

    private async Task HandleInputAsync(ChangeEventArgs args) => await SetValueAsync(args.Value?.ToString());

    private void HandleFocus() => SetFocused(true);

    private void HandleBlur() => SetFocused(false);

    internal async Task SetValueAsync(string? value)
    {
        var previousLength = Current.Length;
        var collapsedAtEnd = _selectionStart is { } start && _selectionEnd == start && start >= previousLength;
        var normalized = (value ?? string.Empty).Replace(" ", string.Empty);
        if (!string.IsNullOrEmpty(Pattern))
        {
            normalized = string.Concat(normalized.Where(character =>
                System.Text.RegularExpressions.Regex.IsMatch(character.ToString(), Pattern)));
        }

        if (normalized.Length > Length)
        {
            normalized = normalized[..Length];
        }

        _internalValue = normalized;
        if (ValueChanged.HasDelegate)
        {
            Value = normalized;
        }

        // Typing at the end moves the slot caret along with the text; a replacement in the middle
        // keeps the range js normalised for the replaced character.
        if (_focused && collapsedAtEnd)
        {
            SelectSlotForCaret();
        }

        await ValueChanged.InvokeAsync(normalized);
        Changed?.Invoke();
        StateHasChanged();
    }

    internal void SetFocused(bool focused)
    {
        _focused = focused;
        if (focused)
        {
            SelectSlotForCaret();
        }
        else
        {
            _selectionStart = null;
            _selectionEnd = null;
        }

        Changed?.Invoke();
        StateHasChanged();
    }

    /// <summary>
    /// input-otp's focus rule: select the character at the caret, or the next empty slot when the
    /// value is not full; a full value selects its last character so typing replaces it.
    /// </summary>
    private void SelectSlotForCaret()
    {
        var start = Math.Min(Current.Length, Math.Max(0, Length - 1));
        var end = Math.Min(Current.Length, Math.Max(start, Length));
        _selectionStart = start;
        _selectionEnd = end;
    }

    /// <summary>The selection of the real input, normalised to a slot range by <c>dp-shadcn.js</c>.</summary>
    [JSInvokable]
    public void SetSelection(int start, int end)
    {
        var max = Math.Max(0, Length);
        var nextStart = Math.Clamp(start, 0, max);
        var nextEnd = Math.Clamp(end, nextStart, max);
        if (_selectionStart == nextStart && _selectionEnd == nextEnd)
        {
            return;
        }

        _selectionStart = nextStart;
        _selectionEnd = nextEnd;
        Changed?.Invoke();
        _ = InvokeAsync(StateHasChanged);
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
            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_module, "bindInputOtp", _input, _self);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            try
            {
                // Releases the document-level `selectionchange` listener the module installs once
                // per input; without it every unmounted OTP input keeps one listener alive.
                await ShadcnJs.InvokeVoidAsync(_module, "unbindInputOtp", _input);
            }
            catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
            {
            }
        }

        _self?.Dispose();

        GC.SuppressFinalize(this);
    }
}
