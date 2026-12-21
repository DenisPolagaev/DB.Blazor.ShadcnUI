using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A barcode rendered as SVG with the shadcn/ui markup contract. The 1D symbologies are a Razor
/// port of Radzen's <c>RadzenBarcode</c> with the same parameters and output; <see cref="BarcodeType.QrCode"/>
/// adds a built-in 2D QR encoder. The output is a single, deterministic SVG string exposed through
/// <see cref="ToSvg"/>.
/// </summary>
/// <remarks>
/// <para>
/// Encoding happens entirely in C#; no JavaScript, canvas or third-party library is involved. An
/// invalid value never throws from the component: the SVG renders an inline error message instead.
/// </para>
/// <para>
/// The 1D encoder is ported from Radzen.Blazor (MIT); see <see cref="BarcodeEncoder"/> for the
/// attribution header. The QR encoder is an internal implementation of ISO/IEC 18004.
/// </para>
/// </remarks>
public partial class Barcode : ShadcnComponent
{
    private const string ErrorViewBoxWidth = "320";

    // Encoding (especially QR code generation) and SVG string assembly are far more expensive than
    // a parameter comparison, and a parent re-render passes the same parameters again. The cached
    // SVG is invalidated whenever any input that affects the markup changes.
    private RenderKey? _renderKey;
    private string? _renderedSvg;
    private IReadOnlyDictionary<string, object>? _additionalSource;
    private string? _additionalSignature;

    private string RenderedSvg
    {
        get
        {
            var key = new RenderKey(
                Value,
                Type,
                Width,
                Height,
                Foreground,
                Background,
                QuietZoneModules,
                BarHeight,
                ErrorCorrection,
                QrVersion,
                ShowValue,
                ShowChecksum,
                FontSize,
                ValueStyle,
                TextMarginTop,
                AriaLabel,
                Class,
                Style,
                ShadcnLocalizer.CurrentCulture.Name,
                AdditionalAttributesSignature());
            if (_renderKey == key && _renderedSvg is not null)
            {
                return _renderedSvg;
            }

            _renderedSvg = ToSvg();
            _renderKey = key;
            return _renderedSvg;
        }
    }

    /// <summary>The value to encode.</summary>
    [Parameter]
    public string Value { get; set; } = string.Empty;

    /// <summary>The symbology, <see cref="BarcodeType.Code128"/> by default.</summary>
    [Parameter]
    public BarcodeType Type { get; set; } = BarcodeType.Code128;

    /// <summary>The rendered SVG width; accepts CSS units (<c>100%</c> by default).</summary>
    [Parameter]
    public string Width { get; set; } = "100%";

    /// <summary>
    /// The rendered SVG height; accepts CSS units. When <c>null</c> (the default), 1D symbologies
    /// fall back to <c>80px</c> and 2D symbologies use the <see cref="Width"/> value as a square.
    /// </summary>
    [Parameter]
    public string? Height { get; set; }

    /// <summary>The bar colour, <c>#000</c> by default.</summary>
    [Parameter]
    public string Foreground { get; set; } = "#000";

    /// <summary>The background colour, <c>#FFF</c> by default.</summary>
    [Parameter]
    public string Background { get; set; } = "#FFF";

    /// <summary>
    /// The quiet zone in modules on both sides, 10 by default. For <see cref="BarcodeType.QrCode"/>
    /// the value is clamped to a minimum of 4 modules, as required by the QR specification.
    /// </summary>
    [Parameter]
    public int QuietZoneModules { get; set; } = 10;

    /// <summary>
    /// The bar height in view-box units, 50 by default. Ignored by <see cref="BarcodeType.QrCode"/>,
    /// whose modules are square.
    /// </summary>
    [Parameter]
    public double BarHeight { get; set; } = 50;

    /// <summary>
    /// The QR Reed–Solomon error correction level, <see cref="QrErrorCorrection.Q"/> by default.
    /// Ignored by 1D symbologies.
    /// </summary>
    [Parameter]
    public QrErrorCorrection ErrorCorrection { get; set; } = QrErrorCorrection.Q;

    /// <summary>
    /// The QR version (1–40), or 0 (the default) to select the smallest version that fits the value.
    /// Ignored by 1D symbologies.
    /// </summary>
    [Parameter]
    public int QrVersion { get; set; }

    /// <summary>Renders the encoded value under the bars; ignored by <see cref="BarcodeType.QrCode"/>.</summary>
    [Parameter]
    public bool ShowValue { get; set; } = true;

    /// <summary>
    /// Renders the symbology checksum next to the value when <see cref="HasChecksum"/> is true;
    /// ignored by <see cref="BarcodeType.QrCode"/>.
    /// </summary>
    [Parameter]
    public bool ShowChecksum { get; set; } = true;

    /// <summary>The text size in view-box units, 12 by default.</summary>
    [Parameter]
    public double FontSize { get; set; } = 12;

    /// <summary>Extra inline CSS applied to the value text.</summary>
    [Parameter]
    public string? ValueStyle { get; set; }

