using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Preview.Contract;

namespace PreviewHost;

/// <summary>
/// Drives one ImGui context off-screen and turns a screen's draw calls into pixels.
/// </summary>
/// <remarks>
/// The context is process-wide, as it is in the game: creating one per screen would reset ImGui's
/// internal caches between goldens and make the first frames of the second screen differ from the
/// first. Nothing here reads the clock, the cursor or a config file, so the only inputs are the
/// screen's own draw code and the style below.
///
/// <para><b>Frame size rule.</b> The image is the screen's <see cref="IPreviewScreen.WindowSize"/>
/// plus <see cref="FrameMargin"/> on every side, and the window is placed at (margin, margin) with no
/// title bar, so its rectangle covers exactly <c>WindowSize</c> pixels. The margin is 24 px — the same
/// margin the previous renderer used, so re-baselined goldens keep their canvas size and a diff shows
/// only what the UI did — and it is why the grey backdrop is visible as a border rather than being
/// cropped away.</para>
///
/// <para><b>The backdrop.</b> The window is opened with <c>NoBackground</c>, matching the plugin's own
/// <c>KitWindow</c>, so what a screen paints is all there is; the opaque grey behind it stands in for
/// the game. Without that, ImGui's stock <c>WindowBg</c> would show through every translucent pane and
/// a golden would contain a colour the player never sees.</para>
/// </remarks>
internal sealed unsafe class PreviewRenderer : IDisposable
{
    /// <summary>Grey behind the window, so untouched pixels are identical on every machine.</summary>
    internal static readonly Vector4 Backdrop = new(0.10f, 0.10f, 0.12f, 1f);

    /// <summary>Space around the window on all four sides, in pixels.</summary>
    private const float FrameMargin = 24f;

    /// <summary>Frames drawn before the pixel count is allowed to call the frame stable.</summary>
    private const int MinimumFrames = 3;

    /// <summary>Hard stop for a screen that never settles, so a stuck render cannot hang the gate.</summary>
    private const int MaximumFrames = 10;

    /// <summary>Fixed step: layout animations must reach the same place on every run.</summary>
    private const float DeltaSeconds = 1f / 60f;

    /// <summary>
    /// Window flags that make the render depend on nothing but the draw code: no title bar to add a
    /// height that scales with font, no resize grip in a corner, no scrollbar that appears when
    /// content grows, and no ini file to restore a position from.
    /// </summary>
    private const ImGuiWindowFlags WindowFlags =
        ImGuiWindowFlags.NoTitleBar |
        ImGuiWindowFlags.NoResize |
        ImGuiWindowFlags.NoMove |
        ImGuiWindowFlags.NoScrollbar |
        ImGuiWindowFlags.NoScrollWithMouse |
        ImGuiWindowFlags.NoCollapse |
        ImGuiWindowFlags.NoSavedSettings |
        ImGuiWindowFlags.NoBringToFrontOnFocus |
        ImGuiWindowFlags.NoBackground;

    private readonly ImGuiContextPtr context;
    private readonly Rasterizer rasterizer = new();
    private readonly List<AtlasTexture> textures = [];

    /// <summary>Creates the context, the default font and the first snapshot of the font atlas.</summary>
    internal PreviewRenderer()
    {
        context = ImGui.CreateContext();
        ImGui.SetCurrentContext(context);

        var io = ImGui.GetIO();
        io.IniFilename = null;
        io.LogFilename = null; // never write imgui.ini or imgui_log.txt into the working directory
        io.DeltaTime = DeltaSeconds;

        // Tells ImGui it may hand out vertex offsets instead of splitting a list at 64k vertices; the
        // rasteriser reads every list on its own, which this keeps exact.
        io.BackendFlags |= ImGuiBackendFlags.RendererHasVtxOffset;

        // The default font, not a TTF from disk: it is the only font present on every machine, and a
        // golden is only portable if the glyph coverage and the bitmap are the same everywhere.
        io.Fonts.AddFontDefault();

        // Stock ImGui colours. The plugin paints its own theme inside the window (N9), so tinting the
        // harness would only make a golden disagree with the game for no reason.
        ImGui.StyleColorsDark();

        SyncFontAtlas();
    }

