using System.Globalization;
using System.Text.RegularExpressions;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Xunit;
using ZXing;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the additive 2D mode of <see cref="Barcode"/>. The rendered SVG path is decoded back into a
/// module grid and read with ZXing.Net, so the assertions exercise the encoder, the matrix geometry
/// and the 2D renderer together instead of comparing brittle golden strings.
/// </summary>
public class BarcodeQrTests : BunitContext
{
    [Theory]
    [InlineData("HELLO WORLD", QrErrorCorrection.L)]
    [InlineData("HELLO WORLD", QrErrorCorrection.M)]
    [InlineData("HELLO WORLD", QrErrorCorrection.Q)]
    [InlineData("HELLO WORLD", QrErrorCorrection.H)]
    [InlineData("01234567890123456789", QrErrorCorrection.M)]
    [InlineData("https://example.com/path?x=1&y=2", QrErrorCorrection.Q)]
    [InlineData("Привет, мир!", QrErrorCorrection.H)]
    public void QrCode_DecodesTheRenderedMatrix(string value, QrErrorCorrection errorCorrection)
    {
        var cut = RenderQr(value, errorCorrection);

        Assert.Equal(value, DecodeQr(cut));
    }

    [Fact]
    public void QrCode_AutoVersion_PicksTheSmallestFittingVersion()
    {
        // "HELLO WORLD" is alphanumeric and fits QR version 1 at Q; 21 modules + 2 * 10 quiet.
        var small = RenderQr("HELLO WORLD");
        Assert.Equal(41, ViewBoxSize(small));
        Assert.Equal("HELLO WORLD", DecodeQr(small));

        var longNumeric = new string('7', 120);
        var large = RenderQr(longNumeric);
        Assert.True(ViewBoxSize(large) > ViewBoxSize(small));
        Assert.Equal(longNumeric, DecodeQr(large));

        // A bigger alphanumeric payload crosses the version-7 boundary, exercising the version
        // information block and additional alignment patterns.
        var largeAlphanumeric = new string('A', 400);
        var widest = RenderQr(largeAlphanumeric, QrErrorCorrection.L);
        Assert.True(ViewBoxSize(widest) > ViewBoxSize(large));
        Assert.Equal(largeAlphanumeric, DecodeQr(widest));
    }

    [Fact]
    public void QrCode_ExplicitVersion_IsHonoured()
    {
        var cut = Render<Barcode>(parameters => parameters
            .Add(p => p.Type, BarcodeType.QrCode)
            .Add(p => p.Value, "HELLO WORLD")
            .Add(p => p.QrVersion, 10));

        // Version 10 is 57 modules; the default quiet zone adds 10 on each side.
        Assert.Equal(77, ViewBoxSize(cut));
        Assert.Equal("HELLO WORLD", DecodeQr(cut));
    }

    [Fact]
    public void QrCode_QuietZone_IsClampedToFourModules()
    {
        var clamped = Render<Barcode>(parameters => parameters
            .Add(p => p.Type, BarcodeType.QrCode)
            .Add(p => p.Value, "HELLO WORLD")
            .Add(p => p.QrVersion, 5)
            .Add(p => p.QuietZoneModules, 1));

        // Version 5 is 37 modules; the QR minimum quiet zone is 4 on each side.
        Assert.Equal(45, ViewBoxSize(clamped));
        Assert.Equal("HELLO WORLD", DecodeQr(clamped));

        var four = Render<Barcode>(parameters => parameters
            .Add(p => p.Type, BarcodeType.QrCode)
            .Add(p => p.Value, "HELLO WORLD")
            .Add(p => p.QrVersion, 5)
            .Add(p => p.QuietZoneModules, 4));

        Assert.Equal(ViewBoxSize(four), ViewBoxSize(clamped));
    }

    [Fact]
    public void QrCode_IgnoresBarHeight()
    {
        var thin = Render<Barcode>(parameters => parameters
            .Add(p => p.Type, BarcodeType.QrCode)
            .Add(p => p.Value, "HELLO WORLD")
            .Add(p => p.BarHeight, 1));
        var tall = Render<Barcode>(parameters => parameters
            .Add(p => p.Type, BarcodeType.QrCode)
            .Add(p => p.Value, "HELLO WORLD")
            .Add(p => p.BarHeight, 500));

        Assert.Equal(thin.Instance.ToSvg(), tall.Instance.ToSvg());
        Assert.Single(thin.FindAll("svg rect"));
        Assert.Single(thin.FindAll("svg path"));
        Assert.Empty(thin.FindAll("svg text"));
    }

