using System;

namespace PreviewHost;

/// <summary>A rendered screen: its size and its pixels, ready to encode.</summary>
internal sealed class RenderedFrame
{
    private readonly byte[] pixels;

    /// <summary>Takes ownership of <paramref name="pixels"/>.</summary>
    /// <param name="width">Width in pixels.</param>
    /// <param name="height">Height in pixels.</param>
    /// <param name="pixels">Row-major RGBA bytes, <c>width * height * 4</c> of them.</param>
    internal RenderedFrame(int width, int height, byte[] pixels)
    {
        Width = width;
        Height = height;
        this.pixels = pixels;
    }

    /// <summary>Width in pixels.</summary>
    internal int Width { get; }

    /// <summary>Height in pixels.</summary>
    internal int Height { get; }

    /// <summary>The pixels, row-major RGBA.</summary>
    internal ReadOnlySpan<byte> Pixels => pixels;

    /// <summary>Writes the frame to <paramref name="path"/> as a PNG.</summary>
    /// <param name="path">Destination file.</param>
    internal void Save(string path) => PngWriter.Write(path, Width, Height, pixels);
}
