using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace TerritoryCard.UI;

/// <summary>
/// The plugin's palette. Every colour the UI uses comes from here, so a window never hands a
/// hard-coded <see cref="Vector4"/> to a widget (N9).
/// </summary>
/// <remarks>
/// Deliberately a flat, opaque dark theme with one warm accent: the game's own windows are dark, and
/// a plugin pane that changes hue with the player's theme reads as a second application. Values are
/// linear-space RGB with the alpha in <c>W</c>.
/// </remarks>
internal static class KitTheme
{
    /// <summary>The pane fill, and the colour the window body sits on.</summary>
    internal static readonly Vector4 Background = new(0.055f, 0.060f, 0.075f, 1f);

    /// <summary>A raised surface: cards, tables and the title bar.</summary>
    internal static readonly Vector4 Panel = new(0.090f, 0.100f, 0.122f, 1f);

    /// <summary>A control's resting fill, one step above <see cref="Panel"/>.</summary>
    internal static readonly Vector4 PanelRaised = new(0.132f, 0.144f, 0.172f, 1f);

    /// <summary>A control under the cursor or held.</summary>
    internal static readonly Vector4 PanelHover = new(0.180f, 0.194f, 0.230f, 1f);

    /// <summary>An outline that should read as a seam rather than a line.</summary>
    internal static readonly Vector4 Hairline = new(0.200f, 0.212f, 0.250f, 1f);

    /// <summary>An outline around a control that owns a hit area.</summary>
    internal static readonly Vector4 Border = new(0.250f, 0.264f, 0.310f, 1f);

    /// <summary>Body text.</summary>
    internal static readonly Vector4 Text = new(0.900f, 0.902f, 0.920f, 1f);

    /// <summary>Secondary text: labels, footnotes, anything the eye skips.</summary>
    internal static readonly Vector4 TextFaint = new(0.620f, 0.630f, 0.680f, 1f);

    /// <summary>The one accent: selected segments, prominent buttons, check marks.</summary>
    internal static readonly Vector4 Accent = new(0.850f, 0.680f, 0.300f, 1f);

    /// <summary>A confirmation.</summary>
    internal static readonly Vector4 Success = new(0.450f, 0.750f, 0.450f, 1f);

    /// <summary>A refusal or a failed action.</summary>
    internal static readonly Vector4 Error = new(0.850f, 0.420f, 0.400f, 1f);

    /// <summary>A packed <c>ImGui</c> colour, alpha included.</summary>
    internal static uint U32(Vector4 colour) => ImGui.ColorConvertFloat4ToU32(colour);

    /// <summary>The same colour with its alpha multiplied, for washes and disabled states.</summary>
    internal static uint U32(Vector4 colour, float alpha)
        => ImGui.ColorConvertFloat4ToU32(new Vector4(colour.X, colour.Y, colour.Z, colour.W * alpha));

    /// <summary>The same colour with a different alpha.</summary>
    internal static Vector4 WithAlpha(Vector4 colour, float alpha)
        => new(colour.X, colour.Y, colour.Z, alpha);

    /// <summary>A point on the line from <paramref name="from"/> to <paramref name="to"/>.</summary>
    internal static Vector4 Lerp(Vector4 from, Vector4 to, float t)
        => new(
            from.X + ((to.X - from.X) * t),
            from.Y + ((to.Y - from.Y) * t),
            from.Z + ((to.Z - from.Z) * t),
            from.W + ((to.W - from.W) * t));
}
