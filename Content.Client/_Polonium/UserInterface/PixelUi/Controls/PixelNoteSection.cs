namespace Content.Client._Polonium.UserInterface.PixelUi.Controls;

/// <param name="Key">The thing the row stands for. A row with an invalid key cannot be pointed at or clicked.</param>
/// <param name="Swatch">Colour of a small sample drawn before the text.</param>
public readonly record struct PixelNoteRow(EntityUid Key, string Text, Color? Swatch = null);

/// <summary>
/// One list on a <see cref="PixelNote"/>: a heading with a tally on the right, a rule under it and the rows.
/// </summary>
public sealed class PixelNoteSection
{
    internal readonly List<PixelNote.Line> Lines = new();
    internal int Scroll;
    internal string HeadingShown = string.Empty;
    internal string? FittedHeading;
    internal string? FittedTally;

    /// <summary>
    /// Top of the heading line on the paper, in art pixels.
    /// </summary>
    public int Top;

    public int MaxRows = 10;
    public string Heading = string.Empty;

    /// <summary>
    /// Text at the right end of the heading line, such as "3/6".
    /// </summary>
    public string Tally = string.Empty;

    /// <summary>
    /// Written in place of the rows when there are none.
    /// </summary>
    public string Empty = string.Empty;

    /// <summary>
    /// How far below the first row the <see cref="Empty"/> text stands, in art pixels.
    /// </summary>
    public int EmptyDrop;

    /// <summary>
    /// Writes the heading in the faded ink, for a section that has nothing to list.
    /// </summary>
    public bool Dimmed;

    /// <summary>
    /// Written in the last row when more rows follow below. Leaving it empty cuts a long list off without scrolling.
    /// </summary>
    public string More = string.Empty;

    /// <summary>
    /// Written in the last row when a long list has been scrolled to its end.
    /// </summary>
    public string End = string.Empty;

    internal bool Scrolls => More.Length > 0 && Lines.Count > MaxRows;
    internal int Shown => Scrolls ? MaxRows - 1 : Math.Min(Lines.Count, MaxRows);
}
