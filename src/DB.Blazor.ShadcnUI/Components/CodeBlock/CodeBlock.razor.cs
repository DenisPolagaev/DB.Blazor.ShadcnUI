using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CodeBlock : ShadcnComponent
{
    /// <summary>The prompt glyph a terminal block prefixes to every line.</summary>
    private const string DefaultPrompt = "$";

    private CodeBlockContext? _context;

    /// <summary>Visual variant, <c>default</c> like shadcn.</summary>
    [Parameter] public CodeBlockVariant Variant { get; set; } = CodeBlockVariant.Default;

    /// <summary>Density, <c>default</c> or <c>sm</c>.</summary>
    [Parameter] public CodeBlockSize Size { get; set; } = CodeBlockSize.Default;

    /// <summary>
    /// Prompt shown by the <see cref="CodeBlockVariant.Terminal"/> variant; <see langword="null"/>
    /// hides it and any other value replaces the default <c>$</c>.
    /// </summary>
    [Parameter] public string? Prompt { get; set; } = DefaultPrompt;

    /// <summary>Ends the last terminal line with a blinking caret.</summary>
    [Parameter] public bool ShowCaret { get; set; }

    /// <summary>Fades the terminal lines in one after another (CSS only, no JS).</summary>
    [Parameter] public bool Typing { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The configuration the nested parts inherit; rebuilt whenever the parameters change.</summary>
    private CodeBlockContext Context => _context ??= new CodeBlockContext
    {
        Variant = Variant,
        Prompt = Prompt,
        ShowCaret = ShowCaret,
        Typing = Typing,
    };

    /// <inheritdoc />
    protected override void OnParametersSet() => _context = null;

    private string? Classes => MergeClass(Cx(
        "cn-code-block group/code-block relative flex w-full min-w-0 flex-col overflow-hidden",
        CodeBlockVariants.Get(Variant)));
}
