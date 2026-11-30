using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A 1D barcode rendered as SVG with the shadcn/ui markup contract. The component is a Razor port
/// of Radzen's <c>RadzenBarcode</c> with the same parameters and symbologies, but its output is a
/// single, deterministic SVG string exposed through <see cref="ToSvg"/>.
/// </summary>
/// <remarks>
/// <para>
/// Encoding happens entirely in C#; no JavaScript, canvas or third-party library is involved. An
/// invalid value never throws from the component: the SVG renders an inline error message instead.
/// </para>
/// <para>
/// The encoder is ported from Radzen.Blazor (MIT); see <see cref="BarcodeEncoder"/> for the
/// attribution header.
/// </para>
/// </remarks>
public partial class Barcode : ShadcnComponent
{
    private const string ErrorViewBoxWidth = "320";

    /// <summary>The value to encode.</summary>
    [Parameter]
    public string Value { get; set; } = string.Empty;

    /// <summary>The symbology, <see cref="BarcodeType.Code128"/> by default.</summary>
    [Parameter]
    public BarcodeType Type { get; set; } = BarcodeType.Code128;

    /// <summary>The rendered SVG width; accepts CSS units (<c>100%</c> by default).</summary>
    [Parameter]
    public string Width { get; set; } = "100%";

    /// <summary>The rendered SVG height; accepts CSS units (<c>80px</c> by default).</summary>
    [Parameter]
    public string Height { get; set; } = "80px";

    /// <summary>The bar colour, <c>#000</c> by default.</summary>
    [Parameter]
    public string Foreground { get; set; } = "#000";

    /// <summary>The background colour, <c>#FFF</c> by default.</summary>
    [Parameter]
    public string Background { get; set; } = "#FFF";

    /// <summary>The quiet zone in modules on both sides, 10 by default.</summary>
    [Parameter]
    public int QuietZoneModules { get; set; } = 10;

    /// <summary>The bar height in view-box units, 50 by default.</summary>
    [Parameter]
    public double BarHeight { get; set; } = 50;

    /// <summary>Renders the encoded value under the bars.</summary>
    [Parameter]
    public bool ShowValue { get; set; } = true;

    /// <summary>Renders the symbology checksum next to the value when <see cref="HasChecksum"/> is true.</summary>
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
        var (bars, viewBoxWidth, viewBoxHeight, checksum, error) = Encode();

        var valueVisible = ShowValue && !string.IsNullOrEmpty(Value);
        var checksumVisible = ShowValue && ShowChecksum && HasChecksum(Type) && !string.IsNullOrEmpty(checksum);

        var textHeight = valueVisible || checksumVisible ? Math.Max(0, FontSize) : 0;
        var textMargin = valueVisible || checksumVisible ? Math.Max(0, TextMarginTop) : 0;
        var barsHeight = error is null ? viewBoxHeight : 0;
        var svgHeight = error is not null
            ? Math.Max(80, textHeight + (2 * Math.Max(0, TextMarginTop)))
            : barsHeight + (valueVisible || checksumVisible ? textMargin + textHeight : 0);

        if (svgHeight <= 0)
        {
            svgHeight = 1;
        }

        var svgWidth = error is not null ? ErrorViewBoxWidth : Format(viewBoxWidth);
        var width = string.IsNullOrWhiteSpace(Width) ? "100%" : Width;
        var height = string.IsNullOrWhiteSpace(Height) ? "80px" : Height;
        var foreground = string.IsNullOrWhiteSpace(Foreground) ? "#000" : Foreground;
        var background = string.IsNullOrWhiteSpace(Background) ? "#FFF" : Background;

        var sb = new StringBuilder(256 + (bars.Count * 72));
        sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\"")
          .Append(" data-slot=\"barcode\"")
          .Append(" role=\"img\"")
          .Append(" aria-label=\"").Append(Escape(EffectiveAriaLabel)).Append('"')
          .Append(" viewBox=\"0 0 ").Append(svgWidth).Append(' ').Append(Format(svgHeight)).Append('"')
          .Append(" width=\"").Append(Escape(width)).Append('"')
          .Append(" height=\"").Append(Escape(height)).Append('"')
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

    private string EffectiveAriaLabel => string.IsNullOrWhiteSpace(AriaLabel)
        ? ShadcnLocalizer.Format("Barcode {0}", Value)
        : AriaLabel;

    private string? Classes => MergeClass("cn-barcode block h-auto max-w-full");

    private (IReadOnlyList<BarcodeRect> Bars, double Width, double Height, string? Checksum, string? Error) Encode()
    {
        if (string.IsNullOrEmpty(Value))
        {
            return (Array.Empty<BarcodeRect>(), 1, Math.Max(0, BarHeight), null, null);
        }

        try
        {
            var geometry = BarcodeEncoder.Encode(Type, Value, Math.Max(0, BarHeight), QuietZoneModules);
            return (geometry.Bars, geometry.Width, geometry.Height, geometry.Checksum, null);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or FormatException)
        {
            // Radzen swallows encoder failures the same way: the page keeps rendering and the error
            // is visible inside the SVG instead of surfacing as an unhandled render exception.
            return (Array.Empty<BarcodeRect>(), 1, Math.Max(0, BarHeight), null, exception.Message);
        }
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
}
