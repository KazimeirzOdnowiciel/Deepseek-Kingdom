using System;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace TerritoryCard.UI;

/// <summary>
/// Shared shell for the plugin's windows: no ImGui background, because the pane this draws is the
/// background; the theme's colours pushed over ImGui's stock style; and the body's failures logged
/// once instead of sixty times a second (N4, N9).
/// </summary>
/// <remarks>
/// The push and pop counts are constants on purpose: an imbalance trips an ImGui assertion, and a
/// partial push left on the stack restyles every window that draws afterwards.
/// </remarks>
public abstract class KitWindow : Window
{
    /// <summary>Set once a draw has failed, so a persistent fault is logged on the transition (N4).</summary>
    private bool drawFailureLogged;

    /// <summary>Opens a window whose background this kit paints.</summary>
    /// <param name="title">The window title; the trailing <c>###id</c> is its stable identity (N6).</param>
    /// <param name="radius">The pane's corner radius in logical units.</param>
    /// <param name="flags">Extra window flags; <c>NoBackground</c> is always added.</param>
    protected KitWindow(string title, float radius, ImGuiWindowFlags flags = ImGuiWindowFlags.None)
        : base(title, flags | ImGuiWindowFlags.NoBackground)
    {
        Radius = radius;
    }

    /// <summary>The pane's corner radius in logical units.</summary>
    protected float Radius { get; }

    /// <summary>How opaque the pane is; a page over the game rather than a floating tool.</summary>
    protected virtual float PaneAlpha => 0.94f;

    public override void PreDraw()
    {
        // The palette lives in Kit.PushTheme so a preview can push the same style the window does,
        // which is what makes a golden able to see a KitTheme change (N9).
        Kit.PushTheme(Radius * Kit.Scale);
        base.PreDraw();
    }

    public override void PostDraw()
    {
        base.PostDraw();
        Kit.PopTheme();
    }

    /// <summary>
    /// Draws the window and isolates its body.
    /// </summary>
    /// <remarks>
    /// An exception that escapes the body can take the whole plugin UI down, so it is caught here.
    /// While a fault persists this runs every frame and the catch swallows the exception, so the
    /// transition is logged rather than a 60 Hz Error stream (N4).
    /// </remarks>
    public sealed override void Draw()
    {
        try
        {
            DrawBody();

            if (drawFailureLogged)
            {
                Plugin.Log.Debug("A window recovered after a draw failure.");
                drawFailureLogged = false;
            }
        }
        catch (Exception ex)
        {
            if (!drawFailureLogged)
            {
                Plugin.Log.Error(ex, "A window failed to draw.");
                drawFailureLogged = true;
            }
        }
    }

    /// <summary>Paints the pane behind this window's content.</summary>
    protected void PaintPane() => Kit.DrawWindowBackground(Radius, PaneAlpha);

    /// <summary>Draws the toasts queued this frame at the foot of this window.</summary>
    protected static void FlushToasts() => Kit.DrawToasts();

    /// <summary>Draws this window's content. Called inside the failure guard.</summary>
    protected abstract void DrawBody();
}
