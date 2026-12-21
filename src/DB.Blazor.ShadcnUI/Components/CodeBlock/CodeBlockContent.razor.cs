using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CodeBlockContent : ShadcnComponent
{
    [Inject] private IJSRuntime Js { get; set; } = default!;

    private const string DefaultPrompt = "$";
    private const int TypingStaggerMilliseconds = 60;

    private const string TypingLineClasses =
        "cn-code-block-line-typing animate-in fade-in-0 duration-300";

    private ElementReference _pre;
    private IJSObjectReference? _module;
    private bool _disposed;
    private IReadOnlyList<string>? _lines;

    private const string LineBase =
        "cn-code-block-line relative block min-h-lh after:absolute after:top-0 after:select-none " +
        "in-data-numbered:col-span-2 in-data-numbered:grid in-data-numbered:grid-cols-subgrid " +
        "in-data-numbered:[counter-increment:line] in-data-numbered:before:content-[counter(line)] " +
        "in-data-numbered:before:select-none " +
        "in-data-numbered:supports-[content:counter(line)_/_'']:before:content-[counter(line)_/_'']";

    private static readonly string[] LineClassByVariant = VariantTable.Create<CodeBlockLineVariant>(
        static variant => Cn.Join(LineBase, CodeBlockVariants.Line(variant))!);

    /// <summary>Code as plain text. When set, the content is split into the upstream line spans.</summary>
    [Parameter] public string? Code { get; set; }

    /// <summary>
    /// Language passed to the optional highlighter (shiki). <c>ansi</c> is built into the reader
    /// module and colours terminal output from ANSI SGR escapes without any external provider.
    /// </summary>
    [Parameter] public string? Language { get; set; }

    /// <summary>Wraps long lines (<c>data-wrap</c>).</summary>
    [Parameter] public bool Wrap { get; set; }

    /// <summary>Renders the upstream line-number grid (<c>data-numbered</c>).</summary>
    [Parameter] public bool LineNumbers { get; set; }

    /// <summary>First line number (the upstream <c>startLine</c>).</summary>
    [Parameter] public int StartLine { get; set; } = 1;

    /// <summary>Enables the optional shiki bridge; without a provider the plain text stays.</summary>
    [Parameter] public bool Highlight { get; set; } = true;

    /// <summary>Per-line diff/highlight variants, in order.</summary>
    [Parameter] public IReadOnlyList<CodeBlockLineVariant>? LineVariants { get; set; }

    /// <summary>Overrides the terminal variant inherited from <see cref="CodeBlock"/>.</summary>
    [Parameter] public CodeBlockVariant? Variant { get; set; }

    /// <summary>
    /// Prompt prefixed to every terminal line; <see langword="null"/> hides it. When left unset,
    /// the prompt of the surrounding <see cref="CodeBlock"/> is inherited (or <c>$</c>).
    /// </summary>
    [Parameter] public string? Prompt { get; set; }

    /// <summary>Whether the consumer supplied <see cref="Prompt"/> on this instance.</summary>
    private bool HasPromptParameter { get; set; }

    /// <inheritdoc />
    public override Task SetParametersAsync(ParameterView parameters)
    {
        HasPromptParameter = false;
        foreach (var parameter in parameters)
        {
            if (string.Equals(parameter.Name, nameof(Prompt), StringComparison.Ordinal))
            {
                HasPromptParameter = true;
                break;
            }
        }

        return base.SetParametersAsync(parameters);
    }

    /// <summary>Ends the last terminal line with a blinking caret.</summary>
    [Parameter] public bool ShowCaret { get; set; }

    /// <summary>Fades the terminal lines in one after another (CSS only, no JS).</summary>
    [Parameter] public bool Typing { get; set; }

    /// <summary>Manual content (usually <see cref="CodeBlockLine"/> items); wins over <see cref="Code"/>.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    [CascadingParameter] private CodeBlockContext? Parent { get; set; }

    private bool HasLines => ChildContent is null && Code is not null &&
        (LineNumbers || LineVariants is not null || !string.IsNullOrEmpty(Language) || IsTerminal);

    private CodeBlockVariant EffectiveVariant => Variant ?? Parent?.Variant ?? CodeBlockVariant.Default;

    private bool IsTerminal => EffectiveVariant == CodeBlockVariant.Terminal;

    private string? TerminalDataVariant => IsTerminal ? CodeBlockVariant.Terminal.ToDataValue() : null;

    private bool TypingValue => IsTerminal && (Typing || Parent?.Typing == true);

    private bool ShowCaretValue => IsTerminal && (ShowCaret || Parent?.ShowCaret == true);

    /// <summary>The prompt of a terminal block; <see langword="null"/> outside the terminal variant.</summary>
    private string? EffectivePrompt => !IsTerminal ? null
        : HasPromptParameter ? Prompt
        : Parent is null ? DefaultPrompt
        : Parent.Prompt;

    /// <summary>The context nested <see cref="CodeBlockLine"/> items inherit from manual content.</summary>
    private CodeBlockContext ChildContext => new()
    {
        Variant = EffectiveVariant,
        Prompt = EffectivePrompt,
        ShowCaret = ShowCaretValue,
        Typing = TypingValue,
    };

    /// <summary>The code split into lines; rebuilt only when <see cref="Code"/> changes.</summary>
    /// <remarks>
    /// The markup asks for the list once per line (<c>SplitLines[index]</c>), so recomputing it per
    /// access re-normalized and re-split the whole snippet for every line of every render.
    /// </remarks>
    private IReadOnlyList<string> SplitLines => _lines ??= BuildLines();

    private IReadOnlyList<string> BuildLines()
    {
        if (Code is null)
        {
            return [];
        }

        var normalized = Code.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n');
        return normalized.Length == 0 ? [string.Empty] : normalized.Split('\n');
    }

    /// <inheritdoc />
    protected override void OnParametersSet() => _lines = null;

    private string CounterReset => $"counter-reset: line {StartLine - 1}";

    private CodeBlockLineVariant LineVariantAt(int index) =>
        LineVariants is not null && index < LineVariants.Count ? LineVariants[index] : CodeBlockLineVariant.Default;

    private string LineClasses(int index) => Cx(
        LineClassByVariant[VariantTable.Index((int)LineVariantAt(index), LineClassByVariant.Length)],
        TypingValue ? TypingLineClasses : null)!;

    private string? LineStyle(int index) =>
        TypingValue ? $"animation-delay: {index * TypingStaggerMilliseconds}ms" : null;

    private bool ShowCaretAt(int index) => ShowCaretValue && index == SplitLines.Count - 1;

    private string? Classes => MergeClass(Cx(
        "cn-code-block-content min-h-0 min-w-0 scroll-fade-x scrollbar-thin overflow-auto text-start font-mono outline-none data-wrap:scroll-fade-y data-wrap:wrap-break-word data-wrap:whitespace-pre-wrap",
        TypingValue ? "cn-code-block-typing" : null));

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed || !Highlight || Code is null || string.IsNullOrEmpty(Language))
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, "./_content/DB.Blazor.ShadcnUI/dp-code-block.js");
            await ShadcnJs.InvokeVoidAsync(_module, "bindCodeBlockContent", _pre, Code, Language);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            // No highlighter module / prerender / disconnected circuit: plain text is the contract.
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        _disposed = true;
        return ValueTask.CompletedTask;
    }
}
