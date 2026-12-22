using System.Text;
using Content.Shared.Forensics.Components;

namespace Content.Shared._Polonium.Forensics;

/// <summary>
/// The parts of the forensic report shared by the scanner's window and its printout.
/// </summary>
public static class ForensicReport
{
    /// <summary>
    /// The trace with its age, if the scanner could tell it.
    /// </summary>
    public static string WithAge(ForensicScannerComponent scanner, string trace)
    {
        return scanner.TraceAges.TryGetValue(trace, out var age)
            ? Loc.GetString("forensic-report-trace-with-age", ("trace", trace), ("age", age))
            : trace;
    }

    public static void AppendExtraSections(ForensicScannerComponent scanner, StringBuilder text)
    {
        foreach (var section in scanner.ExtraSections)
        {
            text.AppendLine();
            text.AppendLine(section);
        }
    }

    /// <summary>
    /// Adds a section with a heading, unless there is nothing to put in it.
    /// </summary>
    public static void AddSection(List<string> sections, LocId heading, List<string> lines)
    {
        if (lines.Count > 0)
            sections.Add($"{Loc.GetString(heading)}\n{string.Join('\n', lines)}");
    }
}