    /// <summary>The gap between the bars and the text in view-box units, 6 by default.</summary>
    [Parameter]
    public double TextMarginTop { get; set; } = 6;

    /// <summary>The accessible label; <c>Barcode {Value}</c> by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Returns whether <paramref name="type"/> exposes a checksum text.</summary>
    /// <param name="type">The symbology to inspect.</param>
    /// <returns><c>true</c> when <see cref="ShowChecksum"/> can add a checksum.</returns>
    public static bool HasChecksum(BarcodeType type) => BarcodeEncoder.HasChecksum(type);

    /// <summary>Returns the exact SVG markup rendered by the component.</summary>
    /// <returns>The complete <c>&lt;svg&gt;…&lt;/svg&gt;</c> string.</returns>
    public string ToSvg()
    {
        var (geometry, error) = Encode();

        var bars = geometry.Bars;
        var matrix = geometry.Matrix;
        var checksum = geometry.Checksum;
        var isMatrix = geometry.IsMatrix;

        // A 2D symbol is a square module grid without a text line; ShowValue/ShowChecksum only
        // apply to the 1D renderer.
        var valueVisible = !isMatrix && ShowValue && !string.IsNullOrEmpty(Value);
        var checksumVisible = !isMatrix && ShowValue && ShowChecksum && HasChecksum(Type) && !string.IsNullOrEmpty(checksum);

        var textHeight = valueVisible || checksumVisible ? Math.Max(0, FontSize) : 0;
        var textMargin = valueVisible || checksumVisible ? Math.Max(0, TextMarginTop) : 0;
        var barsHeight = error is null ? geometry.Height : 0;
        var svgHeight = error is not null
            ? Math.Max(80, textHeight + (2 * Math.Max(0, TextMarginTop)))
            : barsHeight + (valueVisible || checksumVisible ? textMargin + textHeight : 0);

        if (svgHeight <= 0)
        {
            svgHeight = 1;
        }

        var svgWidth = error is not null ? ErrorViewBoxWidth : Format(geometry.Width);
        var width = string.IsNullOrWhiteSpace(Width) ? "100%" : Width;
        var height = !string.IsNullOrWhiteSpace(Height)
            ? Height
            : isMatrix ? width : "80px";
        var foreground = string.IsNullOrWhiteSpace(Foreground) ? "#000" : Foreground;
        var background = string.IsNullOrWhiteSpace(Background) ? "#FFF" : Background;

        var sb = new StringBuilder(256 + (bars.Count * 72));
        sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\"")
          .Append(" data-slot=\"barcode\"")
          .Append(" role=\"img\"")
          .Append(" aria-label=\"").Append(Escape(EffectiveAriaLabel)).Append('"')
          .Append(" viewBox=\"0 0 ").Append(svgWidth).Append(' ').Append(Format(svgHeight)).Append('"')
          .Append(" width=\"").Append(Escape(width)).Append('"')
          .Append(" height=\"").Append(Escape(height!)).Append('"')
          .Append(" shape-rendering=\"crispEdges\"");

        if (!string.IsNullOrWhiteSpace(Classes))
        {
            sb.Append(" class=\"").Append(Escape(Classes)).Append('"');
        }

        if (!string.IsNullOrWhiteSpace(Style))
        {
            sb.Append(" style=\"").Append(Escape(Style)).Append('"');
        }

        AppendAdditionalAttributes(sb);
        sb.Append('>');

        sb.Append("<rect x=\"0\" y=\"0\" width=\"").Append(svgWidth).Append('"')
          .Append(" height=\"").Append(Format(svgHeight)).Append('"')
          .Append(" fill=\"").Append(Escape(background)).Append("\"></rect>");

        if (error is not null)
        {
            sb.Append("<text data-slot=\"barcode-error\" x=\"50%\" y=\"50%\" text-anchor=\"middle\" fill=\"")
              .Append(Escape(foreground)).Append('"');

            AppendFontSize(sb, textHeight > 0 ? textHeight : 12);
            AppendValueStyle(sb);
            sb.Append('>').Append(Escape(error)).Append("</text>");
        }
        else if (matrix is not null)
        {
            AppendMatrixPath(sb, matrix, foreground);
        }
        else if (bars.Count > 0)
        {
            foreach (var bar in bars)
            {
                sb.Append("<rect x=\"").Append(Format(bar.X)).Append('"')
                  .Append(" y=\"").Append(Format(bar.Y)).Append('"')
                  .Append(" width=\"").Append(Format(bar.Width)).Append('"')
                  .Append(" height=\"").Append(Format(bar.Height)).Append('"')
                  .Append(" fill=\"").Append(Escape(foreground)).Append("\"></rect>");
            }

            if (valueVisible || checksumVisible)
            {
                var text = valueVisible
                    ? checksumVisible ? $"{Value} {checksum}" : Value
                    : checksum ?? string.Empty;

                sb.Append("<text x=\"50%\" y=\"").Append(Format(barsHeight + textMargin + textHeight))
                  .Append("\" text-anchor=\"middle\" fill=\"").Append(Escape(foreground)).Append('"');

                AppendFontSize(sb, textHeight);
                AppendValueStyle(sb);
                sb.Append('>').Append(Escape(text)).Append("</text>");
            }
        }

