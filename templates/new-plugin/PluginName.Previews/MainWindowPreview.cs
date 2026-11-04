using System.Numerics;
using PluginName.UI;
using PluginName.Views;
using Preview.Contract;

namespace PluginName.Previews;

/// <summary>
/// Draws the main window's view with fixed sample data so it can be rendered without the game
/// and compared against <c>goldens/main.png</c>.
/// </summary>
/// <remarks>
/// The sample data must be built here, never read from the config or the game, and never from the
/// wall clock - the golden only holds while every run draws the same pixels.
/// </remarks>
public sealed class MainWindowPreview : IPreviewScreen
{
    private readonly MainView view = new();

    private readonly MainViewState state = new()
    {
        LoggedIn = true,
        Enabled = true,
        Volume = 0.65f,
        ConfigPath = "pluginConfigs/PluginName",
    };

    /// <summary>Also the golden's file name: <c>goldens/main.png</c>.</summary>
    public string Name => "main";

    /// <summary>
    /// Tall enough that the default content does not scroll: a scrollbar in a golden is noise that
    /// moves whenever anything above it changes height, and anything below the fold is not covered.
    /// </summary>
    public Vector2 WindowSize => new(460f, 480f);

    public void Draw()
    {
        Kit.PushTheme(22f);
        view.Draw(state);
        Kit.PopTheme();
    }
}
