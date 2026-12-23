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
    private string? _mergedBase;
    private string? _mergedClass;
    private string? _mergedResult;
    private bool _hasMerged;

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
    protected static string? Cx(string? first, string? second, string? third)
    {
        var left = Cx(first, second);
        var right = Cx(third);
        if (left is null)
        {
            return right;
        }

        return right is null ? left : string.Concat(left, " ", right);
    }

    /// <summary>Four-value overload: avoids the <c>params</c> array.</summary>
    protected static string? Cx(string? first, string? second, string? third, string? fourth) =>
        Cx(Cx(first, second, third), fourth);

    /// <summary>Merges the component's shadcn class list with the consumer's <see cref="Class"/>.</summary>
    /// <remarks>
    /// Called from the <c>Classes</c> property of every component on every render; the join and the
    /// tailwind-merge pass are memoized in <see cref="Cn.Merge(string?, string?)"/>. A repeat render
    /// with the same inputs (the common case) is answered from the last result on this instance,
    /// avoiding even the shared cache probe.
    /// </remarks>
    protected string? MergeClass(string? baseClasses)
    {
        if (_hasMerged &&
            ReferenceEquals(_mergedBase, baseClasses) &&
            ReferenceEquals(_mergedClass, Class))
        {
            return _mergedResult;
        }

        var merged = Cn.Merge(baseClasses, Class);
        _mergedBase = baseClasses;
        _mergedClass = Class;
        _mergedResult = merged;
        _hasMerged = true;
        return merged;
    }

    /// <summary>Joins the consumer's <see cref="Style"/> with one component-computed declaration.</summary>
    protected string? StyleWith(string? value) => CombineStyles(Style, value);

    /// <summary>Joins the consumer's <see cref="Style"/> with two component-computed declarations.</summary>
    protected string? StyleWith(string? first, string? second) => CombineStyles(Style, first, second);

    /// <summary>Joins the consumer's <see cref="Style"/> with three component-computed declarations.</summary>
    protected string? StyleWith(string? first, string? second, string? third) =>
        CombineStyles(Style, first, second, third);

    /// <summary>Joins the consumer's <see cref="Style"/> with four component-computed declarations.</summary>
    protected string? StyleWith(string? first, string? second, string? third, string? fourth) =>
        CombineStyles(Style, first, second, third, fourth);

    /// <summary>Joins the consumer's <see cref="Style"/> with any number of component-computed declarations.</summary>
    /// <remarks>
    /// The fixed-arity overloads above cover every built-in call site without allocating a
    /// <c>params</c> array; this fallback still keeps the trimmed <c>;</c>-separated contract.
    /// </remarks>
    protected string? StyleWith(params string?[] values) => CombineStyles(Style, values);

    private static string? CombineStyles(string? style, string? value) =>
        Join2(NormalizeStyle(style), NormalizeStyle(value));

    private static string? CombineStyles(string? style, string? first, string? second) =>
        Join3(NormalizeStyle(style), NormalizeStyle(first), NormalizeStyle(second));

    private static string? CombineStyles(string? style, string? first, string? second, string? third) =>
        Join4(NormalizeStyle(style), NormalizeStyle(first), NormalizeStyle(second), NormalizeStyle(third));

    private static string? CombineStyles(string? style, string? first, string? second, string? third, string? fourth) =>
        Join5(
            NormalizeStyle(style),
            NormalizeStyle(first),
            NormalizeStyle(second),
            NormalizeStyle(third),
            NormalizeStyle(fourth));

    private static string? Join2(string? first, string? second)
    {
        if (first is null)
        {
            return second;
        }

        return second is null ? first : string.Concat(first, "; ", second);
    }

    private static string? Join3(string? first, string? second, string? third)
    {
        if (first is null)
        {
            return Join2(second, third);
        }

        if (second is null)
        {
            return Join2(first, third);
        }

        if (third is null)
        {
            return string.Concat(first, "; ", second);
        }

        var builder = new StringBuilder(first.Length + second.Length + third.Length + 4);
        builder.Append(first).Append("; ").Append(second).Append("; ").Append(third);
        return builder.ToString();
    }

    private static string? Join4(string? first, string? second, string? third, string? fourth)
    {
        if (first is null)
        {
            return Join3(second, third, fourth);
        }

        if (second is null)
        {
            return Join3(first, third, fourth);
        }

        if (third is null)
        {
            return Join3(first, second, fourth);
        }

        if (fourth is null)
        {
            return Join3(first, second, third);
        }

        var builder = new StringBuilder(first.Length + second.Length + third.Length + fourth.Length + 6);
        builder.Append(first).Append("; ").Append(second).Append("; ").Append(third).Append("; ").Append(fourth);
        return builder.ToString();
    }

    private static string? Join5(string? first, string? second, string? third, string? fourth, string? fifth)
    {
        if (first is null)
        {
            return Join4(second, third, fourth, fifth);
        }

        if (second is null)
        {
            return Join4(first, third, fourth, fifth);
        }

        if (third is null)
        {
            return Join4(first, second, fourth, fifth);
        }

        if (fourth is null)
        {
            return Join4(first, second, third, fifth);
        }

        if (fifth is null)
        {
            return Join4(first, second, third, fourth);
        }

        var builder = new StringBuilder(
            first.Length + second.Length + third.Length + fourth.Length + fifth.Length + 8);
        builder.Append(first).Append("; ").Append(second).Append("; ").Append(third).Append("; ")
            .Append(fourth).Append("; ").Append(fifth);
        return builder.ToString();
    }

    private static string? CombineStyles(string? style, string?[] values)
    {
        StringBuilder? builder = null;
        AppendNormalized(ref builder, style);
        foreach (var value in values)
        {
            AppendNormalized(ref builder, value);
        }

        return builder?.ToString();
    }

    private static string? NormalizeStyle(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.AsSpan().Trim().TrimEnd(" ;");
        if (trimmed.IsEmpty)
        {
            return null;
        }

        return trimmed.Length == value.Length ? value : trimmed.ToString();
    }

    private static void AppendNormalized(ref StringBuilder? builder, string? value)
    {
        var normalized = NormalizeStyle(value);
        if (normalized is null)
        {
            return;
        }

        builder ??= new StringBuilder(normalized.Length + 16);
        if (builder.Length > 0)
        {
            builder.Append("; ");
        }

        builder.Append(normalized);
    }
}


