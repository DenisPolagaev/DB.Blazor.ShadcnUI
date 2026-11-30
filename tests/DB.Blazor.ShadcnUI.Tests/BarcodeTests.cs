using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="Barcode"/> component and the ported encoder: known symbology vectors,
/// checksums, the SVG contract (<c>data-slot</c>, <c>role="img"</c>, <c>aria-label</c>, viewBox,
/// crisp edges, bars and text), invalid-input fallback and the parameter-to-geometry plumbing.
/// </summary>
public class BarcodeTests : BunitContext
{
    [Fact]
    public void Code128_KnownVectorAndChecksum()
    {
        var widths = BarcodeEncoder.EncodeCode128B("RADZEN-12345", out var checksum);

        Assert.Equal(12, checksum);
        Assert.True(Barcode.HasChecksum(BarcodeType.Code128));
        Assert.NotEmpty(widths);
        Assert.True(widths.Count > 6);

        var cut = Render<Barcode>(parameters => parameters
            .Add(p => p.Value, "RADZEN-12345")
            .Add(p => p.Type, BarcodeType.Code128));

        Assert.Contains("RADZEN-12345 12", cut.Find("svg text").TextContent);
    }

    [Fact]
    public void Code39_KnownStartAndCharacterPatterns()
    {
        var widths = BarcodeEncoder.EncodeCode39("A");

        // '*' start: n w n n w n w n n, then the inter-character gap, then 'A'.
        Assert.Equal(new[] { 1, 2, 1, 1, 2, 1, 2, 1, 1 }, widths.Take(9));
        Assert.Equal(1, widths[9]);
        Assert.Equal(new[] { 2, 1, 1, 1, 1, 2, 1, 1, 2 }, widths.Skip(10).Take(9));
        Assert.False(Barcode.HasChecksum(BarcodeType.Code39));
        Assert.Throws<ArgumentException>(() => BarcodeEncoder.EncodeCode39("a!"));
    }

    [Fact]
    public void Ean13_KnownVector()
    {
        var bits = BarcodeEncoder.EncodeEan13("4006381333931", out var checksum);

        Assert.Equal("1", checksum);
        Assert.Equal(95, bits.Length);
        Assert.StartsWith("101", bits);
        Assert.EndsWith("101", bits);
        Assert.True(Barcode.HasChecksum(BarcodeType.Ean13));
    }

    [Fact]
    public void Ean8_KnownVector()
    {
        var bits = BarcodeEncoder.EncodeEan8("96385074", out var checksum);

        Assert.Equal("4", checksum);
        Assert.Equal(67, bits.Length);
        Assert.StartsWith("101", bits);
        Assert.EndsWith("101", bits);
    }

    [Fact]
    public void UpcA_KnownVector()
    {
        var bits = BarcodeEncoder.EncodeUpcA("036000291452", out var checksum);

        Assert.Equal("2", checksum);
        Assert.Equal(95, bits.Length);
        Assert.StartsWith("101", bits);
    }

    [Fact]
    public void IsbnAndIssn_EncodeAsEan13()
    {
        var isbn = BarcodeEncoder.EncodeIsbnAsEan13("9780306406157", out var isbnCheck);
        var issn = BarcodeEncoder.EncodeIssnAsEan13("03785955", out var issnCheck);

        Assert.Equal(95, isbn.Length);
        Assert.Equal("7", isbnCheck);
        Assert.Equal(95, issn.Length);
        Assert.False(string.IsNullOrEmpty(issnCheck));
        Assert.True(Barcode.HasChecksum(BarcodeType.Isbn));
        Assert.True(Barcode.HasChecksum(BarcodeType.Issn));
    }

    [Fact]
    public void Msi_KnownChecksumAndFraming()
    {
        var bits = BarcodeEncoder.EncodeMsiPlessey("123456", out var checksum);

        Assert.Equal("6", checksum);
        Assert.StartsWith("110", bits);
        Assert.EndsWith("1001", bits);
        Assert.True(Barcode.HasChecksum(BarcodeType.Msi));
    }

    [Fact]
    public void Telepen_KnownChecksum()
    {
        var widths = BarcodeEncoder.EncodeTelepen("ABC", out var checksum);

        Assert.Equal("56", checksum);
        Assert.NotEmpty(widths);
        Assert.True(Barcode.HasChecksum(BarcodeType.Telepen));
    }

