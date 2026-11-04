using System.Numerics;
using Dalamud.Bindings.ImGui;
using Preview.Contract;

namespace PreviewHost;

/// <summary>
/// The screen <c>--self-test</c> renders: a window with one line of text and one button.
/// </summary>
/// <remarks>
/// It exists to answer "does this machine's ImGui and cimgui combination render at all", which is the
/// first thing to rule out when a real preview comes back blank. Text plus a button covers both halves
/// of the pipeline — glyphs from the font atlas and an untextured filled rectangle — and the fixed
/// strings keep it free of anything that could differ between runs.
/// </remarks>
internal sealed class SelfTestScreen : IPreviewScreen
{
    /// <summary>The screen's name, and the name of the PNG it writes.</summary>
    public string Name => "self-test";

    /// <summary>Small on purpose: a blank atlas is visible at this size without a huge PNG.</summary>
    public Vector2 WindowSize => new(320f, 120f);

    /// <summary>Draws the two controls the self-test checks.</summary>
    public void Draw()
    {
        ImGui.TextUnformatted("Hello golden");
        ImGui.Spacing();
        ImGui.Button("Continue", new Vector2(120f, 0f));
    }
}
