using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Sprintwatch.Services;
using Sprintwatch.UI;
using Sprintwatch.Views;

namespace Sprintwatch.Windows;

public sealed class MainWindow : KitWindow, IDisposable
{
    private readonly Plugin plugin;

    /// <summary>
    /// <c>NoFocusOnAppearing</c> and <c>NoNavFocus</c> keep the window from taking keyboard focus
    /// when it opens mid-duty. The <c>###</c> suffix is the stable ImGui id, so renaming the visible
    /// title never resets a user's window position (N6); the kit supplies <c>NoBackground</c>
    /// because it paints the pane itself.
    /// </summary>
    public MainWindow(Plugin plugin)
        : base(
            "Sprint Watch###SprintwatchMain",
            22f,
            ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNavFocus)
    {
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(420, 260),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };

        this.plugin = plugin;
        IsOpen = plugin.Configuration.MainWindowOpen;
    }

    public void Dispose()
    {
    }



    public override void OnOpen()
    {
        plugin.Configuration.MainWindowOpen = true;
        Plugin.SaveConfigSafe(plugin.Configuration);
        base.OnOpen();
    }

    public override void OnClose()
    {
        plugin.Configuration.MainWindowOpen = false;
        Plugin.SaveConfigSafe(plugin.Configuration);
        base.OnClose();
    }

    /// <summary>
    /// Draw is called every frame from Dalamud's UI thread. An exception that escapes it can
    /// take the whole plugin UI down, so the body is isolated and the failure logged.
    /// </summary>

    /// <summary>
    /// Builds the readout from the timer and the config, hands it to the view with the commands
    /// that mutate them, and lets the view decide what a click means. The view never touches a
    /// service, the config or the wall clock, which is what keeps it previewable (T7).
    /// </summary>
    protected override void DrawBody()
    {
        var config = plugin.Configuration;

        // Records one glass callback that refracts whatever is behind the window - the game
        // and other plugins' windows included. Falls back to a flat fill when the device is
        // not ready or the GPU budget is spent, and never throws.
        PaintPane();

        var timer = plugin.Timer;

        var readout = SessionReadoutBuilder.Build(
            timer,
            config.ShowLaps,
            config.Use24HourClock ? HourFormat.TwentyFourHour : HourFormat.TwelveHour,
            TimeZoneInfo.Local);

        var commands = new ViewCommands(
            Start: timer.Start,
            Stop: timer.Stop,
            Reset: timer.Reset,
            Lap: AddLap,
            SetShowLaps: SetShowLaps,
            SetHourFormat: SetHourFormat);

        SprintwatchView.Draw(readout, commands);
    }

    /// <summary>
    /// The view disables its lap control from <see cref="SessionReadout.CanLap"/>, so a rejected
    /// lap here is a command racing the frame, not a user error; the next readout reflects it.
    /// </summary>
    private void AddLap() => _ = plugin.Timer.TryAddLap();

    /// <summary>
    /// One config write per change, not one per frame: the view reports a toggle once and the
    /// value is otherwise already what the config holds.
    /// </summary>
    private void SetShowLaps(bool showLaps)
    {
        if (plugin.Configuration.ShowLaps == showLaps)
        {
            return;
        }

        plugin.Configuration.ShowLaps = showLaps;
        plugin.Configuration.Save();
    }

    /// <summary>See <see cref="SetShowLaps"/>: one save per format change.</summary>
    private void SetHourFormat(HourFormat format)
    {
        var use24HourClock = format == HourFormat.TwentyFourHour;

        if (plugin.Configuration.Use24HourClock == use24HourClock)
        {
            return;
        }

        plugin.Configuration.Use24HourClock = use24HourClock;
        plugin.Configuration.Save();
    }
}
