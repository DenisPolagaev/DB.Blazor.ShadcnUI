using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphDiff : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private static readonly Dictionary<GraphDiffSign, string> SignGlyph = new()
    {
        [GraphDiffSign.Add] = "+",
        [GraphDiffSign.Remove] = "-",
        [GraphDiffSign.Keep] = " ",
    };

    /// <summary>The changed lines.</summary>
    [Parameter] public IReadOnlyList<GraphDiffRow> Rows { get; set; } = [];

    /// <summary>A total row drawn under a rule.</summary>
    [Parameter] public GraphDiffRow? Footer { get; set; }

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

    private RenderFragment RenderLine(GraphDiffRow row) => builder =>
    {
        var sign = SignOf(row);
        var tone = ToneOf(sign);

        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "class", "grid grid-cols-[1.25rem_minmax(0,1fr)_8ch] items-baseline gap-x-3");

        builder.OpenElement(2, "span");
        builder.AddAttribute(3, "aria-hidden", "true");
        builder.AddAttribute(4, "class", Cx("text-center select-none", sign == GraphDiffSign.Keep ? GraphClasses.Tone(GraphTone.Empty, Palette) : tone));
        builder.AddContent(5, SignGlyph[sign]);
        builder.CloseElement();

        builder.OpenElement(6, "span");
        builder.AddAttribute(7, "class", tone);
        builder.AddContent(8, row.Label);
        builder.CloseElement();

        builder.OpenElement(9, "span");
        builder.AddAttribute(10, "class", Cx("text-right tabular-nums", tone));
        builder.AddContent(11, row.Value);
        builder.CloseElement();

        builder.CloseElement();
    };

    private static GraphDiffSign SignOf(GraphDiffRow row)
    {
        if (row.Sign is not null)
        {
            return row.Sign.Value;
        }

        var value = row.Value.TrimStart();
        if (value.StartsWith('+'))
        {
            return GraphDiffSign.Add;
        }

        return value.StartsWith('-') || value.StartsWith('−') ? GraphDiffSign.Remove : GraphDiffSign.Keep;
    }

    private string ToneOf(GraphDiffSign sign) => sign switch
    {
        GraphDiffSign.Add => GraphClasses.Tone(GraphTone.Primary, Palette),
        GraphDiffSign.Remove => GraphClasses.Tone(GraphTone.Secondary, Palette),
        _ => "text-foreground",
    };
}
