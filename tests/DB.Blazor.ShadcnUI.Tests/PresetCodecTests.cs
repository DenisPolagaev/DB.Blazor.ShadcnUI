using DB.Blazor.ShadcnUI;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the preset codec to shadcn/ui's wire format. The expected codes come from the upstream
/// <c>@shadcn/registry</c> implementation for the same configs.
/// </summary>
public class PresetCodecTests
{
    [Fact]
    public void Default_EncodesToB0()
    {
        Assert.Equal("b0", PresetCodec.Encode(PresetCodec.Default));

        var decoded = PresetCodec.Decode("b0");
        Assert.NotNull(decoded);
        Assert.Equal(PresetCodec.Default, decoded);
    }

    [Theory]
    [InlineData("vega", "bIkeymG")]
    [InlineData("nova", "b0")]
    public void Style_MatchesTheUpstreamCode(string style, string expected)
    {
        var config = PresetCodec.Default with { Style = style };
        Assert.Equal(expected, PresetCodec.Encode(config));
    }

    [Fact]
    public void ThemeAndChartColor_MatchTheUpstreamCode()
    {
        var config = PresetCodec.Default with { Theme = "blue", ChartColor = "blue" };
        Assert.Equal("b1Ymqvgiu", PresetCodec.Encode(config));

        var styles = PresetCodec.Default with { Style = "luma", Radius = "large" };
        Assert.Equal("b1VlItxQ", PresetCodec.Encode(styles));
    }

    [Fact]
    public void Decode_RoundTripsEveryField()
    {
        var config = new PresetConfig(
            "sera", "taupe", "emerald", "violet", "phosphor", "playfair-display",
            "instrument-serif", "large", "bold", "inverted-translucent");

        var code = PresetCodec.Encode(config);
        var decoded = PresetCodec.Decode(code);

        Assert.NotNull(decoded);
        Assert.Equal(config, decoded);
        Assert.Equal(code, PresetCodec.Encode(decoded!));
    }

    [Fact]
    public void VersionOne_DecodesWithoutChartColor()
    {
        var decoded = PresetCodec.Decode("a0");

        Assert.NotNull(decoded);
        Assert.Equal(PresetCodec.Default with { FontHeading = "inherit", ChartColor = "neutral" }, decoded);
    }

    [Theory]
    [InlineData("")]
    [InlineData("x0")]
    [InlineData("b!")]
    [InlineData("b")]
    public void InvalidCodes_ReturnNull(string code)
    {
        Assert.Null(PresetCodec.Decode(code));
        Assert.False(PresetCodec.IsPresetCode(code));
    }

    [Fact]
    public void Random_StaysInsideTheOptionSets()
    {
        for (var i = 0; i < 50; i++)
        {
            var config = PresetCodec.Random(new Random(i));
            var decoded = PresetCodec.Decode(PresetCodec.Encode(config));

            Assert.Equal(config, decoded);
            Assert.Contains(config.Style, PresetCodec.Styles);
            Assert.Contains(config.Font, PresetCodec.Fonts);
            Assert.Contains(config.IconLibrary, PresetCodec.IconLibraries);
        }
    }
}
