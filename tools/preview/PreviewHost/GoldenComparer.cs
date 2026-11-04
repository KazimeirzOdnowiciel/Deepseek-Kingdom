using System;
using System.IO;

namespace PreviewHost;

/// <summary>
/// Compares a rendered PNG with its golden, byte for byte.
/// </summary>
/// <remarks>
/// Byte equality, not a pixel tolerance: the renderer is deterministic by construction — fixed frame
/// count, no clock, no cursor, a default font and a hand-written PNG encoder — so any difference at
/// all means something about the UI or the toolchain changed, and that is exactly what the gate is
/// there to surface. A tolerance would hide the first pixel a restyle moved and pass the second.
/// </remarks>
internal static class GoldenComparer
{
    /// <summary>Compares the file at <paramref name="renderedPath"/> with <paramref name="goldenPath"/>.</summary>
    /// <param name="renderedPath">The PNG this run wrote.</param>
    /// <param name="goldenPath">The committed golden.</param>
    /// <returns>Whether they are identical, and a one-line summary to print.</returns>
    internal static GoldenComparison Compare(string renderedPath, string goldenPath)
    {
        var rendered = File.ReadAllBytes(renderedPath);

        if (!File.Exists(goldenPath))
        {
            return new GoldenComparison(false, $"MISSING  {goldenPath} (rendered {rendered.Length} bytes; re-render the goldens with --update)");
        }

        var golden = File.ReadAllBytes(goldenPath);

        if (rendered.AsSpan().SequenceEqual(golden))
        {
            return new GoldenComparison(true, $"MATCH    {goldenPath} ({golden.Length} bytes)");
        }

        var shared = Math.Min(rendered.Length, golden.Length);
        var offset = 0;

        while (offset < shared && rendered[offset] == golden[offset])
        {
            offset++;
        }

        // Equal up to the shorter file's length means one is a prefix of the other; the first
        // difference is then the first byte only one of them has.
        return new GoldenComparison(
            false,
            $"MISMATCH {goldenPath}: golden {golden.Length} bytes, rendered {rendered.Length} bytes, first difference at byte {offset}"
                + (offset == shared ? " (one file ends there)" : string.Empty));
    }

    /// <summary>The outcome of one comparison.</summary>
    internal readonly struct GoldenComparison
    {
        internal GoldenComparison(bool matches, string summary)
        {
            Matches = matches;
            Summary = summary;
        }

        /// <summary>True when the two files are identical.</summary>
        internal bool Matches { get; }

        /// <summary>One line naming the files and, on a mismatch, where they part.</summary>
        internal string Summary { get; }
    }
}
