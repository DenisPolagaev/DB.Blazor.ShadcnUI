namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A square 2D barcode module matrix. The matrix already includes the quiet zone, so
/// <see cref="Size"/> is also the SVG view-box width and height in module units.
/// </summary>
internal sealed class BarcodeMatrix
{
    /// <summary>Creates a matrix from a row-major <c>[row, column]</c> module grid.</summary>
    /// <param name="modules">The dark/light modules, including any quiet zone.</param>
    public BarcodeMatrix(bool[,] modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        Modules = modules;
        Size = modules.GetLength(0);
    }

    /// <summary>The row-major <c>[row, column]</c> module grid; <c>true</c> is a dark module.</summary>
    public bool[,] Modules { get; }

    /// <summary>The number of modules per side, including the quiet zone.</summary>
    public int Size { get; }
}
