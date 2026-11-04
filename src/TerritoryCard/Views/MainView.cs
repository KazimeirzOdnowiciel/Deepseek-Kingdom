using TerritoryCard.UI;

namespace TerritoryCard.Views;

/// <summary>
/// Draws the main window's body from <see cref="MainViewState"/> and nothing else.
/// </summary>
/// <remarks>
/// No Dalamud service is touched here, and no wall clock: a preview renders this with fixed sample
/// data, so anything time- or machine-dependent would make the golden unstable. The window formats
/// the clock and passes the finished string in, and that same string is what the clipboard gets.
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
            Kit.Heading("Territory Card");

            if (Kit.BeginSection("Location"))
            {
                Kit.BeginRow("Territory");

                // Logged out, the row drops to the dimmed footnote role so "Not logged in" reads
                // as a status rather than as the name of a place.
                Kit.Text(state.TerritoryName, state.LoggedIn ? TextRole.Title2 : TextRole.Footnote);

                Kit.EndRow();
            }

            Kit.EndSection();

            if (Kit.BeginSection("Eorzea time", "One Eorzea day is 70 real minutes."))
            {
                Kit.BeginRow("Local ET");
                Kit.Text(state.ClockText, TextRole.Mono);
                Kit.EndRow();
            }

            Kit.EndSection();

            if (Kit.BeginSection("Actions"))
            {
                if (Kit.Button("Copy ET", ButtonStyle.Prominent))
                {
                    state.CopyRequested = true;
                }

                if (Kit.Button("Settings"))
                {
                    state.SettingsRequested = true;
                }
            }

            Kit.EndSection();

            if (!state.LoggedIn)
            {
                Kit.Text("The clock keeps running while you are logged out.", TextRole.Footnote);
            }
        }

        Kit.EndCard();
    }
}
