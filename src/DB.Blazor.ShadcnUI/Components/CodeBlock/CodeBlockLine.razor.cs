using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CodeBlockLine : ShadcnComponent
{
    /// <summary>Diff/highlight variant of the line.</summary>
    [Parameter] public CodeBlockLineVariant Variant { get; set; } = CodeBlockLineVariant.Default;

    /// <summary>Plain line text; ignored when <see cref="ChildContent"/> is set.</summary>
    [Parameter] public string? Text { get; set; }

    /// <summary>
    /// Terminal prompt of this line, overriding the one inherited from the surrounding
    /// <see cref="CodeBlock"/>; <see langword="null"/> hides it.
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

    [Parameter] public RenderFragment? ChildContent { get; set; }

    [CascadingParameter] private CodeBlockContext? Parent { get; set; }

    private string? EffectivePrompt => HasPromptParameter
        ? Prompt
        : Parent?.Variant == CodeBlockVariant.Terminal ? Parent.Prompt : null;

    private const string LineBase =
        "cn-code-block-line relative block min-h-lh after:absolute after:top-0 after:select-none " +
        "in-data-numbered:col-span-2 in-data-numbered:grid in-data-numbered:grid-cols-subgrid " +
        "in-data-numbered:[counter-increment:line] in-data-numbered:before:content-[counter(line)] " +
        "in-data-numbered:before:select-none " +
        "in-data-numbered:supports-[content:counter(line)_/_'']:before:content-[counter(line)_/_'']";

    private static readonly string[] LineByVariant = VariantTable.Create<CodeBlockLineVariant>(
        static variant => Cn.Join(LineBase, CodeBlockVariants.Line(variant))!);

    private string? Classes => MergeClass(LineByVariant[VariantTable.Index((int)Variant, LineByVariant.Length)]);
}