        sb.Append("</svg>");
        return sb.ToString();
    }

    private static void AppendMatrixPath(StringBuilder sb, BarcodeMatrix matrix, string foreground)
    {
        // Horizontal run-length encoding: every run becomes one closed one-module-high subpath.
        sb.Append("<path d=\"");
        for (var y = 0; y < matrix.Size; y++)
        {
            for (var x = 0; x < matrix.Size;)
            {
                if (!matrix.Modules[y, x])
                {
                    x++;
                    continue;
                }

                var start = x;
                while (x < matrix.Size && matrix.Modules[y, x])
                {
                    x++;
                }

                sb.Append('M').Append(start.ToString(CultureInfo.InvariantCulture))
                  .Append(' ').Append(y.ToString(CultureInfo.InvariantCulture))
                  .Append('h').Append((x - start).ToString(CultureInfo.InvariantCulture))
                  .Append("v1h-").Append((x - start).ToString(CultureInfo.InvariantCulture))
                  .Append('z');
            }
        }

        sb.Append("\" fill=\"").Append(Escape(foreground))
          .Append("\" shape-rendering=\"crispEdges\"></path>");
    }

    private string EffectiveAriaLabel => string.IsNullOrWhiteSpace(AriaLabel)
        ? ShadcnLocalizer.Format("Barcode {0}", Value)
        : AriaLabel;

    private string? Classes => MergeClass("cn-barcode block h-auto max-w-full");

    private (BarcodeGeometry Geometry, string? Error) Encode()
    {
        if (string.IsNullOrEmpty(Value))
        {
            return (new BarcodeGeometry(Array.Empty<BarcodeRect>(), 1, Math.Max(0, BarHeight), null), null);
        }

        try
        {
            return (BarcodeEncoder.Encode(
                Type,
                Value,
                Math.Max(0, BarHeight),
                QuietZoneModules,
                ErrorCorrection,
                QrVersion), null);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or FormatException)
        {
            // Radzen swallows encoder failures the same way: the page keeps rendering and the error
            // is visible inside the SVG instead of surfacing as an unhandled render exception.
            return (new BarcodeGeometry(Array.Empty<BarcodeRect>(), 1, Math.Max(0, BarHeight), null), exception.Message);
        }
    }

    private string? AdditionalAttributesSignature()
    {
        if (AdditionalAttributes is not { Count: > 0 } attributes)
        {
            _additionalSource = null;
            _additionalSignature = null;
            return null;
        }

        if (ReferenceEquals(_additionalSource, attributes) && _additionalSignature is not null)
        {
            return _additionalSignature;
        }

        var builder = new StringBuilder(64);
        foreach (var (key, value) in attributes)
        {
            if (value is null || value is Delegate || IsReservedAttribute(key))
            {
                continue;
            }

            builder.Append(key).Append('=')
                .Append(value is IFormattable formattable
                    ? formattable.ToString(null, CultureInfo.InvariantCulture)
                    : value.ToString() ?? string.Empty)
                .Append('\n');
        }

        _additionalSource = attributes;
        _additionalSignature = builder.ToString();
        return _additionalSignature;
    }

    private void AppendAdditionalAttributes(StringBuilder sb)
    {
        if (AdditionalAttributes is null)
        {
            return;
        }

        foreach (var (key, value) in AdditionalAttributes)
        {
            if (value is null || value is Delegate || IsReservedAttribute(key))
            {
                continue;
            }

            var text = value switch
            {
                bool boolean => boolean ? "true" : "false",
                IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
                _ => value.ToString() ?? string.Empty,
            };

            sb.Append(' ').Append(key).Append("=\"").Append(Escape(text)).Append('"');
        }
    }

    private static bool IsReservedAttribute(string key) => key is
        "class" or "style" or "data-slot" or "role" or "aria-label" or
        "viewBox" or "viewbox" or "width" or "height" or "shape-rendering" or "xmlns";

    private void AppendFontSize(StringBuilder sb, double fontSize)
    {
        if (fontSize > 0)
        {
            sb.Append(" font-size=\"").Append(Format(fontSize)).Append('"');
        }
    }

    private void AppendValueStyle(StringBuilder sb)
    {
        if (!string.IsNullOrWhiteSpace(ValueStyle))
        {
            sb.Append(" style=\"").Append(Escape(ValueStyle)).Append('"');
        }
    }

    private static string Format(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string Escape(string value) => WebUtility.HtmlEncode(value);

    private readonly record struct RenderKey(
        string? Value,
        BarcodeType Type,
        string? Width,
        string? Height,
        string? Foreground,
        string? Background,
        int QuietZoneModules,
        double BarHeight,
        QrErrorCorrection ErrorCorrection,
        int QrVersion,
        bool ShowValue,
        bool ShowChecksum,
        double FontSize,
        string? ValueStyle,
        double TextMarginTop,
        string? AriaLabel,
        string? Class,
        string? Style,
        string Culture,
        string? AdditionalSignature);
}
