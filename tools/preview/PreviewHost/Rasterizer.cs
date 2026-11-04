using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace PreviewHost;

/// <summary>
/// A CPU rasteriser for <see cref="ImDrawData"/>: triangles in, RGBA pixels out.
/// </summary>
/// <remarks>
/// This replaces the GPU pass a plugin normally gets, so it has to agree with one on the details that
/// decide pixels:
/// <list type="bullet">
///   <item>Vertex colours are packed <c>ABGR</c> — red in the lowest byte, alpha in the highest — and
///   the whole triangle is interpolated in colour and UV at pixel centres.</item>
///   <item>Blending is source-over with the source's alpha, which is what ImGui's pipeline state asks
///   a GPU for: <c>dst = src * a + dst * (1 - a)</c>. Accumulating in float and converting once at the
///   end keeps a stack of translucent panels from quantising differently from the game.</item>
///   <item>Each command is clipped to its own <c>ClipRect</c> (ImGui's scissor) intersected with the
///   framebuffer, so a window that overflows the frame is cut exactly where ImGui meant it to be.</item>
///   <item>Triangles are filled with an edge function and a top-left rule, so the two triangles of a
///   quad do not both cover their shared diagonal — without it every antialiased shape has a seam of
///   doubled alpha.</item>
/// </list>
/// User callbacks in a draw command are skipped: none of the preview screens registers one, and
/// invoking backend callbacks would need the GPU the harness exists to avoid.
/// </remarks>
internal sealed unsafe class Rasterizer
{
    private float[] pixels = [];

    /// <summary>Fills the framebuffer with <paramref name="colour"/> and sizes it.</summary>
    /// <param name="width">Framebuffer width in pixels.</param>
    /// <param name="height">Framebuffer height in pixels.</param>
    /// <param name="colour">Opaque backdrop; untouched pixels keep exactly this value.</param>
    internal void Clear(int width, int height, Vector4 colour)
    {
        Width = width;
        Height = height;
        pixels = new float[width * height * 4];

        for (var i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = colour.X;
            pixels[i + 1] = colour.Y;
            pixels[i + 2] = colour.Z;
            pixels[i + 3] = colour.W;
        }
    }

    /// <summary>Framebuffer width in pixels.</summary>
    internal int Width { get; private set; }

    /// <summary>Framebuffer height in pixels.</summary>
    internal int Height { get; private set; }

    /// <summary>Draws every command list of <paramref name="drawData"/>, in order.</summary>
    /// <param name="drawData">The frame ImGui just rendered.</param>
    /// <param name="textures">Atlas textures, matched to commands by <see cref="AtlasTexture.Id"/>.</param>
    internal void Draw(ImDrawDataPtr drawData, IReadOnlyList<AtlasTexture> textures)
    {
        var byId = new Dictionary<ulong, AtlasTexture>(textures.Count);

        foreach (var texture in textures)
        {
            byId[texture.Id] = texture;
        }

        for (var listIndex = 0; listIndex < drawData.CmdListsCount; listIndex++)
        {
            var list = drawData.CmdLists[listIndex];
            var commands = list->CmdBuffer.Data;
            var vertices = list->VtxBuffer.Data;
            var indices = list->IdxBuffer.Data;

            for (var commandIndex = 0; commandIndex < list->CmdBuffer.Size; commandIndex++)
            {
                var command = commands + commandIndex;

                if (command->UserCallback != null)
                {
                    continue;
                }

                var clip = Clip.To(command->ClipRect, Width, Height);

                if (clip.IsEmpty || command->ElemCount == 0)
                {
                    continue;
                }

                AtlasTexture? texture = null;

                if (command->TextureId.Handle != 0)
                {
                    byId.TryGetValue(command->TextureId.Handle, out texture);
                }

                // Indices are relative to the command's vertex window, which is how a backend merges
                // every list into one GPU buffer. RendererHasVtxOffset is advertised on the IO, so
                // ImGui never has to split a list at 64k vertices and VtxOffset stays 0 here — the
                // addition costs nothing and keeps a large future screen correct.
                var baseVertex = vertices + command->VtxOffset;

                for (var e = 0u; e < command->ElemCount; e += 3)
                {
                    var i0 = baseVertex[indices[command->IdxOffset + e]];
                    var i1 = baseVertex[indices[command->IdxOffset + e + 1]];
                    var i2 = baseVertex[indices[command->IdxOffset + e + 2]];

                    Triangle(Vertex.From(i0), Vertex.From(i1), Vertex.From(i2), clip, texture);
                }
            }
        }
    }

    /// <summary>Copies the framebuffer out as 8-bit RGBA.</summary>
    /// <returns>Row-major RGBA bytes, <c>Width * Height * 4</c> of them.</returns>
    internal byte[] ToRgba()
    {
        var rgba = new byte[pixels.Length];

        for (var i = 0; i < pixels.Length; i++)
        {
            rgba[i] = (byte)Math.Clamp((int)MathF.Round(pixels[i] * 255f), 0, 255);
        }

        return rgba;
    }

