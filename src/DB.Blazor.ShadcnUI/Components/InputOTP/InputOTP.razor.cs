using System.Linq.Expressions;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>InputOTP</c>. Radix renders one real input and mirrors its characters into slots;
/// the Blazor port keeps that shape: the input is transparent and the slots paint the value.
/// </summary>
/// <remarks>
/// <para>
/// <c>input-otp</c> never lets a collapsed caret sit between characters: the caret always covers one
/// slot, so typing over an existing character replaces it. <c>dp-shadcn.js</c> normalises the real
/// input's selection that way and reports it through <see cref="SetSelection"/>; the slots then paint
/// the active range and the fake caret exactly like the React slot context.
/// </para>
/// <para>
/// A <see cref="InputOTP.Pattern"/> made of <c>#</c>/<c>A</c>/<c>*</c> markers is a segment mask. The
/// value stays compact (separators are never stored); the markup renders the separators as
/// <c>input-otp-separator</c> literals between the slot groups. A pattern without markers keeps the
/// historical regular-expression meaning, so existing call sites (for example
/// <c>Pattern="^[0-9]$"</c>) behave exactly as before.
/// </para>
/// </remarks>
public partial class InputOTP : ShadcnEditableFieldBase, IAsyncDisposable
{
    private static readonly char[] MarkerChars = ['#', 'A', '*'];
    private static readonly char[] RegexSyntaxChars = ['[', ']', '(', ')', '{', '}', '^', '$', '\\', '|', '+', '?'];

    private string? _internalValue;
    private readonly EditContextValidationWatcher _validationWatcher;
    private bool _focused;
    private int? _selectionStart;
    private int? _selectionEnd;
    private OtpMask? _mask;
    private ElementReference _input;
    private DotNetObjectReference<InputOTP>? _self;
    private IJSObjectReference? _module;

    /// <summary>Creates the control and its validation-state watcher.</summary>
    public InputOTP()
    {
        _validationWatcher = new EditContextValidationWatcher(() => InvokeAsync(StateHasChanged));
    }

    /// <summary>Raised when the value or focus changes; the slots re-render from it.</summary>
    internal event Action? Changed;

    /// <summary>Two-way bound value (<c>@bind-Value</c>).</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>Value change callback.</summary>
    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>
    /// Expression for the bound value when the control is used inside an <c>EditForm</c>. Every
    /// typed change notifies the field so validators see the new value.
    /// </summary>
    [Parameter]
    public Expression<Func<string?>>? ValueExpression { get; set; }

    /// <summary>The ambient form context; <c>null</c> outside an <c>EditForm</c>.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>Number of slots; ignored when <see cref="Pattern"/> is a segment mask.</summary>
    [Parameter]
    public int Length { get; set; } = 6;

    /// <summary>
    /// The real input's <c>autocomplete</c>. When omitted a numeric OTP reports
    /// <c>one-time-code</c> and a mixed mask reports nothing.
    /// </summary>
    [Parameter]
    public string? AutoComplete { get; set; }

    /// <summary>
    /// The real input's <c>inputmode</c>. When omitted it follows the mask
    /// (<c>numeric</c> for an all-digit OTP, <c>text</c> otherwise).
    /// </summary>
    [Parameter]
    public string? InputMode { get; set; }

    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>
    /// The characters the pattern accepts, as a regular-expression character class. <c>null</c> when
    /// no pattern is set. For a legacy regular-expression pattern this is the pattern itself.
    /// </summary>
    public string? AllowedChars { get; private set; }

    /// <summary>The number of logical slots: the mask's markers, or <see cref="Length"/>.</summary>
    public int SlotCount => _mask?.SlotCount ?? Math.Max(0, Length);

    /// <summary>The pattern when it is a segment mask; <c>null</c> for a legacy regex or no pattern.</summary>
    internal string? MaskPattern => _mask?.Pattern;

    /// <summary>Logical slot index for every slot in DOM order, or <c>null</c> without a mask.</summary>
    internal string? IndexMap => _mask is { SlotCount: > 0 } mask
        ? string.Join(',', Enumerable.Range(0, mask.SlotCount))
        : null;

    /// <summary>Groups and separator literals of a segment mask, in render order.</summary>
    internal IReadOnlyList<OtpLayoutItem>? Layout => _mask?.Layout;

    /// <summary>
    /// The current value, controlled or internal. In controlled mode a host that sets <c>null</c>
    /// must clear the field; the internal fallback is only for uncontrolled usage.
    /// </summary>
    public string Current => ValueChanged.HasDelegate
        ? Value ?? string.Empty
        : _internalValue ?? Value ?? string.Empty;

    /// <summary>True when the bound field currently has validation messages.</summary>
    public bool IsInvalid => EditContextBridge.IsInvalid(CurrentEditContext, ValueExpression);

    /// <summary>The start of the slot range the caret covers, or <c>null</c> while blurred.</summary>
    public int? SelectionStart => _selectionStart;

