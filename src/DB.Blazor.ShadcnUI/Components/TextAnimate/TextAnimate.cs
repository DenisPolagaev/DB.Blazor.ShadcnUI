using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Magic UI <c>TextAnimate</c>, plus the <c>TypingAnimation</c> and <c>WordRotate</c> registry items
/// that share its keyframes: one component that reveals text by word or character, types it, or
/// rotates and morphs between a list of words.
/// </summary>
/// <remarks>
/// <para>
/// The reveal modes are pure CSS: every segment carries its own delay and duration, so a page with
/// no JavaScript still shows the final text and a reduced-motion user gets it without motion. Typing
/// and rotation are driven by a single <c>Task.Delay</c> loop per instance (one tick per
/// grapheme or per word), never a render loop.
/// </para>
/// <para>
/// Durations are milliseconds. <c>0</c> means the Magic UI default for the mode: 300 ms for a reveal
/// segment, 100 ms per typed grapheme, 2500 ms per rotated word. <see cref="Stagger"/> is the delay
/// between two reveal segments; <c>0</c> derives it from the duration and the segment count, exactly
/// like Magic UI's <c>staggerChildren: duration / segments.length</c>.
/// </para>
/// </remarks>
public sealed class TextAnimate : ShadcnComponent, IDisposable
{
    private const int DefaultRevealDuration = 300;
    private const int DefaultTypingDuration = 100;
    private const int DefaultRotateDuration = 2500;
    private const int PauseDelay = 1000;

    private static readonly HashSet<string> Tags = new(StringComparer.OrdinalIgnoreCase)
    {
        "article", "div", "h1", "h2", "h3", "h4", "h5", "h6", "li", "p", "section", "span",
    };

    private readonly List<string> _items = [];
    private readonly List<string> _segments = [];
    private readonly List<string> _typingGraphemes = [];

    private string? _signature;
    private int _visibleGraphemes;
    private int _itemIndex;
    private bool _deleting;
    private bool _complete;
    private bool _pendingRestart;
    private CancellationTokenSource? _cancellation;

    /// <summary>The text to animate. Empty when the component is driven purely by <see cref="Items"/>.</summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>How the text is split and revealed.</summary>
    [Parameter]
    public TextAnimateMode Mode { get; set; } = TextAnimateMode.ByWord;

    /// <summary>The words used by <see cref="TextAnimateMode.Rotate"/> and <see cref="TextAnimateMode.Morph"/>.</summary>
    [Parameter]
    public string[]? Items { get; set; }

    /// <summary>
    /// The enter animation of the reveal modes. <c>FadeIn</c> by default, matching the upstream
    /// <c>animation</c> prop; the demo uses <see cref="TextAnimateVariant.BlurInUp"/>.
    /// </summary>
    [Parameter]
    public TextAnimateVariant Animation { get; set; } = TextAnimateVariant.FadeIn;

    /// <summary>
    /// Milliseconds per animation step: a reveal segment duration, a typed grapheme, or the dwell of
    /// a rotated word. <c>0</c> selects the Magic UI default for the mode.
    /// </summary>
    [Parameter]
    public int Duration { get; set; }

    /// <summary>Milliseconds before the first step starts.</summary>
    [Parameter]
    public int Delay { get; set; }

    /// <summary>
    /// Milliseconds between two reveal segments. <c>0</c> derives it from the duration and the
    /// segment count.
    /// </summary>
    [Parameter]
    public int Stagger { get; set; }

    /// <summary>Keeps typing or rotating. Reveal segments repeat their animation when enabled.</summary>
    [Parameter]
    public bool Loop { get; set; }

    /// <summary>Shows the blinking caret while typing.</summary>
    [Parameter]
    public bool Cursor { get; set; } = true;

    /// <summary>The character drawn as the typing caret.</summary>
    [Parameter]
    public string CursorCharacter { get; set; } = "|";

    /// <summary>Plays the reveal once instead of repeating it when <see cref="Loop"/> is set.</summary>
    [Parameter]
    public bool Once { get; set; }

    /// <summary>The element rendered for the text: <c>p</c> by default, any heading, span or div.</summary>
    [Parameter]
    public string As { get; set; } = "p";

