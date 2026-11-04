using System;
using System.Numerics;

namespace PreviewHost;

/// <summary>
/// One texture the ImGui font atlas handed to the renderer, in the form the rasteriser samples.
/// </summary>
/// <remarks>
/// This fork of ImGui no longer has a single <c>GetTexDataAsRGBA32</c> atlas pixel pointer: the atlas
/// owns a list of textures (<c>ImFontAtlas.Textures</c>) and a backend fills each one and then maps
/// it to a backend handle with <c>SetTexID(index, id)</c>. <see cref="Id"/> is that handle, and it is
/// what an <c>ImDrawCmd.TextureId</c> carries; <see cref="Rasterizer"/> looks the texture up by it.
/// </remarks>
internal sealed class AtlasTexture
{
    private readonly byte[] pixels;

    /// <summary>Fills a texture from RGBA pixels copied out of the atlas.</summary>
    /// <param name="id">The handle the atlas was told to use for this texture; never zero.</param>
    /// <param name="width">Width in pixels.</param>
    /// <param name="height">Height in pixels.</param>
    /// <param name="rgba">Row-major RGBA bytes, <c>width * height * 4</c> of them.</param>
    internal AtlasTexture(ulong id, int width, int height, byte[] rgba)
    {
        Id = id;
        Width = width;
        Height = height;
        pixels = rgba;
    }

    /// <summary>The handle an <c>ImDrawCmd.TextureId</c> compares against.</summary>
    internal ulong Id { get; }

    /// <summary>Width in pixels.</summary>
    internal int Width { get; }

    /// <summary>Height in pixels.</summary>
    internal int Height { get; }

    /// <summary>
    /// Samples the texture bilinearly at <paramref name="uv"/>, clamped at the edges.
    /// </summary>
    /// <remarks>
    /// Clamp rather than wrap: ImGui draws its white pixel and the glyph gutters with UVs that sit
    /// exactly on 0 and 1, and wrapping would pull the opposite edge of the atlas into the glyph.
    /// </remarks>
    /// <param name="uv">Texture coordinate, 0..1.</param>
    /// <returns>Premultiplied-by-nothing RGBA in 0..1; the caller multiplies by the vertex colour.</returns>
    internal Vector4 Sample(Vector2 uv)
    {
        var x = (uv.X * Width) - 0.5f;
        var y = (uv.Y * Height) - 0.5f;

        var x0 = (int)MathF.Floor(x);
        var y0 = (int)MathF.Floor(y);
        var fx = x - x0;
        var fy = y - y0;

        var xa = Math.Clamp(x0, 0, Width - 1);
        var xb = Math.Clamp(x0 + 1, 0, Width - 1);
        var ya = Math.Clamp(y0, 0, Height - 1);
        var yb = Math.Clamp(y0 + 1, 0, Height - 1);

        var top = Vector4.Lerp(Texel(xa, ya), Texel(xb, ya), fx);
        var bottom = Vector4.Lerp(Texel(xa, yb), Texel(xb, yb), fx);

        return Vector4.Lerp(top, bottom, fy);
    }

    private Vector4 Texel(int x, int y)
    {
        var i = ((y * Width) + x) * 4;

        return new Vector4(
            pixels[i] / 255f,
            pixels[i + 1] / 255f,
            pixels[i + 2] / 255f,
            pixels[i + 3] / 255f);
    }
}
