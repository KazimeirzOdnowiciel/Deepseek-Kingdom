using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PreviewHost;

/// <summary>
/// The numbers a person checks when a golden moved: how big it is, how much of it is ink, and a
/// coarse picture of where that ink sits.
/// </summary>
/// <remarks>
/// This exists so a failure can be diagnosed without opening the PNG. A layout that collapsed shows
/// up as a non-background share near zero; text that stopped rendering shows up as a share that fell
/// with the layout otherwise intact; a misplaced window shows up as ink in the thumbnail's wrong
/// corner. None of it replaces looking at the image — it is the check you can run in a terminal.
/// </remarks>
internal static class ImageReport
{
    /// <summary>How wide the ASCII thumbnail is, in characters.</summary>
    private const int ThumbnailColumns = 40;

    /// <summary>Darkest to brightest; the last character is the brightest pixel.</summary>
    private const string Ramp = " .:-=+*#%@";

    /// <summary>Formats size, colour count, ink share and the thumbnail as printable lines.</summary>
    /// <remarks>
    /// "Background" is the single most common exact colour, not the backdrop the renderer cleared to:
    /// once a window covers the frame, the backdrop is a border of a few thousand pixels and calling
    /// everything else background would make the ink share meaningless. Counting the mode makes the
    /// number answer "how much of this image is not the flat area".
    /// </remarks>
    /// <param name="frame">The rendered frame.</param>
    /// <returns>The report, newline-terminated.</returns>
    internal static string Describe(RenderedFrame frame)
    {
        var pixels = frame.Pixels;
        var counts = new Dictionary<uint, int>(pixels.Length / 4);
        var total = frame.Width * frame.Height;

        for (var i = 0; i < pixels.Length; i += 4)
        {
            var colour =
                pixels[i] |
                ((uint)pixels[i + 1] << 8) |
                ((uint)pixels[i + 2] << 16) |
                ((uint)pixels[i + 3] << 24);

            counts.TryGetValue(colour, out var seen);
            counts[colour] = seen + 1;
        }

        var background = 0u;
        var backgroundCount = 0;

        foreach (var pair in counts)
        {
            if (pair.Value > backgroundCount)
            {
                background = pair.Key;
                backgroundCount = pair.Value;
            }
        }

        var ink = total == 0 ? 0d : (total - backgroundCount) / (double)total;

        var report = new StringBuilder();
        report.AppendLine(Invariant($"image: {frame.Width}x{frame.Height} ({total} pixels)"));
        report.AppendLine(Invariant($"distinct colours: {counts.Count}"));
        report.AppendLine(Invariant($"non-background pixels: {ink * 100d:0.0}% (background #{Hex(background)})"));
        report.AppendLine("thumbnail:");
        AppendThumbnail(report, frame);

        return report.ToString();
    }

    /// <summary>Formats a packed <c>ABGR</c> colour as <c>RRGGBB</c>, the order a reader expects.</summary>
    private static string Hex(uint colour)
        => Invariant($"{colour & 0xFF:X2}{(colour >> 8) & 0xFF:X2}{(colour >> 16) & 0xFF:X2}");

    /// <summary>
    /// Appends a luminance thumbnail sized to the frame's aspect ratio.
    /// </summary>
    /// <remarks>
    /// A character cell is about twice as tall as it is wide, so the row count is halved: without that
    /// a square image draws as a tall rectangle and a reader misjudges the layout.
    /// </remarks>
    private static void AppendThumbnail(StringBuilder report, RenderedFrame frame)
    {
        var columns = Math.Min(ThumbnailColumns, frame.Width);
        var rows = Math.Max(1, (int)MathF.Round(frame.Height / (float)frame.Width * columns / 2f));
        var pixels = frame.Pixels;

        for (var row = 0; row < rows; row++)
        {
            var top = row * frame.Height / rows;
            var bottom = Math.Max(top + 1, (row + 1) * frame.Height / rows);

            for (var column = 0; column < columns; column++)
            {
                var left = column * frame.Width / columns;
                var right = Math.Max(left + 1, (column + 1) * frame.Width / columns);
                var sum = 0f;
                var seen = 0;

                for (var y = top; y < bottom; y++)
                {
                    for (var x = left; x < right; x++)
                    {
                        var i = ((y * frame.Width) + x) * 4;

                        // Rec. 709 weights: the thumbnail should read as the image looks, and a plain
                        // average makes a saturated accent look as bright as white.
                        sum += (0.2126f * pixels[i]) + (0.7152f * pixels[i + 1]) + (0.0722f * pixels[i + 2]);
                        seen++;
                    }
                }

                var luminance = seen == 0 ? 0f : sum / seen / 255f;
                var index = Math.Clamp((int)MathF.Round(luminance * (Ramp.Length - 1)), 0, Ramp.Length - 1);
                report.Append(Ramp[index]);
            }

            report.AppendLine();
        }
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