    /// <summary>
    /// The accessible name. Defaults to the complete text, so a screen reader never hears the
    /// partially typed or currently rotated glyphs.
    /// </summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>The text of the typing mode that has been revealed so far.</summary>
    public string DisplayText => string.Concat(_typingGraphemes.Take(_visibleGraphemes));

    /// <summary>The word currently shown by the rotate and morph modes.</summary>
    public string CurrentItem => _items.Count == 0 ? string.Empty : _items[_itemIndex];

    /// <summary>The zero-based word index of the rotate and morph modes.</summary>
    public int CurrentIndex => _itemIndex;

    /// <summary>True once typing or rotation has stopped on its final word.</summary>
    public bool IsComplete => _complete;

    /// <summary>The reveal segments of the current render.</summary>
    public IReadOnlyList<string> Segments => _segments;

    private string? _tagSource;
    private string _tagName = "p";

    private string TagName => _tagName;

    private bool IsInline => string.Equals(TagName, "span", StringComparison.Ordinal);

    private bool IsRotating => Mode is TextAnimateMode.Rotate or TextAnimateMode.Morph;

    private int EffectiveDuration => Duration > 0
        ? Duration
        : Mode switch
        {
            TextAnimateMode.Typing => DefaultTypingDuration,
            TextAnimateMode.Rotate or TextAnimateMode.Morph => DefaultRotateDuration,
            _ => DefaultRevealDuration,
        };

    private int EffectiveStagger
    {
        get
        {
            if (Stagger > 0)
            {
                return Stagger;
            }

            var count = Math.Max(1, _segments.Count);
            return Math.Max(1, (int)Math.Round((double)EffectiveDuration / count));
        }
    }

