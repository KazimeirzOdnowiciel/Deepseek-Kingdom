using Dalamud.Bindings.ImGui;
using PluginName.UI;

namespace PluginName.Views;

/// <summary>
/// Draws the main window's body from <see cref="MainViewState"/> and nothing else.
/// </summary>
/// <remarks>
/// No Dalamud service is touched here, and no wall clock: a preview renders this with fixed sample
/// data, so anything time- or machine-dependent would make the golden unstable. Read time from
/// <c>Kit.Time</c> if the view ever needs it.
///
/// The body sits in a <c>Kit.BeginCard()</c> panel rather than straight on the window, which is what
/// makes it readable both over the glass in game and over the preview's backdrop stand-in.
/// </remarks>
internal sealed class MainView
{
    public void Draw(MainViewState state)
    {
        if (Kit.BeginCard())
        {
            Kit.Heading("Plugin Name");

            if (Kit.BeginSection("Status", "Everything here is safe to check while in a duty."))
            {
                Kit.BeginRow("Logged in");
                Kit.Text(state.LoggedIn ? "yes" : "no", TextRole.Body);
                Kit.EndRow();

                Kit.BeginRow("Enabled", "Applies immediately");
                var enabled = state.Enabled;
                Kit.Toggle(ref enabled, "##enabled");
                state.Enabled = enabled;
                Kit.EndRow();

                Kit.BeginRow("Volume");
                ImGui.SetNextItemWidth(170f * Kit.Scale);

                // The slider runs in percent because ImGui prints the value it is given: a 0..1
                // slider formatted "%.0f%%" can only ever read 0% or 1%. The state keeps the
                // fraction, so nothing persisted changes shape (N5).
                var volumePercent = state.Volume * 100f;
                Kit.Slider(ref volumePercent, 0f, 100f, "##volume", 1f, "%.0f%%");
                state.Volume = volumePercent / 100f;
                Kit.EndRow();
            }

            Kit.EndSection();

            if (Kit.BeginSection("Actions"))
            {
                if (Kit.Button("Settings"))
                {
                    state.SettingsRequested = true;
                }

                if (Kit.Button("Probe item sheet", ButtonStyle.Prominent))
                {
                    state.ProbeRequested = true;
                }
            }

            Kit.EndSection();

            ImGui.TextDisabled(state.ConfigPath);
        }

        Kit.EndCard();

        state.Committed = Kit.Committed;
    }
}
