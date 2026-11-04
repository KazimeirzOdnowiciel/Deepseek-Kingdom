using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using TerritoryCard.UI;

namespace TerritoryCard.Windows;

public sealed class ConfigWindow : KitWindow, IDisposable
{
    /// <summary>
    /// Labels for <c>Kit.Segmented</c>. A static array, never a collection expression in the draw
    /// path: the widget keeps its selection by index and the labels are read every frame.
    /// </summary>
    private static readonly string[] ClockStyles = { "12-hour", "24-hour" };

    private readonly Plugin plugin;


    public ConfigWindow(Plugin plugin)
        : base("Territory Card Settings###TerritoryCardConfig", 20f)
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
    /// Configuration mutates in place and saves once at the end of the frame, so dragging a
    /// slider does not write the config file sixty times a second.
    /// </summary>
    protected override void DrawBody()
    {
        PaintPane();

        var config = plugin.Configuration;
        var changed = false;

        if (Kit.BeginSection("Clock", "The clock is redrawn at most this often; the ET minute changes every ~2.9 s."))
        {
            Kit.BeginRow("Format");

            var style = config.Use24HourClock ? 1 : 0;

            if (Kit.Segmented(ref style, ClockStyles))
            {
                config.Use24HourClock = style == 1;
                changed = true;
            }

            Kit.EndRow();

            Kit.BeginRow("Refresh interval");
            ImGui.SetNextItemWidth(170f * Kit.Scale);

            var interval = config.RefreshIntervalMs;

            if (Kit.Slider(ref interval, 250, 5000, "##refreshInterval", 250, "%d ms"))
            {
                config.RefreshIntervalMs = interval;
                changed = true;
            }

            Kit.EndRow();
        }

        Kit.EndSection();

        if (Kit.BeginSection("Window", "Waits for a cutscene to end before opening."))
        {
            Kit.BeginRow("Open on login");

            var openOnLogin = config.OpenOnLogin;

            if (Kit.Toggle(ref openOnLogin, "##openOnLogin"))
            {
                config.OpenOnLogin = openOnLogin;
                changed = true;
            }

            Kit.EndRow();
        }

        Kit.EndSection();

        if (changed || Kit.Committed)
        {
            config.Save();
        }
    }
}
