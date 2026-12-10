namespace DB.Blazor.ShadcnUI.Blocks;

/// <summary>One figure of a <see cref="MetricsContent"/> strip.</summary>
/// <param name="Name">The metric label.</param>
/// <param name="Value">The formatted value, currency included (<c>$287,654.00</c>).</param>
/// <param name="Change">The formatted change (<c>+8.32%</c>).</param>
/// <param name="Positive">True paints the change green, false red.</param>
public sealed record MetricItem(string Name, string Value, string Change, bool Positive);

/// <summary>
/// Content of the four-figure metric strip (<see cref="Metrics01Block"/>).
/// </summary>
public sealed record MetricsContent(IReadOnlyList<MetricItem> Items)
{
    /// <summary>The figures the upstream metric block ships.</summary>
    public static MetricsContent Default { get; } = new(
        Items:
        [
            new("Profit", "$287,654.00", "+8.32%", true),
            new("Late payments", "$9,435.00", "-12.64%", false),
            new("Pending orders", "$173,229.00", "+2.87%", true),
            new("Operating costs", "$52,891.00", "-5.73%", false),
        ]);
}
