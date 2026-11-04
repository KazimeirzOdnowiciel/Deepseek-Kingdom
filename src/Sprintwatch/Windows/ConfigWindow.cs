using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Sprintwatch.UI;

namespace Sprintwatch.Windows;

public sealed class ConfigWindow : KitWindow, IDisposable
{
    /// <summary>
    /// Labels for <c>Kit.Segmented</c>, in index order: 0 is 12-hour, 1 is 24-hour. A static array,
    /// never a collection expression in the draw path, because the widget re-reads it every frame.
    /// </summary>
    private static readonly string[] ClockFormats = { "12-hour", "24-hour" };

    private readonly Plugin plugin;

    public ConfigWindow(Plugin plugin)
        : base(
            "Sprint Watch Settings###SprintwatchConfig",
            20f,
            ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNavFocus)
    {
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(340, 200),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };

        this.plugin = plugin;
    }

    public void Dispose()
    {
    }




    /// <summary>
    /// Configuration mutates in place and saves once at the end of the frame, so a toggle does not
    /// write the config file more than once.
    /// </summary>
    protected override void DrawBody()
    {
        PaintPane();

        var config = plugin.Configuration;
        var changed = false;

        if (Kit.BeginSection("Laps", "Hiding the table keeps the timer compact in a duty."))
        {
            Kit.BeginRow("Show laps");

            var showLaps = config.ShowLaps;

            if (Kit.Toggle(ref showLaps, "##showLaps"))
            {
                config.ShowLaps = showLaps;
                changed = true;
            }

            Kit.EndRow();
        }

        Kit.EndSection();

        if (Kit.BeginSection("Clock", "Lap stamps use the local wall clock."))
        {
            Kit.BeginRow("Hour format");

            var style = config.Use24HourClock ? 1 : 0;

            if (Kit.Segmented(ref style, ClockFormats))
            {
                config.Use24HourClock = style == 1;
                changed = true;
            }

            Kit.EndRow();
        }

        Kit.EndSection();

        if (changed)
        {
            config.Save();
        }
    }
}
