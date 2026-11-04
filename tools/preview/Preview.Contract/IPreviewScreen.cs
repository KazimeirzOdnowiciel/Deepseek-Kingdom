using System.Numerics;

namespace Preview.Contract;

/// <summary>
/// One screen a plugin's previews assembly offers to the golden renderer.
/// </summary>
/// <remarks>
/// The contract is deliberately three members and no framework: the renderer creates the ImGui
/// context, runs the frames and turns the draw data into a PNG, and the preview only says what to
/// draw. That keeps the golden independent of how a plugin themes itself, so a restyle moves the
/// golden for a reason the diff can explain.
///
/// Implementations are discovered by reflection: a public, non-abstract type with a public
/// parameterless constructor. Nothing reads the config, the game or the wall clock (T7) — the same
/// sample must draw the same pixels on every run.
/// </remarks>
public interface IPreviewScreen
{
    /// <summary>The screen's name, which is also its golden's file name: <c>goldens/&lt;Name&gt;.png</c>.</summary>
    string Name { get; }

    /// <summary>
    /// The window's content size in pixels. Size it so the default content does not scroll: a
    /// scrollbar in a golden is noise that moves whenever anything above it changes height.
    /// </summary>
    Vector2 WindowSize { get; }

    /// <summary>Draws the screen. Called once per frame, inside an open ImGui window.</summary>
    void Draw();
}