    [Fact]
    public void QrCode_UsesAWidthBasedSquareWhenHeightIsNotSet()
    {
        var cut = Render<Barcode>(parameters => parameters
            .Add(p => p.Type, BarcodeType.QrCode)
            .Add(p => p.Value, "HELLO WORLD")
            .Add(p => p.Width, "160px"));

        var svg = cut.Find("svg");
        Assert.Equal("160px", svg.GetAttribute("width"));
        Assert.Equal("160px", svg.GetAttribute("height"));

        var viewBox = (svg.GetAttribute("viewBox") ?? svg.GetAttribute("viewbox"))!;
        var parts = viewBox.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(parts[2], parts[3]);
    }

    [Fact]
    public void Code128_DefaultOutput_StaysLinear()
    {
        var cut = Render<Barcode>(parameters => parameters
            .Add(p => p.Value, "RADZEN-12345"));

        var svg = cut.Find("svg");
        Assert.Equal("80px", svg.GetAttribute("height"));
        Assert.Equal("crispEdges", svg.GetAttribute("shape-rendering"));
        Assert.Empty(cut.FindAll("svg path"));
        Assert.True(cut.FindAll("svg rect").Count > 10);
        Assert.Contains("RADZEN-12345 12", cut.Find("svg text").TextContent);
        Assert.Equal(cut.Instance.ToSvg(), svg.OuterHtml);
    }

    [Fact]
    public void QrCode_RenderingIsCultureIndependent()
    {
        const string value = "https://example.com/QR?n=12345";
        var original = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var invariant = RenderQr(value).Instance.ToSvg();

            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            var german = RenderQr(value).Instance.ToSvg();

            CultureInfo.CurrentCulture = new CultureInfo("ar-SA");
            var arabic = RenderQr(value).Instance.ToSvg();

            Assert.Equal(invariant, german);
            Assert.Equal(invariant, arabic);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void QrCode_TooLongForAnExplicitVersion_RendersAnInlineError()
    {
        var cut = Render<Barcode>(parameters => parameters
            .Add(p => p.Type, BarcodeType.QrCode)
            .Add(p => p.Value, new string('9', 500))
            .Add(p => p.QrVersion, 1));

        var error = cut.Find("text[data-slot='barcode-error']");
        Assert.Contains("does not fit QR version 1", error.TextContent);
        Assert.Empty(cut.FindAll("svg path"));
    }

    private IRenderedComponent<Barcode> RenderQr(
        string value,
        QrErrorCorrection errorCorrection = QrErrorCorrection.Q)
    {
        return Render<Barcode>(parameters => parameters
            .Add(p => p.Type, BarcodeType.QrCode)
            .Add(p => p.Value, value)
            .Add(p => p.ErrorCorrection, errorCorrection));
    }

    private static string DecodeQr(IRenderedComponent<Barcode> cut)
    {
        var size = ViewBoxSize(cut);
        var modules = ReadModules(cut, size);

        const int scale = 8;
        var pixelSize = size * scale;
        var pixels = new byte[pixelSize * pixelSize * 3];

        for (var y = 0; y < pixelSize; y++)
        {
            for (var x = 0; x < pixelSize; x++)
            {
                var value = modules[y / scale, x / scale] ? (byte)0 : (byte)255;
                var index = ((y * pixelSize) + x) * 3;
                pixels[index] = value;
                pixels[index + 1] = value;
                pixels[index + 2] = value;
            }
        }

        var source = new RGBLuminanceSource(
            pixels,
            pixelSize,
            pixelSize,
            RGBLuminanceSource.BitmapFormat.RGB24);

        var reader = new BarcodeReaderGeneric();
        reader.Options!.TryHarder = true;
        reader.Options.PossibleFormats = new[] { BarcodeFormat.QR_CODE };

        var result = reader.Decode(source);
        Assert.NotNull(result);
        return result!.Text;
    }

    private static bool[,] ReadModules(IRenderedComponent<Barcode> cut, int size)
    {
        var path = cut.Find("svg path").GetAttribute("d");
        Assert.NotNull(path);

        var modules = new bool[size, size];
        foreach (Match match in Regex.Matches(path!, @"M(\d+) (\d+)h(\d+)v1h-(\d+)z"))
        {
            var x = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            var y = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
            var width = int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);

            for (var i = 0; i < width; i++)
            {
                modules[y, x + i] = true;
            }
        }

        return modules;
    }

    private static int ViewBoxSize(IRenderedComponent<Barcode> cut)
    {
        var svg = cut.Find("svg");
        var viewBox = svg.GetAttribute("viewBox") ?? svg.GetAttribute("viewbox");
        Assert.NotNull(viewBox);

        var parts = viewBox!.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return (int)double.Parse(parts[2], CultureInfo.InvariantCulture);
    }
}