    [Fact]
    public void Itf_KnownFramingAndPaddedDigits()
    {
        var even = BarcodeEncoder.EncodeItf("123456");
        var odd = BarcodeEncoder.EncodeItf("12345");

        Assert.Equal(new[] { 1, 1, 1, 1 }, even.Take(4));
        Assert.Equal(new[] { 3, 1, 1 }, even.TakeLast(3));
        Assert.Equal(even.Count, odd.Count);
        Assert.False(even.SequenceEqual(odd));
    }

    [Fact]
    public void Codabar_KnownFramingAndInvalidCharacter()
    {
        var widths = BarcodeEncoder.EncodeCodabar("A1234B");
        var implicitGuards = BarcodeEncoder.EncodeCodabar("1234");

        Assert.NotEmpty(widths);
        Assert.Equal(widths.Count, implicitGuards.Count);
        Assert.Throws<ArgumentException>(() => BarcodeEncoder.EncodeCodabar("E123"));
    }

    [Fact]
    public void Pharmacode_EncodesAndValidatesTheRange()
    {
        var (bars, width) = BarcodeEncoder.EncodePharmacode("1234", 50, 10);

        Assert.NotEmpty(bars);
        Assert.True(width > 20);
        Assert.All(bars, bar => Assert.Equal(50, bar.Height));
        Assert.Throws<ArgumentException>(() => BarcodeEncoder.EncodePharmacode("2", 50, 10));
        Assert.Throws<ArgumentException>(() => BarcodeEncoder.EncodePharmacode("131071", 50, 10));
    }

    [Fact]
    public void Postnet_KnownChecksumAndShortBars()
    {
        var (bars, _) = BarcodeEncoder.EncodePostnet("12345", 50, 10, out var checksum);

        Assert.Equal("5", checksum);
        Assert.Equal(32, bars.Count);
        Assert.Contains(bars, bar => bar.Height < 50);
        Assert.True(Barcode.HasChecksum(BarcodeType.Postnet));
    }

    [Fact]
    public void Rm4scc_KnownChecksum()
    {
        var (bars, _) = BarcodeEncoder.EncodeRm4scc("AB", 60, 10, out var checksum);

        Assert.Equal("M", checksum);
        Assert.Equal(14, bars.Count);
        Assert.True(Barcode.HasChecksum(BarcodeType.Rm4scc));
    }

    [Theory]
    [InlineData(BarcodeType.Code128, true)]
    [InlineData(BarcodeType.Code39, false)]
    [InlineData(BarcodeType.Ean13, true)]
    [InlineData(BarcodeType.Ean8, true)]
    [InlineData(BarcodeType.UpcA, true)]
    [InlineData(BarcodeType.Itf, false)]
    [InlineData(BarcodeType.Postnet, true)]
    [InlineData(BarcodeType.Rm4scc, true)]
    [InlineData(BarcodeType.Codabar, false)]
    [InlineData(BarcodeType.Pharmacode, false)]
    [InlineData(BarcodeType.Isbn, true)]
    [InlineData(BarcodeType.Issn, true)]
    [InlineData(BarcodeType.Msi, true)]
    [InlineData(BarcodeType.Telepen, true)]
    public void HasChecksum_MatchesTheRadzenSet(BarcodeType type, bool expected)
    {
        Assert.Equal(expected, Barcode.HasChecksum(type));
    }

    [Fact]
    public void Svg_RendersTheShadcnContract()
    {
        var cut = Render<Barcode>(parameters => parameters
            .Add(p => p.Value, "RADZEN-12345")
            .Add(p => p.Width, "240px")
            .Add(p => p.Height, "64px"));

        var svg = cut.Find("svg");
        Assert.Equal("barcode", svg.GetAttribute("data-slot"));
        Assert.Equal("img", svg.GetAttribute("role"));
        Assert.Equal("Barcode RADZEN-12345", svg.GetAttribute("aria-label"));
        Assert.Equal("crispEdges", svg.GetAttribute("shape-rendering"));
        Assert.Equal("240px", svg.GetAttribute("width"));
        Assert.Equal("64px", svg.GetAttribute("height"));
        Assert.NotNull(svg.GetAttribute("viewBox") ?? svg.GetAttribute("viewbox"));
        Assert.True(cut.FindAll("svg rect").Count > 10);
        Assert.Contains("RADZEN-12345", cut.Find("svg text").TextContent);
    }

