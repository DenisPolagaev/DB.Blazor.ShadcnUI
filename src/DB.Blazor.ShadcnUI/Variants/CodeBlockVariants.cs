namespace DB.Blazor.ShadcnUI.Components;

/// <summary>shadcn/ui <c>codeBlockVariants.variant</c>.</summary>
public enum CodeBlockVariant
{
    /// <summary><c>default</c></summary>
    Default,
    /// <summary><c>destructive</c></summary>
    Destructive,
    /// <summary><c>terminal</c> — a shell session with a prompt, an optional caret and typing lines.</summary>
    Terminal,
}

/// <summary>shadcn/ui <c>code-block</c> density (<c>size</c> prop).</summary>
public enum CodeBlockSize
{
    /// <summary><c>default</c></summary>
    Default,
    /// <summary><c>sm</c></summary>
    Sm,
}

/// <summary>shadcn/ui <c>codeBlockLineVariants.variant</c>.</summary>
public enum CodeBlockLineVariant
{
    /// <summary><c>default</c></summary>
    Default,
    /// <summary><c>added</c></summary>
    Added,
    /// <summary><c>removed</c></summary>
    Removed,
    /// <summary><c>highlighted</c></summary>
    Highlighted,
}

/// <summary>The C# port of the <c>code-block.tsx</c> variant tables.</summary>
public static class CodeBlockVariants
{
    /// <summary><c>codeBlockVariants({ variant })</c>.</summary>
    public static string Get(CodeBlockVariant variant = CodeBlockVariant.Default) => variant switch
    {
        CodeBlockVariant.Destructive => "cn-code-block-variant-destructive",
        CodeBlockVariant.Terminal => "cn-code-block-variant-terminal",
        _ => "cn-code-block-variant-default",
    };

    /// <summary>The <c>data-variant</c> value.</summary>
    public static string ToDataValue(this CodeBlockVariant variant) => variant switch
    {
        CodeBlockVariant.Destructive => "destructive",
        CodeBlockVariant.Terminal => "terminal",
        _ => "default",
    };

    /// <summary>The <c>data-size</c> value.</summary>
    public static string ToDataValue(this CodeBlockSize size) => size == CodeBlockSize.Sm ? "sm" : "default";

    /// <summary>The <c>data-variant</c> value of a line.</summary>
    public static string ToDataValue(this CodeBlockLineVariant variant) => variant switch
    {
        CodeBlockLineVariant.Added => "added",
        CodeBlockLineVariant.Removed => "removed",
        CodeBlockLineVariant.Highlighted => "highlighted",
        _ => "default",
    };

    /// <summary><c>codeBlockLineVariants({ variant })</c>.</summary>
    public static string Line(CodeBlockLineVariant variant = CodeBlockLineVariant.Default) => variant switch
    {
        CodeBlockLineVariant.Added => "cn-code-block-line-variant-added",
        CodeBlockLineVariant.Removed => "cn-code-block-line-variant-removed",
        CodeBlockLineVariant.Highlighted => "cn-code-block-line-variant-highlighted",
        _ => "cn-code-block-line-variant-default",
    };
}
