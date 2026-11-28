using Robust.Client.ResourceManagement;

namespace Content.Client._Polonium.UserInterface.PixelUi;

/// <summary>
/// Jersey, the font of device screens and of the names on keys. It exists in two drawings, and each is used
/// only at the interface scales where its own pixels land on whole screen pixels.
/// </summary>
public sealed class PixelJersey
{
    private const int CoarseLine = 20;
    private const int FineLine = 27;

    private readonly PixelFont _fine;

    /// <summary>
    /// The coarser drawing by itself, for a caption on a device body that is as large as the body's own art pixels.
    /// </summary>
    public readonly PixelFont Coarse;

    public PixelJersey(IResourceCache cache)
    {
        Coarse = PixelFont.Jersey10(cache);
        _fine = PixelFont.Jersey15(cache);
    }

    /// <summary>
    /// The drawing for running text, half an art pixel per font pixel wherever the scale allows it.
    /// </summary>
    /// <param name="scale">Screen pixels per art pixel.</param>
    public PixelFace Face(int scale)
    {
        if (scale % 2 != 0 && scale % 3 == 0)
            return new PixelFace(_fine, scale / 3, FineLine);

        return new PixelFace(Coarse, Math.Max(1, scale / 2), CoarseLine);
    }

    /// <summary>
    /// The drawing for a large readout, one art pixel per font pixel.
    /// </summary>
    /// <param name="scale">Screen pixels per art pixel.</param>
    public PixelFace Large(int scale)
    {
        return new PixelFace(Coarse, scale, CoarseLine);
    }
}