    /// <summary>The end of the slot range the caret covers, or <c>null</c> while blurred.</summary>
    public int? SelectionEnd => _selectionEnd;

    /// <summary>The character of the logical slot at <paramref name="index"/>.</summary>
    public string CharAt(int index) => index >= 0 && index < Current.Length ? Current[index].ToString() : string.Empty;

    /// <summary>The accessible name of a slot: <c>Character N of M</c> in logical order.</summary>
    public string SlotAriaLabel(int index)
    {
        var position = index + 1;
        return $"Character {position} of {Math.Max(SlotCount, position)}";
    }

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

    private string? HtmlPattern => _mask is { } mask ? mask.HtmlPattern : Pattern;

    private string? EffectiveAutoComplete => AutoComplete ?? (IsNumericInput ? "one-time-code" : null);

    private bool IsNumericInput => _mask is { } mask ? mask.AllDigits : IsLegacyNumericPattern;

    /// <summary>
    /// The splatted input attributes with the explicit parameters merged over them, so the
    /// contract parameters win while <c>id</c>, <c>aria-*</c> and the rest still pass through.
    /// </summary>
    private IReadOnlyDictionary<string, object>? InputAttributes
    {
        get
        {
            var attributes = AdditionalAttributes;
            if (attributes is null || attributes.Count == 0)
            {
                return attributes;
            }

            List<string>? owned = null;
            AddOwned("name", Name is not null);
            AddOwned("required", Required);
            AddOwned("aria-required", Required);
            AddOwned("readonly", ReadOnly);
            AddOwned("aria-label", AriaLabel is not null);
            AddOwned("autocomplete", AutoComplete is not null);
            AddOwned("inputmode", InputMode is not null);
            AddOwned("pattern", Pattern is not null);

            return owned is null ? attributes : FormAttributeSplat.Without(attributes, owned.ToArray());

            void AddOwned(string key, bool conditioned)
            {
                if (conditioned)
                {
                    owned ??= new List<string>();
                    owned.Add(key);
                }
            }
        }
    }

