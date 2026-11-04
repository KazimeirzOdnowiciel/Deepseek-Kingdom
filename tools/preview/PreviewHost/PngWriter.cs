using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;

namespace PreviewHost;

/// <summary>
/// Writes an 8-bit RGBA PNG.
/// </summary>
/// <remarks>
/// Written by hand over <see cref="ZLibStream"/> for two reasons: the gate must run on a machine with
/// no NuGet restore and no System.Drawing (which needs a desktop runtime), and the bytes must be a
/// pure function of the pixels so two runs of the same render are identical. There is exactly one
/// filter — none — because a filter heuristic that changed between runtimes would move every golden
/// without a pixel changing.
///
/// That last property is also the caveat a maintainer should know: the goldens are compared as file
/// bytes, and the compressed bytes of a PNG depend on the runtime's zlib. Both sides of a comparison
/// are produced by this tool, so upgrading .NET can move a golden without changing what it draws —
/// re-render with <c>--update</c>, look at the image, and commit it.
/// </remarks>
internal static class PngWriter
{
    /// <summary>The eight-byte marker every PNG starts with.</summary>
    private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Writes <paramref name="pixels"/> to <paramref name="path"/> as an RGBA8 PNG.</summary>
    /// <param name="path">Destination file; the directory must exist.</param>
    /// <param name="width">Image width in pixels.</param>
    /// <param name="height">Image height in pixels.</param>
    /// <param name="pixels">Row-major RGBA bytes, <c>width * height * 4</c> of them.</param>
    internal static void Write(string path, int width, int height, ReadOnlySpan<byte> pixels)
    {
        var expected = width * height * 4;

        if (pixels.Length != expected)
        {
            throw new ArgumentException($"expected {expected} bytes of RGBA, got {pixels.Length}.", nameof(pixels));
        }

        using var file = File.Create(path);

        file.Write(Signature);

        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header[..4], width);
        BinaryPrimitives.WriteInt32BigEndian(header.Slice(4, 4), height);
        header[8] = 8;  // bit depth
        header[9] = 6;  // colour type: truecolour with alpha
        header[10] = 0; // deflate
        header[11] = 0; // adaptive filtering
        header[12] = 0; // no interlacing
        WriteChunk(file, "IHDR", header);

        WriteChunk(file, "IDAT", Compress(pixels, width, height));
        WriteChunk(file, "IEND", []);
    }

    /// <summary>Compresses <paramref name="pixels"/> into one zlib stream of unfiltered scanlines.</summary>
    private static byte[] Compress(ReadOnlySpan<byte> pixels, int width, int height)
    {
        using var compressed = new MemoryStream();

        // ZLibStream emits the two-byte zlib header and the trailing Adler-32 that PNG requires;
        // DeflateStream would be one level too low.
        using (var deflate = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
        {
            var stride = width * 4;

            for (var y = 0; y < height; y++)
            {
                deflate.WriteByte(0); // filter type 0: the raw row
                deflate.Write(pixels.Slice(y * stride, stride));
            }
        }

        return compressed.ToArray();
    }

    /// <summary>Writes one length/type/data/CRC chunk.</summary>
    private static void WriteChunk(Stream stream, string type, ReadOnlySpan<byte> data)
    {
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        stream.Write(length);

        Span<byte> tag = stackalloc byte[4];
        for (var i = 0; i < 4; i++)
        {
            tag[i] = (byte)type[i];
        }

        stream.Write(tag);
        stream.Write(data);

        var crc = Crc32.Compute(tag, data);
        Span<byte> checksum = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(checksum, crc);
        stream.Write(checksum);
    }

    /// <summary>The CRC-32 that PNG chunks are checksummed with, polynomial 0xEDB88320.</summary>
    private static class Crc32
    {
        private static readonly uint[] Table = BuildTable();

        /// <summary>Checksums the chunk type followed by its data.</summary>
        internal static uint Compute(ReadOnlySpan<byte> tag, ReadOnlySpan<byte> data)
        {
            var crc = uint.MaxValue;

            foreach (var b in tag)
            {
                crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
            }

            foreach (var b in data)
            {
                crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
            }

            return ~crc;
        }

        private static uint[] BuildTable()
        {
            var table = new uint[256];

            for (var n = 0u; n < 256u; n++)
            {
                var c = n;

                for (var k = 0; k < 8; k++)
                {
                    c = (c & 1u) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                }

                table[n] = c;
            }

            return table;
        }
    }
}
