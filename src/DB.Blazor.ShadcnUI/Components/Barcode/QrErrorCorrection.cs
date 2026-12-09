namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The Reed–Solomon error correction level of a QR Code (<see cref="BarcodeType.QrCode"/>).
/// </summary>
/// <remarks>
/// Higher levels add more redundant codewords, which makes the symbol more resilient to damage but
/// reduces the number of payload characters a given QR version can hold.
/// </remarks>
public enum QrErrorCorrection
{
    /// <summary>Low: recovers about 7% of the codewords.</summary>
    L,

    /// <summary>Medium: recovers about 15% of the codewords.</summary>
    M,

    /// <summary>Quartile: recovers about 25% of the codewords. This is the component default.</summary>
    Q,

    /// <summary>High: recovers about 30% of the codewords.</summary>
    H,
}