    private string AccessibleLabel
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(AriaLabel))
            {
                return AriaLabel;
            }

            if (IsRotating)
            {
                return CurrentItem;
            }

            if (!string.IsNullOrWhiteSpace(Text))
            {
                return Text;
            }

            return string.Join(", ", _items);
        }
    }

    private bool ShowCursor => Cursor && Mode == TextAnimateMode.Typing && !_complete;

    private string? Classes => MergeClass(Cx("cn-text-animate", IsInline ? "cn-text-animate-inline" : null));

    private string Signature
    {
        get
        {
            var builder = new StringBuilder(64)
                .Append(Mode)
                .Append('|')
                .Append(Text)
                .Append('|')
                .Append(Animation)
                .Append('|')
                .Append(Duration)
                .Append('|')
                .Append(Delay)
                .Append('|')
                .Append(Stagger)
                .Append('|')
                .Append(Loop)
                .Append('|')
                .Append(Once);

            if (Items is not null)
            {
                foreach (var item in Items)
                {
                    builder.Append('\u0001').Append(item);
                }
            }

            return builder.ToString();
        }
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (!string.Equals(_tagSource, As, StringComparison.Ordinal))
        {
            _tagSource = As;
            _tagName = Tags.Contains(As) ? As.ToLowerInvariant() : "p";
        }

        var signature = Signature;
        if (string.Equals(signature, _signature, StringComparison.Ordinal))
        {
            return;
        }

        _signature = signature;
        Reset();
    }

    /// <inheritdoc />
    protected override Task OnAfterRenderAsync(bool firstRender)
    {
        if (_pendingRestart)
        {
            _pendingRestart = false;
            Restart();
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Advances one animation step synchronously. The timer calls it; public so a host or a test can
    /// drive typing without waiting for the clock.
    /// </summary>
    /// <returns><see langword="true"/> when the visible content changed.</returns>
    public bool Advance()
    {
        var step = Step();
        if (step.Changed)
        {
            StateHasChanged();
        }

        return step.Changed;
    }

    /// <summary>Moves the rotate and morph modes to the next word.</summary>
    /// <returns><see langword="true"/> when another word was shown.</returns>
    public bool Next()
    {
        if (!IsRotating || _items.Count <= 1)
        {
            return false;
        }

        if (!Loop && _itemIndex >= _items.Count - 1)
        {
            _complete = true;
            return false;
        }

        _itemIndex = (_itemIndex + 1) % _items.Count;
        _complete = false;
        StateHasChanged();
        return true;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _cancellation?.Cancel();
        _cancellation?.Dispose();
        _cancellation = null;
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var sequence = 0;

        builder.OpenElement(sequence++, "style");
        builder.AddContent(sequence++, Styles);
        builder.CloseElement();

        builder.OpenElement(sequence++, TagName);
        builder.AddAttribute(sequence++, "data-slot", "text-animate");
        builder.AddAttribute(sequence++, "data-mode", Mode.ToDataValue());
        builder.AddAttribute(sequence++, "data-animation", Animation.ToDataValue());
        builder.AddAttribute(sequence++, "data-loop", Loop ? "true" : "false");
        builder.AddAttribute(sequence++, "data-once", Once ? "true" : "false");
        builder.AddAttribute(sequence++, "class", Classes);
        if (!string.IsNullOrWhiteSpace(Style))
        {
            builder.AddAttribute(sequence++, "style", Style);
        }

        if (!string.IsNullOrWhiteSpace(AccessibleLabel))
        {
            builder.AddAttribute(sequence++, "aria-label", AccessibleLabel);
        }

        builder.AddMultipleAttributes(sequence++, AdditionalAttributes);

        if (Mode == TextAnimateMode.Typing)
        {
            RenderTyping(builder, ref sequence);
        }
        else if (IsRotating)
        {
            RenderRotated(builder, ref sequence);
        }
        else
        {
            RenderSegments(builder, ref sequence);
        }

        builder.CloseElement();
    }

    private void RenderTyping(RenderTreeBuilder builder, ref int sequence)
    {
        builder.OpenElement(sequence++, "span");
        builder.AddAttribute(sequence++, "data-slot", "text-animate-typed");
        builder.AddAttribute(sequence++, "aria-hidden", "true");
        builder.AddContent(sequence++, DisplayText);
        builder.CloseElement();

        if (!ShowCursor)
        {
            return;
        }

        builder.OpenElement(sequence++, "span");
        builder.AddAttribute(sequence++, "data-slot", "text-animate-cursor");
        builder.AddAttribute(sequence++, "class", "cn-text-animate-cursor");
        builder.AddAttribute(sequence++, "aria-hidden", "true");
        builder.AddContent(sequence++, CursorCharacter);
        builder.CloseElement();
    }

    private void RenderRotated(RenderTreeBuilder builder, ref int sequence)
    {
        builder.OpenElement(sequence++, "span");
        builder.AddAttribute(sequence++, "data-slot", "text-animate-item");
        builder.AddAttribute(sequence++, "class", "cn-text-animate-item");
        builder.AddAttribute(sequence++, "aria-hidden", "true");
        builder.SetKey(_itemIndex);
        builder.AddContent(sequence++, CurrentItem);
        builder.CloseElement();
    }

    private void RenderSegments(RenderTreeBuilder builder, ref int sequence)
    {
        var duration = EffectiveDuration;
        var stagger = EffectiveStagger;

        for (var index = 0; index < _segments.Count; index++)
        {
            builder.OpenElement(sequence++, "span");
            builder.AddAttribute(sequence++, "data-slot", "text-animate-segment");
            builder.AddAttribute(sequence++, "class", "cn-text-animate-segment");
            builder.AddAttribute(
                sequence++,
                "style",
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"--cn-text-delay: {Delay + (index * stagger)}ms; --cn-text-duration: {duration}ms"));
            builder.AddAttribute(sequence++, "aria-hidden", "true");
            builder.SetKey(index);
            builder.AddContent(sequence++, _segments[index]);
            builder.CloseElement();
        }
    }

    private void Reset()
    {
        _cancellation?.Cancel();
        _cancellation?.Dispose();
        _cancellation = null;

        _items.Clear();
        if (Items is { Length: > 0 })
        {
            foreach (var item in Items)
            {
                if (item is not null)
                {
                    _items.Add(item);
                }
            }
        }
        else if (!string.IsNullOrEmpty(Text))
        {
            _items.Add(Text);
        }

        _segments.Clear();
        if (Mode == TextAnimateMode.PerCharacter)
        {
            _segments.AddRange(Graphemes(Text ?? string.Empty));
        }
        else if (Mode == TextAnimateMode.ByWord)
        {
            _segments.AddRange(SplitWords(Text ?? string.Empty));
        }

        _itemIndex = 0;
        _visibleGraphemes = 0;
        _deleting = false;
        _complete = false;
        LoadTypingWord();
        _pendingRestart = RequiresTimer;
    }

    private void LoadTypingWord()
    {
        _typingGraphemes.Clear();
        _typingGraphemes.AddRange(Graphemes(CurrentItem));
    }

    private bool RequiresTimer => Mode switch
    {
        TextAnimateMode.Typing => _items.Count > 0,
        TextAnimateMode.Rotate or TextAnimateMode.Morph => _items.Count > 1,
        _ => false,
    };

    private void Restart()
    {
        if (!RequiresTimer)
        {
            return;
        }

        var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        _ = RunAsync(cancellation.Token);
    }

    private async Task RunAsync(CancellationToken token)
    {
        try
        {
            var wait = Delay > 0 ? Delay : EffectiveDuration;

            while (!token.IsCancellationRequested)
            {
                if (wait > 0)
                {
                    await Task.Delay(wait, token).ConfigureAwait(false);
                }

                StepResult step = default;
                await InvokeAsync(() =>
                {
                    if (token.IsCancellationRequested)
                    {
                        return Task.CompletedTask;
                    }

                    step = Step();
                    if (step.Changed)
                    {
                        StateHasChanged();
                    }

                    return Task.CompletedTask;
                }).ConfigureAwait(false);

                if (!step.Changed)
                {
                    return;
                }

                wait = step.Wait;
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        catch (InvalidOperationException)
        {
            // The renderer can be tearing down while the last tick is queued.
        }
    }

    private StepResult Step()
    {
        if (Mode == TextAnimateMode.Typing)
        {
            return StepTyping();
        }

        if (!IsRotating || _items.Count <= 1)
        {
            return default;
        }

        if (!Loop && _itemIndex >= _items.Count - 1)
        {
            _complete = true;
            return default;
        }

        _itemIndex = (_itemIndex + 1) % _items.Count;
        return new StepResult(true, EffectiveDuration);
    }

    private StepResult Complete()
    {
        _complete = true;
        return new StepResult(true, 0);
    }

    private StepResult StepTyping()
    {
        if (_complete || _typingGraphemes.Count == 0)
        {
            return default;
        }

        if (!_deleting)
        {
            if (_visibleGraphemes < _typingGraphemes.Count)
            {
                _visibleGraphemes++;
                return new StepResult(true, EffectiveDuration);
            }

            var lastWord = _itemIndex >= _items.Count - 1;
            if (!Loop && lastWord)
            {
                return Complete();
            }

            _deleting = true;
            return new StepResult(true, PauseDelay);
        }

        if (_visibleGraphemes > 0)
        {
            _visibleGraphemes--;
            return new StepResult(true, Math.Max(1, EffectiveDuration / 2));
        }

        _itemIndex = (_itemIndex + 1) % Math.Max(1, _items.Count);
        _deleting = false;
        LoadTypingWord();
        return new StepResult(true, EffectiveDuration);
    }

    private static IEnumerable<string> Graphemes(string text)
    {
        var enumerator = StringInfo.GetTextElementEnumerator(text);
        while (enumerator.MoveNext())
        {
            yield return enumerator.GetTextElement();
        }
    }

    /// <summary>
    /// Splits on whitespace while keeping the separators, which is Magic UI's
    /// <c>children.split(/(\s+)/)</c>: the spaces are segments too, so the rendered text keeps its
    /// exact whitespace.
    /// </summary>
    private static IEnumerable<string> SplitWords(string text)
    {
        if (text.Length == 0)
        {
            yield return string.Empty;
            yield break;
        }

        var start = 0;
        var index = 0;
        while (index < text.Length)
        {
            if (!char.IsWhiteSpace(text[index]))
            {
                index++;
                continue;
            }

            if (index > start)
            {
                yield return text[start..index];
            }

            var whitespaceStart = index;
            while (index < text.Length && char.IsWhiteSpace(text[index]))
            {
                index++;
            }

            yield return text[whitespaceStart..index];
            start = index;
        }

        if (start < text.Length)
        {
            yield return text[start..];
        }
    }

    private readonly record struct StepResult(bool Changed, int Wait);

    private const string Styles = """
        .cn-text-animate{white-space:pre-wrap}
        .cn-text-animate-inline{display:inline-block}
        .cn-text-animate-segment{display:inline-block;white-space:pre;animation-duration:var(--cn-text-duration,300ms);animation-delay:var(--cn-text-delay,0ms);animation-timing-function:cubic-bezier(.215,.61,.355,1);animation-fill-mode:both}
        .cn-text-animate[data-animation=fade-in] .cn-text-animate-segment{animation-name:cn-text-fade-in}
        .cn-text-animate[data-animation=blur-in] .cn-text-animate-segment{animation-name:cn-text-blur-in}
        .cn-text-animate[data-animation=blur-in-up] .cn-text-animate-segment{animation-name:cn-text-blur-in-up}
        .cn-text-animate[data-animation=blur-in-down] .cn-text-animate-segment{animation-name:cn-text-blur-in-down}
        .cn-text-animate[data-animation=slide-up] .cn-text-animate-segment{animation-name:cn-text-slide-up}
        .cn-text-animate[data-animation=slide-down] .cn-text-animate-segment{animation-name:cn-text-slide-down}
        .cn-text-animate[data-animation=slide-left] .cn-text-animate-segment{animation-name:cn-text-slide-left}
        .cn-text-animate[data-animation=slide-right] .cn-text-animate-segment{animation-name:cn-text-slide-right}
        .cn-text-animate[data-animation=scale-up] .cn-text-animate-segment{animation-name:cn-text-scale-up;animation-timing-function:cubic-bezier(.34,1.56,.64,1)}
        .cn-text-animate[data-animation=scale-down] .cn-text-animate-segment{animation-name:cn-text-scale-down;animation-timing-function:cubic-bezier(.34,1.56,.64,1)}
        .cn-text-animate[data-loop=true][data-once=false] .cn-text-animate-segment{animation-iteration-count:infinite}
        .cn-text-animate-item{display:inline-block}
        .cn-text-animate[data-mode=rotate] .cn-text-animate-item{animation:cn-text-rotate-in 250ms ease-out both}
        .cn-text-animate[data-mode=morph] .cn-text-animate-item{animation:cn-text-morph-in 300ms cubic-bezier(.215,.61,.355,1) both}
        .cn-text-animate-cursor{display:inline-block;margin-left:.05em;animation:cn-text-cursor 1.1s step-end infinite}
        @keyframes cn-text-fade-in{from{opacity:0;transform:translateY(20px)}to{opacity:1;transform:none}}
        @keyframes cn-text-blur-in{from{opacity:0;filter:blur(10px)}to{opacity:1;filter:blur(0)}}
        @keyframes cn-text-blur-in-up{from{opacity:0;filter:blur(10px);transform:translateY(20px)}to{opacity:1;filter:blur(0);transform:none}}
        @keyframes cn-text-blur-in-down{from{opacity:0;filter:blur(10px);transform:translateY(-20px)}to{opacity:1;filter:blur(0);transform:none}}
        @keyframes cn-text-slide-up{from{opacity:0;transform:translateY(20px)}to{opacity:1;transform:none}}
        @keyframes cn-text-slide-down{from{opacity:0;transform:translateY(-20px)}to{opacity:1;transform:none}}
        @keyframes cn-text-slide-left{from{opacity:0;transform:translateX(20px)}to{opacity:1;transform:none}}
        @keyframes cn-text-slide-right{from{opacity:0;transform:translateX(-20px)}to{opacity:1;transform:none}}
        @keyframes cn-text-scale-up{from{opacity:0;transform:scale(.5)}to{opacity:1;transform:scale(1)}}
        @keyframes cn-text-scale-down{from{opacity:0;transform:scale(1.5)}to{opacity:1;transform:scale(1)}}
        @keyframes cn-text-rotate-in{from{opacity:0;transform:translateY(-50%)}to{opacity:1;transform:none}}
        @keyframes cn-text-morph-in{from{opacity:0;filter:blur(8px);transform:scale(.96)}to{opacity:1;filter:blur(0);transform:none}}
        @keyframes cn-text-cursor{0%,70%,100%{opacity:1}20%,50%{opacity:0}}
        @media (prefers-reduced-motion:reduce){.cn-text-animate-segment,.cn-text-animate-item{animation:none!important}.cn-text-animate-cursor{animation:none!important;opacity:1}}
        """;
}