    /// <summary>Fills one triangle, clipped and alpha-blended.</summary>
    private void Triangle(Vertex a, Vertex b, Vertex c, Clip clip, AtlasTexture? texture)
    {
        var area = Edge(a.Position, b.Position, c.Position);

        if (area == 0f)
        {
            return;
        }

        if (area < 0f)
        {
            // Normalise the winding so "inside" is positive for all three edges. Swapping whole
            // vertices keeps each attribute attached to its position.
            (b, c) = (c, b);
            area = -area;
        }

        var minX = (int)MathF.Floor(MathF.Min(a.Position.X, MathF.Min(b.Position.X, c.Position.X)));
        var maxX = (int)MathF.Ceiling(MathF.Max(a.Position.X, MathF.Max(b.Position.X, c.Position.X)));
        var minY = (int)MathF.Floor(MathF.Min(a.Position.Y, MathF.Min(b.Position.Y, c.Position.Y)));
        var maxY = (int)MathF.Ceiling(MathF.Max(a.Position.Y, MathF.Max(b.Position.Y, c.Position.Y)));

        var x0 = Math.Max(minX, clip.Left);
        var x1 = Math.Min(maxX, clip.Right);
        var y0 = Math.Max(minY, clip.Top);
        var y1 = Math.Min(maxY, clip.Bottom);

        var topLeft0 = IsTopLeft(b.Position, c.Position);
        var topLeft1 = IsTopLeft(c.Position, a.Position);
        var topLeft2 = IsTopLeft(a.Position, b.Position);

        for (var y = y0; y < y1; y++)
        {
            for (var x = x0; x < x1; x++)
            {
                var centre = new Vector2(x + 0.5f, y + 0.5f);

                var w0 = Edge(b.Position, c.Position, centre);
                var w1 = Edge(c.Position, a.Position, centre);
                var w2 = Edge(a.Position, b.Position, centre);

                if (!Covers(w0, topLeft0) || !Covers(w1, topLeft1) || !Covers(w2, topLeft2))
                {
                    continue;
                }

                var l0 = w0 / area;
                var l1 = w1 / area;
                var l2 = w2 / area;

                var colour = (a.Colour * l0) + (b.Colour * l1) + (c.Colour * l2);
                var alpha = colour.W;

                if (texture is not null)
                {
                    var uv = (a.Uv * l0) + (b.Uv * l1) + (c.Uv * l2);
                    var texel = texture.Sample(uv);

                    // The texture's colour is the glyph or icon; the vertex colour tints it, and the
                    // two alphas multiply. Solid shapes sample the atlas's white pixel, so this is a
                    // no-op for them.
                    colour = new Vector4(
                        colour.X * texel.X,
                        colour.Y * texel.Y,
                        colour.Z * texel.Z,
                        colour.W * texel.W);
                    alpha = colour.W;
                }

                if (alpha <= 0f)
                {
                    continue;
                }

                Blend(x, y, colour, alpha);
            }
        }
    }

    /// <summary>Composites one pixel, source over destination.</summary>
    private void Blend(int x, int y, Vector4 source, float alpha)
    {
        var i = (((y * Width) + x) * 4);
        var inverse = 1f - alpha;

        pixels[i] = (pixels[i] * inverse) + (source.X * alpha);
        pixels[i + 1] = (pixels[i + 1] * inverse) + (source.Y * alpha);
        pixels[i + 2] = (pixels[i + 2] * inverse) + (source.Z * alpha);
        pixels[i + 3] = (pixels[i + 3] * inverse) + alpha;
    }

    /// <summary>Twice the signed area of the triangle (a, b, p); positive on the inside.</summary>
    private static float Edge(Vector2 a, Vector2 b, Vector2 p)
        => ((b.X - a.X) * (p.Y - a.Y)) - ((b.Y - a.Y) * (p.X - a.X));

    /// <summary>True when the edge from <paramref name="from"/> to <paramref name="to"/> owns its line.</summary>
    /// <remarks>
    /// An edge owns pixels exactly on it when it is a top edge (horizontal, running right) or a left
    /// edge (running up). Together with the opposite triangle's edges, that gives every shared edge to
    /// exactly one of the two triangles.
    /// </remarks>
    private static bool IsTopLeft(Vector2 from, Vector2 to)
        => (to.Y == from.Y && to.X > from.X) || to.Y < from.Y;

    /// <summary>True when a pixel is inside this edge, counting the edge itself for its owner.</summary>
    private static bool Covers(float weight, bool topLeft) => weight > 0f || (weight == 0f && topLeft);

    /// <summary>One vertex, unpacked from <c>ImDrawVert</c>.</summary>
    private readonly struct Vertex
    {
        private Vertex(Vector2 position, Vector2 uv, Vector4 colour)
        {
            Position = position;
            Uv = uv;
            Colour = colour;
        }

        internal Vector2 Position { get; }

        internal Vector2 Uv { get; }

        internal Vector4 Colour { get; }

        /// <summary>Unpacks a draw vertex: <c>ABGR</c>, red in the lowest byte.</summary>
        internal static Vertex From(ImDrawVert vert) => new(
            vert.Pos,
            vert.Uv,
            new Vector4(
                (vert.Col & 0xFF) / 255f,
                ((vert.Col >> 8) & 0xFF) / 255f,
                ((vert.Col >> 16) & 0xFF) / 255f,
                ((vert.Col >> 24) & 0xFF) / 255f));
    }

    /// <summary>An integer scissor rectangle, right and bottom exclusive.</summary>
    private readonly struct Clip
    {
        private Clip(int left, int top, int right, int bottom)
        {
            Left = left;
            Top = top;
            Right = right;
            Bottom = bottom;
        }

        internal int Left { get; }

        internal int Top { get; }

        internal int Right { get; }

        internal int Bottom { get; }

        internal bool IsEmpty => Right <= Left || Bottom <= Top;

        /// <summary>Converts an ImGui clip rect to whole pixels inside a <paramref name="width"/>×<paramref name="height"/> frame.</summary>
        internal static Clip To(Vector4 rect, int width, int height) => new(
            Math.Clamp((int)MathF.Floor(rect.X), 0, width),
            Math.Clamp((int)MathF.Floor(rect.Y), 0, height),
            Math.Clamp((int)MathF.Ceiling(rect.Z), 0, width),
            Math.Clamp((int)MathF.Ceiling(rect.W), 0, height));
    }
}
