#nullable enable
using System;

namespace WorldofGoses.Prototypes;

/// <summary>
/// An RGBA8 pixel buffer, row-major from the top-left: the layout Godot's
/// <c>Image.GetData()</c> returns for <c>Image.Format.Rgba8</c>. Kept free of
/// engine types so volume slicing can be tested without a running engine.
/// </summary>
internal sealed class PixelGrid
{
    /// <summary>A pixel counts as solid at or above this alpha. The art
    /// pipeline forbids partial alpha, so this only guards against a stray
    /// near-transparent export.</summary>
    public const byte SolidAlpha = 128;

    public PixelGrid(int width, int height, byte[] rgba)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "A pixel grid needs a positive size.");
        if (rgba.Length != width * height * 4)
            throw new ArgumentException(
                $"Expected {width * height * 4} bytes for {width}x{height} RGBA8, got {rgba.Length}.",
                nameof(rgba));
        Width = width;
        Height = height;
        Rgba = rgba;
    }

    public int Width { get; }

    public int Height { get; }

    public byte[] Rgba { get; }

    public static PixelGrid Empty(int width, int height) =>
        new(width, height, new byte[width * height * 4]);

    public bool IsSolid(int x, int y) =>
        x >= 0 && y >= 0 && x < Width && y < Height && Rgba[(y * Width + x) * 4 + 3] >= SolidAlpha;

    /// <summary>Copies one pixel from <paramref name="source"/>.</summary>
    public void CopyPixel(int x, int y, PixelGrid source, int sourceX, int sourceY)
    {
        int to = (y * Width + x) * 4;
        int from = (sourceY * source.Width + sourceX) * 4;
        Buffer.BlockCopy(source.Rgba, from, Rgba, to, 4);
    }
}
