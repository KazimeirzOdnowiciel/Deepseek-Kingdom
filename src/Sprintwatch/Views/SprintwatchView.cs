using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Sprintwatch.Services;
using Sprintwatch.UI;

namespace Sprintwatch.Views;

/// <summary>
/// Draws the main window's body from a <see cref="SessionReadout"/> and nothing else.
/// </summary>
/// <remarks>
/// <para>
/// No Dalamud service is touched here, no configuration, and no wall clock: the window formats the
/// session into a readout first, and the headless preview draws this same view with fixed sample
/// data (CONTRIBUTING T6, T7). Time is never read here; every duration arrives already formatted.
/// </para>
/// <para>
/// The body sits in a <c>Kit.BeginCard()</c> panel rather than straight on the window, which is what
/// makes it readable both over the game and over the preview's backdrop stand-in. Colour is never
/// painted by hand: every widget takes its ink from <see cref="KitTheme"/> (N9).
/// </para>
/// </remarks>
internal static class SprintwatchView
{
    private const int TwentyFourHourIndex = 0;
    private const int TwelveHourIndex = 1;

    /// <summary>
    /// Labels for <c>Kit.Segmented</c>: index 0 is the 24-hour clock. A static array, because the
    /// widget re-reads the labels every frame and the draw path must not allocate.
    /// </summary>
    private static readonly string[] HourFormats = { "24-hour", "12-hour" };

    /// <summary>
    /// Draws the whole body. <paramref name="readout"/> is the frame's state and
    /// <paramref name="commands"/> is the only way anything here can affect the plugin.
    /// </summary>
    internal static void Draw(in SessionReadout readout, in ViewCommands commands)
    {
        if (Kit.BeginCard())
        {
            Kit.Heading("Sprint Watch");

            DrawSession(readout);
            DrawControls(readout, commands);
            DrawLaps(readout, commands);
        }

        Kit.EndCard();
    }

    private static void DrawSession(in SessionReadout readout)
    {
        if (Kit.BeginSection("Session"))
        {
            Kit.BeginRow("Elapsed");
            Kit.Text(readout.ElapsedText, TextRole.LargeTitle);
            Kit.EndRow();

            Kit.BeginRow("Lap total", "The cumulative time at the last lap.");
            Kit.Text(readout.TotalText, TextRole.Title2);
            Kit.EndRow();
        }

        Kit.EndSection();
    }

    private static void DrawControls(in SessionReadout readout, in ViewCommands commands)
    {
        if (Kit.BeginSection("Controls"))
        {
            DrawAction(commands.Start, readout.CanStart, "Start", ButtonStyle.Prominent);
            ImGui.SameLine();

            DrawAction(commands.Stop, readout.CanStop, "Stop", ButtonStyle.Default);
            ImGui.SameLine();

            DrawAction(commands.Lap, readout.CanLap, "Lap", ButtonStyle.Tinted);
            ImGui.SameLine();

            DrawAction(commands.Reset, readout.CanReset, "Reset", ButtonStyle.Destructive);
        }

        Kit.EndSection();
    }

    private static void DrawAction(Action action, bool enabled, string label, ButtonStyle style)
    {
        ImGui.BeginDisabled(!enabled);

        if (Kit.Button(label, style))
        {
            action();
        }

        ImGui.EndDisabled();
    }

    private static void DrawLaps(in SessionReadout readout, in ViewCommands commands)
    {
        if (Kit.BeginSection("Laps", "The oldest lap drops off once the table is full."))
        {
            Kit.BeginRow("Show laps", "Hiding the table keeps the session and its laps.");

            var showLaps = readout.ShowLaps;

            if (Kit.Toggle(ref showLaps, "##showLaps"))
            {
                commands.SetShowLaps(showLaps);
            }

            Kit.EndRow();

            if (readout.ShowLaps)
            {
                DrawLapBody(readout, commands);
            }
        }

        Kit.EndSection();
    }

    /// <summary>
    /// The 24-hour/12-hour selector for the table's clock column.
    /// </summary>
    /// <remarks>
    /// The readout does not carry the current <see cref="HourFormat"/> - the Services contract is
    /// fixed and only the formatted lap clocks depend on it - so the selected segment is inferred
    /// from those clocks: a lap clock that ends in <c>AM</c> or <c>PM</c> is the 12-hour form.
    /// Drawn only when the table has a row, so the inference is exact and the control never shows a
    /// state the lap times contradict.
    /// </remarks>
    private static void DrawLapClock(in SessionReadout readout, in ViewCommands commands)
    {
        Kit.BeginRow("Lap clock", "How the time of day reads in the table.");

        var format = ClockFormatIndex(readout);

        if (Kit.Segmented(ref format, HourFormats))
        {
            commands.SetHourFormat(format == TwelveHourIndex ? HourFormat.TwelveHour : HourFormat.TwentyFourHour);
        }

        Kit.EndRow();
    }

    private static void DrawLapBody(in SessionReadout readout, in ViewCommands commands)
    {
        if (readout.Laps.Count == 0)
        {
            Kit.Text("No laps recorded yet.", TextRole.Footnote);
            return;
        }

        DrawLapClock(readout, commands);
        DrawLapTable(readout);
    }

    private static void DrawLapTable(in SessionReadout readout)
    {
        if (!Kit.BeginTable("##laps", 4, KitTableFlags.Zebra | KitTableFlags.Borderless, Vector2.Zero))
        {
            return;
        }

        Kit.TableColumn("Lap", 64f, false);
        Kit.TableColumn("Split", 1f, true, false, true);
        Kit.TableColumn("Total", 1f, true, false, true);
        Kit.TableColumn("Clock", 1f, true, false, true);
        Kit.TableHeaders();

        foreach (var lap in readout.Laps)
        {
            // A lap's number is the readout's stable identity for it, so a row keeps its id while
            // later laps are appended or the oldest is dropped and the survivors renumbered.
            Kit.TableRow(lap.Number);

            Kit.TableCell();
            Kit.TableText(lap.NumberText, TextRole.Body);

            Kit.TableCell();
            Kit.TableText(lap.SplitText, TextRole.Mono);

            Kit.TableCell();
            Kit.TableText(lap.TotalText, TextRole.Mono);

            Kit.TableCell();
            Kit.TableText(lap.ClockText, TextRole.Mono);
        }

        Kit.EndTable();
    }

    private static int ClockFormatIndex(in SessionReadout readout)
    {
        foreach (var lap in readout.Laps)
        {
            if (lap.ClockText.EndsWith("AM", StringComparison.Ordinal)
                || lap.ClockText.EndsWith("PM", StringComparison.Ordinal))
            {
                return TwelveHourIndex;
            }
        }

        return TwentyFourHourIndex;
    }
}