    /// <summary>Renders <paramref name="screen"/> and returns the last frame as RGBA pixels.</summary>
    /// <param name="screen">The screen to draw.</param>
    /// <returns>The frame, sized by the rule in this class's remarks.</returns>
    internal RenderedFrame Render(IPreviewScreen screen)
    {
        var size = screen.WindowSize;
        var contentWidth = Math.Max(1, (int)MathF.Round(size.X));
        var contentHeight = Math.Max(1, (int)MathF.Round(size.Y));
        var margin = (int)FrameMargin;
        var width = contentWidth + (margin * 2);
        var height = contentHeight + (margin * 2);

        ImGui.GetIO().DisplaySize = new Vector2(width, height);

        DrawFrames(screen, contentWidth, contentHeight);

        // The atlas is read again after the last frame: a screen that loads a font or an icon while
        // drawing would rebuild it, and the pixels must be the ones the final frame sampled.
        SyncFontAtlas();

        rasterizer.Clear(width, height, Backdrop);
        rasterizer.Draw(ImGui.GetDrawData(), textures);

        return new RenderedFrame(width, height, rasterizer.ToRgba());
    }

    /// <summary>Releases the ImGui context.</summary>
    public void Dispose()
    {
        ImGui.SetCurrentContext(context);
        ImGui.DestroyContext(context);
    }

    /// <summary>
    /// Draws frames until two consecutive ones produce the same number of vertices.
    /// </summary>
    /// <remarks>
    /// A single frame is not enough: ImGui sizes a window after it has laid its content out, so the
    /// first frame's clip rects are wrong; and a control that animates (a fade, an auto-sizing child)
    /// converges over several. Counting vertices rather than hashing pixels is deliberate — it is a
    /// cheap answer to "has the layout stopped changing", and the cap keeps a screen that never
    /// settles from hanging the gate.
    /// </remarks>
    private static void DrawFrames(IPreviewScreen screen, int contentWidth, int contentHeight)
    {
        var previousVertices = -1;

        for (var frame = 0; frame < MaximumFrames; frame++)
        {
            ImGui.NewFrame();

            ImGui.SetNextWindowPos(new Vector2(FrameMargin, FrameMargin), ImGuiCond.Always);
            ImGui.SetNextWindowSize(new Vector2(contentWidth, contentHeight), ImGuiCond.Always);

            var visible = ImGui.Begin(screen.Name, WindowFlags);

            try
            {
                if (visible)
                {
                    screen.Draw();
                }
            }
            finally
            {
                // End() must run even when the screen threw, or the next screen inherits an open
                // window and fails its own layout in a way that blames the wrong code.
                ImGui.End();
            }

            ImGui.Render();

            var vertices = ImGui.GetDrawData().TotalVtxCount;

            if (frame + 1 >= MinimumFrames && vertices == previousVertices)
            {
                return;
            }

            previousVertices = vertices;
        }
    }

    /// <summary>
    /// Builds the atlas if needed and copies every texture's pixels, mapping each to a handle.
    /// </summary>
    /// <remarks>
    /// <c>SetTexID</c> is what a GPU backend would do with a shader-resource view; here the handle is
    /// simply <c>index + 1</c>, so zero keeps its ImGui meaning of "no texture" and a draw command's
    /// <c>TextureId</c> can be matched back to a texture without a device.
    /// </remarks>
    private void SyncFontAtlas()
    {
        var fonts = ImGui.GetIO().Fonts;

        if (!fonts.IsBuilt() && !fonts.Build())
        {
            throw new InvalidOperationException("The ImGui font atlas failed to build.");
        }

        textures.Clear();

        var count = fonts.Textures.Size;

        for (var i = 0; i < count; i++)
        {
            // `ref`, not `out`: this binding declares the parameters as by-ref in the wrapper's
            // signature, so the compiler insists on the caller's locals being initialised.
            byte* pixels = null;
            int width = 0;
            int height = 0;
            fonts.GetTexDataAsRGBA32(i, ref pixels, ref width, ref height);

            if (pixels == null || width <= 0 || height <= 0)
            {
                throw new InvalidOperationException($"Font atlas texture {i} has no pixels.");
            }

            var copy = new byte[width * height * 4];
            new ReadOnlySpan<byte>(pixels, copy.Length).CopyTo(copy);

            var id = (ulong)(i + 1);
            fonts.SetTexID(i, new ImTextureID(id));
            textures.Add(new AtlasTexture(id, width, height, copy));
        }
    }
}
