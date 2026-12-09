namespace DB.Blazor.ShadcnUI.Components;

/// <summary>The symbologies the <see cref="Barcode"/> component can encode.</summary>
/// <remarks>
/// The 1D set mirrors Radzen's <c>RadzenBarcodeType</c> one for one; the encoder itself is a port of
/// Radzen's MIT-licensed implementation (see <see cref="BarcodeEncoder"/>). <see cref="QrCode"/> is
/// the additive 2D mode implemented by the built-in QR encoder.
/// </remarks>
public enum BarcodeType
{
    /// <summary>Code 128 subset B. Encodes ASCII text and is widely supported.</summary>
    Code128,

    /// <summary>Code 39. Supports uppercase letters, digits and a limited set of symbols.</summary>
    Code39,

    /// <summary>EAN-13 (GTIN-13).</summary>
    Ean13,

    /// <summary>EAN-8 (GTIN-8).</summary>
    Ean8,

    /// <summary>UPC-A.</summary>
    UpcA,

    /// <summary>ITF (Interleaved 2 of 5).</summary>
    Itf,

    /// <summary>POSTNET (USPS). Uses short and long bars.</summary>
    Postnet,

    /// <summary>RM4SCC (Royal Mail 4-state customer code).</summary>
    Rm4scc,

    /// <summary>Codabar.</summary>
    Codabar,

    /// <summary>Pharmacode (one-track).</summary>
    Pharmacode,

    /// <summary>ISBN, encoded as EAN-13 with a 978/979 prefix.</summary>
    Isbn,

    /// <summary>ISSN, encoded as EAN-13 with a 977 prefix.</summary>
    Issn,

    /// <summary>MSI (Modified Plessey), a numeric inventory barcode.</summary>
    Msi,

    /// <summary>Telepen.</summary>
    Telepen,

    /// <summary>
    /// QR Code (2D). The version is selected automatically unless <see cref="Barcode.QrVersion"/> is
    /// set; <see cref="Barcode.ErrorCorrection"/> controls the Reed–Solomon level.
    /// </summary>
    QrCode,
}
