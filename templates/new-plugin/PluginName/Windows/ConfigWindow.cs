using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using PluginName.UI;

namespace PluginName.Windows;

public sealed class ConfigWindow : KitWindow, IDisposable
{
    private readonly Plugin plugin;

    public ConfigWindow(Plugin plugin)
        : base("Plugin Name Settings###PluginNameConfig", 20f)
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
    /// Configuration mutates in place and saves once at the end of the frame, so a slider
    /// drag does not write the config file sixty times a second.
    /// </summary>
    protected override void DrawBody()
    {
        PaintPane();

        var config = plugin.Configuration;
        var changed = false;

        if (Kit.BeginSection("Audio", "Applies to alert sounds only."))
        {
            Kit.BeginRow("Volume");
            ImGui.SetNextItemWidth(170f * Kit.Scale);

            // Percent on screen, fraction on disk: ImGui prints the value it is handed, so a 0..1
            // slider formatted "%.0f%%" can only read 0% or 1% (N5 keeps the field as it is).
            var volumePercent = config.Volume * 100f;
            if (Kit.Slider(ref volumePercent, 0f, 100f, "##volume", 1f, "%.0f%%"))
            {
                config.Volume = volumePercent / 100f;
                changed = true;
            }

            Kit.EndRow();

            Kit.BeginRow("Minimum gap", "Milliseconds between alerts.");
            ImGui.SetNextItemWidth(170f * Kit.Scale);
            var gap = config.MinimumGapMs;
            if (Kit.Slider(ref gap, 0, 10_000, "##gap", 50, "%d ms"))
            {
                config.MinimumGapMs = gap;
                changed = true;
            }

            Kit.EndRow();
        }

        Kit.EndSection();

        if (Kit.BeginSection("Behaviour"))
        {
            Kit.BeginRow("Enabled", "Turning this off silences every trigger.");
            var enabled = config.Enabled;
            if (Kit.Toggle(ref enabled, "##enabled"))
            {
                config.Enabled = enabled;
                changed = true;
            }

            Kit.EndRow();
        }

        Kit.EndSection();

        if (changed)
        {
            config.Save();
        }

        FlushToasts();
    }
}