    [Fact]
    public void ShowValueAndShowChecksum_ToggleTheTextLine()
    {
        var hidden = Render<Barcode>(parameters => parameters
            .Add(p => p.Value, "RADZEN-12345")
            .Add(p => p.ShowValue, false));

        Assert.Empty(hidden.FindAll("svg text"));

        var noChecksum = Render<Barcode>(parameters => parameters
            .Add(p => p.Value, "RADZEN-12345")
            .Add(p => p.ShowChecksum, false));

        Assert.Equal("RADZEN-12345", noChecksum.Find("svg text").TextContent.Trim());
    }

    [Fact]
    public void QuietZoneBarHeightAndFontSize_FlowIntoTheGeometry()
    {
        var narrow = Render<Barcode>(parameters => parameters
            .Add(p => p.Value, "RADZEN-12345")
            .Add(p => p.QuietZoneModules, 0)
            .Add(p => p.BarHeight, 30)
            .Add(p => p.FontSize, 18));
        var wide = Render<Barcode>(parameters => parameters
            .Add(p => p.Value, "RADZEN-12345")
            .Add(p => p.QuietZoneModules, 20)
            .Add(p => p.BarHeight, 30)
            .Add(p => p.FontSize, 18));

        var narrowViewBox = ViewBoxWidth(narrow);
        var wideViewBox = ViewBoxWidth(wide);
        Assert.Equal(40, wideViewBox - narrowViewBox, 3);
        Assert.Equal("30", narrow.FindAll("svg rect")[1].GetAttribute("height"));
        Assert.Equal("18", narrow.Find("svg text").GetAttribute("font-size"));
    }

    [Fact]
    public void InvalidInput_RendersAnInlineErrorInsteadOfThrowing()
    {
        var cut = Render<Barcode>(parameters => parameters
            .Add(p => p.Type, BarcodeType.Ean13)
            .Add(p => p.Value, "123"));

        var error = cut.Find("text[data-slot='barcode-error']");
        Assert.Contains("EAN-13 requires 12 or 13 digits.", error.TextContent);
        Assert.Single(cut.FindAll("svg rect"));
        Assert.Equal("Barcode 123", cut.Find("svg").GetAttribute("aria-label"));
    }

    [Fact]
    public void EmptyValue_RendersTheBackgroundOnly()
    {
        var cut = Render<Barcode>();

        Assert.Single(cut.FindAll("svg rect"));
        Assert.Empty(cut.FindAll("svg text"));
        Assert.Equal("Barcode ", cut.Find("svg").GetAttribute("aria-label"));
    }

    [Fact]
    public void ValueStyleAndCustomAriaLabel_AreApplied()
    {
        var cut = Render<Barcode>(parameters => parameters
            .Add(p => p.Value, "4006381333931")
            .Add(p => p.Type, BarcodeType.Ean13)
            .Add(p => p.AriaLabel, "GTIN 4006381333931")
            .Add(p => p.ValueStyle, "font-family: monospace"));

        Assert.Equal("GTIN 4006381333931", cut.Find("svg").GetAttribute("aria-label"));
        Assert.Equal("font-family: monospace", cut.Find("svg text").GetAttribute("style"));
    }

    [Fact]
    public void ToSvg_MatchesTheRenderedDom()
    {
        var cut = Render<Barcode>(parameters => parameters
            .Add(p => p.Value, "RADZEN-12345")
            .Add(p => p.Type, BarcodeType.Code128)
            .Add(p => p.Width, "260px")
            .Add(p => p.Height, "72px"));

        Assert.Equal(cut.Instance.ToSvg(), cut.Find("svg").OuterHtml);
    }

    [Fact]
    public void ToSvg_EncodesBarsAsRectangles()
    {
        var cut = Render<Barcode>(parameters => parameters
            .Add(p => p.Value, "RADZEN-12345")
            .Add(p => p.Type, BarcodeType.Code128));
        var svg = cut.Instance.ToSvg();

        Assert.StartsWith("<svg ", svg, StringComparison.Ordinal);
        Assert.EndsWith("</svg>", svg, StringComparison.Ordinal);
        Assert.Contains("shape-rendering=\"crispEdges\"", svg);
        Assert.Contains("data-slot=\"barcode\"", svg);
        Assert.Contains("<rect", svg);
        Assert.Contains("<text", svg);
        Assert.Contains("RADZEN-12345", svg);
    }

    private static double ViewBoxWidth(IRenderedComponent<Barcode> cut)
    {
        var viewBox = cut.Find("svg").GetAttribute("viewBox") ?? cut.Find("svg").GetAttribute("viewbox");
        var parts = viewBox!.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return double.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture);
    }
}