    private bool IsLegacyNumericPattern =>
        string.IsNullOrEmpty(Pattern) || !Pattern.Any(char.IsLetter);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _validationWatcher.Attach(CurrentEditContext);
        _mask = OtpMask.TryCreate(Pattern);
        AllowedChars = _mask?.AllowedChars ?? Pattern;
    }

    private async Task HandleInputAsync(ChangeEventArgs args) => await SetValueAsync(args.Value?.ToString());

    private void HandleFocus() => SetFocused(true);

    private void HandleBlur() => SetFocused(false);

    internal async Task SetValueAsync(string? value)
    {
        var previousLength = Current.Length;
        var collapsedAtEnd = _selectionStart is { } start && _selectionEnd == start && start >= previousLength;
        var normalized = Normalize(value ?? string.Empty);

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
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression);
        Changed?.Invoke();
        StateHasChanged();
    }

    private string Normalize(string value)
    {
        if (_mask is { } mask)
        {
            var builder = new StringBuilder(mask.SlotCount);
            var logical = 0;
            foreach (var character in value)
            {
                if (logical >= mask.SlotCount)
                {
                    break;
                }

                // Separators, whitespace and anything the slot does not accept are dropped; the
                // next accepted character fills the next logical slot.
                if (char.IsWhiteSpace(character) || !mask.IsAllowed(logical, character))
                {
                    continue;
                }

                builder.Append(character);
                logical++;
            }

            return builder.ToString();
        }

        var normalized = value.Replace(" ", string.Empty);
        if (!string.IsNullOrEmpty(Pattern))
        {
            normalized = string.Concat(normalized.Where(character =>
                System.Text.RegularExpressions.Regex.IsMatch(character.ToString(), Pattern)));
        }

        return normalized.Length > Length ? normalized[..Math.Max(0, Length)] : normalized;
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
        var max = SlotCount;
        var start = Math.Min(Current.Length, Math.Max(0, max - 1));
        var end = Math.Min(Current.Length, Math.Max(start, max));
        _selectionStart = start;
        _selectionEnd = end;
    }

    /// <summary>The selection of the real input, normalised to a slot range by <c>dp-shadcn.js</c>.</summary>
    [JSInvokable]
    public void SetSelection(int start, int end)
    {
        var max = SlotCount;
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
        _validationWatcher.Dispose();

        GC.SuppressFinalize(this);
    }

    /// <summary>One render item of a segment mask: a run of slots or a separator literal.</summary>
    internal sealed class OtpLayoutItem
    {
        public OtpLayoutItem(IReadOnlyList<int>? slots, string literal)
        {
            Slots = slots;
            Literal = literal;
        }

        /// <summary>Logical slot indices of the group, or <c>null</c> for a separator.</summary>
        public IReadOnlyList<int>? Slots { get; }

        /// <summary>The separator text; empty for a slot group.</summary>
        public string Literal { get; }
    }

    /// <summary>A parsed segment mask: markers, allowed characters and the render layout.</summary>
    private sealed class OtpMask
    {
        private readonly IReadOnlyList<char> _markers;

        private OtpMask(string pattern, IReadOnlyList<char> markers, IReadOnlyList<OtpLayoutItem> layout)
        {
            Pattern = pattern;
            _markers = markers;
            Layout = layout;
            SlotCount = markers.Count;
            AllDigits = markers.All(marker => marker == '#');
            HtmlPattern = BuildHtmlPattern(markers);
            AllowedChars = BuildAllowedChars(markers);
        }

        public string Pattern { get; }

        public int SlotCount { get; }

        /// <summary>True when every marker is <c>#</c>, i.e. the control is a numeric OTP.</summary>
        public bool AllDigits { get; }

        public IReadOnlyList<OtpLayoutItem> Layout { get; }

        public string HtmlPattern { get; }

        public string AllowedChars { get; }

        public static OtpMask? TryCreate(string? pattern)
        {
            if (pattern is null || !IsSegmentPattern(pattern))
            {
                return null;
            }

            var markers = new List<char>();
            var layout = new List<OtpLayoutItem>();
            var slots = new List<int>();
            var literal = new StringBuilder();

            void FlushLiteral()
            {
                if (literal.Length == 0)
                {
                    return;
                }

                layout.Add(new OtpLayoutItem(null, literal.ToString()));
                literal.Clear();
            }

            void FlushSlots()
            {
                if (slots.Count == 0)
                {
                    return;
                }

                layout.Add(new OtpLayoutItem(slots.ToArray(), string.Empty));
                slots.Clear();
            }

            foreach (var character in pattern)
            {
                if (IsMarker(character))
                {
                    FlushLiteral();
                    slots.Add(markers.Count);
                    markers.Add(character);
                }
                else
                {
                    FlushSlots();
                    literal.Append(character);
                }
            }

            FlushSlots();
            FlushLiteral();

            return markers.Count == 0 ? null : new OtpMask(pattern, markers, layout);
        }

        public bool IsAllowed(int logicalIndex, char character)
        {
            if (logicalIndex < 0 || logicalIndex >= _markers.Count)
            {
                return false;
            }

            return _markers[logicalIndex] switch
            {
                '#' => character is >= '0' and <= '9',
                'A' => char.IsLetter(character),
                '*' => char.IsLetterOrDigit(character),
                _ => false,
            };
        }

        private static bool IsSegmentPattern(string? pattern)
        {
            if (string.IsNullOrEmpty(pattern) || pattern.IndexOfAny(MarkerChars) < 0)
            {
                return false;
            }

            // A pattern that still contains regex syntax (for example `^[0-9]$`) is the legacy
            // validation pattern, not a segment mask.
            return pattern.IndexOfAny(RegexSyntaxChars) < 0;
        }

        private static bool IsMarker(char character) => character is '#' or 'A' or '*';

        private static string BuildHtmlPattern(IReadOnlyList<char> markers)
        {
            var classes = new StringBuilder();
            if (markers.Contains('#'))
            {
                classes.Append("0-9");
            }

            if (markers.Contains('A') || markers.Contains('*'))
            {
                classes.Append("A-Za-z");
            }

            if (markers.Contains('*'))
            {
                classes.Append("0-9");
            }

            return $"[{classes}]{{{markers.Count}}}";
        }

        private static string BuildAllowedChars(IReadOnlyList<char> markers)
        {
            var classes = new StringBuilder();
            if (markers.Contains('#') || markers.Contains('*'))
            {
                classes.Append("0-9");
            }

            if (markers.Contains('A') || markers.Contains('*'))
            {
                classes.Append("A-Za-z");
            }

            return $"[{classes}]";
        }
    }


    /// <summary>Input type (<c>text</c>; the mobile keyboard hint follows it).</summary>
    [Parameter] public string Type { get; set; } = "text";

    /// <summary>
    /// Either a slot pattern or, when it contains no <c>#</c>/<c>A</c>/<c>*</c> marker, the legacy
    /// regular expression: <c>#</c> a digit, <c>A</c> a letter, <c>*</c> a letter or digit, every
    /// other character a literal separator. A pattern defines the slot count and the groups, so
    /// <see cref="Length"/> is ignored while one is set.
    /// </summary>
    [Parameter] public string? Pattern { get; set; }

    /// <summary>Container content: slots, groups, separators.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string EffectiveInputMode => InputMode ?? (_mask is { } mask
        ? (mask.AllDigits ? "numeric" : "text")
        : string.Equals(Type, "text", StringComparison.OrdinalIgnoreCase) ? "text" : "numeric");

    private string? ContainerClasses => MergeClass("cn-input-otp relative flex items-center has-disabled:opacity-50");

}
