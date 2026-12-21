using System.Text;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Base class of every component in the library. It owns the three parameters every shadcn/ui
/// component accepts (<c>className</c>, <c>style</c> and pass-through HTML attributes) plus the two
/// helpers a port needs: <c>Cx</c> (clsx join) and <see cref="MergeClass"/> (clsx +
/// tailwind-merge).
/// </summary>
/// <remarks>
/// There is deliberately no <c>Id</c> parameter: in React <c>id</c> is just another prop, so here
/// it flows through <see cref="AdditionalAttributes"/> and lands on the root element unchanged.
/// Components that need an id for ARIA wiring generate one internally (<see cref="ElementId"/>).
/// </remarks>
public abstract class ShadcnComponent : ComponentBase
{
    private string? _generatedId;

    /// <summary>
    /// The nearest <see cref="DirectionProvider"/> direction. Portalled panels copy it
    /// onto their own root as <c>dir</c>, because moving a node to <c>document.body</c> drops CSS
    /// inheritance from the provider wrapper.
    /// </summary>
    [CascadingParameter]
    protected ShadcnDirection? DirectionContext { get; set; }

    /// <summary>The cascading direction as <c>ltr</c>/<c>rtl</c>, or <see langword="null"/> when none is set.</summary>
    protected string? DirectionAttribute => DirectionContext?.ToDataValue();

    /// <summary>Extra classes, merged with the component's own class list through <see cref="Cn.Merge(string?, string?)"/>.</summary>
    [Parameter]
    public string? Class { get; set; }

    /// <summary>Inline style for the root element.</summary>
    [Parameter]
    public string? Style { get; set; }

    /// <summary>Any unmatched attribute is splatted onto the root element (<c>aria-*</c>, <c>data-*</c>, <c>id</c>, <c>@onclick</c>, …).</summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    /// <summary>Namespace of the generated ids; overridden by components that need a meaningful prefix.</summary>
    protected virtual string SlotName => "component";

    /// <summary>A generated id for this component instance, used by <c>aria-controls</c>/<c>aria-labelledby</c>.</summary>
    protected string ElementId => _generatedId ??= ShadcnId.New(SlotName);

    /// <summary>Joins classes without conflict resolution (use for nested fragments of one element).</summary>
    protected static string? Cx(params string?[] values) => Cn.Join(values);

    /// <summary>One-value overload: avoids the <c>params</c> array.</summary>
    protected static string? Cx(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>Two-value overload: avoids the <c>params</c> array and the single-value copy.</summary>
    protected static string? Cx(string? first, string? second)
    {
        var left = string.IsNullOrWhiteSpace(first) ? null : first.Trim();
        var right = string.IsNullOrWhiteSpace(second) ? null : second.Trim();
        if (left is null)
        {
            return right;
        }

        return right is null ? left : string.Concat(left, " ", right);
    }

    /// <summary>Three-value overload: avoids the <c>params</c> array.</summary>
    protected static string? Cx(string? first, string? second, string? third) =>
        Cx(Cx(first, second), third);

    /// <summary>Merges the component's shadcn class list with the consumer's <see cref="Class"/>.</summary>
    /// <remarks>
    /// Called from the <c>Classes</c> property of every component on every render; the join and the
    /// tailwind-merge pass are memoized in <see cref="Cn.Merge(string?, string?)"/>, so a repeat
    /// render costs a dictionary probe and allocates nothing.
    /// </remarks>
    protected string? MergeClass(string? baseClasses) => Cn.Merge(baseClasses, Class);

    /// <summary>
    /// Builds the attribute dictionary of a root element from the component's own attributes,
    /// followed by <see cref="AdditionalAttributes"/> so unmatched consumer attributes still pass
    /// through. <see langword="null"/> values are skipped, so conditional attributes disappear from
    /// the markup exactly like a conditional Razor attribute.
    /// </summary>
    protected IReadOnlyDictionary<string, object> BuildRootAttributes(params (string Name, object? Value)[] attributes)
    {
        var result = new Dictionary<string, object>(attributes.Length, StringComparer.Ordinal);
        foreach (var (name, value) in attributes)
        {
            if (value is not null)
            {
                result[name] = value;
            }
        }

        if (AdditionalAttributes is not null)
        {
            foreach (var pair in AdditionalAttributes)
            {
                result[pair.Key] = pair.Value;
            }
        }

        return result;
    }

    /// <summary>Joins the consumer's <see cref="Style"/> with component-computed declarations.</summary>
    /// <remarks>
    /// Runs on every render, so it appends straight into a <see cref="System.Text.StringBuilder"/>
    /// (the previous version materialized a list and re-trimmed it with LINQ).
    /// </remarks>
    protected string? StyleWith(params string?[] values)
    {
        StringBuilder? builder = null;
        Append(ref builder, Style);
        foreach (var value in values)
        {
            Append(ref builder, value);
        }

        return builder?.ToString();

        static void Append(ref StringBuilder? builder, string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            var trimmed = value.AsSpan().Trim().TrimEnd(" ;");
            if (trimmed.IsEmpty)
            {
                return;
            }

            builder ??= new StringBuilder(trimmed.Length);
            if (builder.Length > 0)
            {
                builder.Append("; ");
            }

            builder.Append(trimmed);
        }
    }
}


