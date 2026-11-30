#nullable enable
using System;
using System.Collections.Generic;
using Godot;

namespace WorldofGoses.Prototypes;

/// <summary>
/// The depth slices of one structure, packed side by side in a single
/// texture so the macro draws them as one batch (GitHub #104). Built once per
/// subject at load from its four exported views; nothing here is authored.
/// </summary>
internal sealed class VolumePieceAtlas
{
    private readonly Rect2[] _regions;
    private readonly int[] _depthPx;

    private VolumePieceAtlas(Texture2D texture, int artWidth, int artHeight, Rect2[] regions, int[] depthPx)
    {
        Texture = texture;
        ArtWidth = artWidth;
        ArtHeight = artHeight;
        _regions = regions;
        _depthPx = depthPx;
    }

    public Texture2D Texture { get; }

    public int ArtWidth { get; }

    public int ArtHeight { get; }

    public int SliceCount => _regions.Length;

    public Rect2 SourceRegion(int slice) => _regions[slice];

    public int DepthPx(int slice) => _depthPx[slice];

    /// <summary>Loads the four views at the given paths, or returns
    /// <c>null</c> when any is missing so the caller keeps its flat
    /// fallback instead of crashing.</summary>
    public static VolumePieceAtlas? TryLoad(string front, string side, string top, string back)
    {
        PixelGrid? f, s, t, b;
        IReadOnlyList<VolumeSlice> slices;
        try
        {
            f = ReadGrid(front); s = ReadGrid(side); t = ReadGrid(top); b = ReadGrid(back);
            if (f is null || s is null || t is null || b is null) return null;
            slices = VolumeSlicer.Slice(f, s, t, b);
        }
        catch (ArgumentException ex)
        {
            GD.PushError($"Volume piece {front}: {ex.Message}");
            return null;
        }

        int width = f.Width, height = f.Height, count = slices.Count;
        var packed = new byte[width * count * height * 4];
        var regions = new Rect2[count];
        var depths = new int[count];
        for (int i = 0; i < count; i++)
        {
            byte[] src = slices[i].Image.Rgba;
            for (int row = 0; row < height; row++)
                Buffer.BlockCopy(src, row * width * 4, packed, (row * width * count + i * width) * 4, width * 4);
            regions[i] = new Rect2(i * width, 0, width, height);
            depths[i] = slices[i].DepthPx;
        }
        Image image = Image.CreateFromData(width * count, height, false, Image.Format.Rgba8, packed);
        return new VolumePieceAtlas(ImageTexture.CreateFromImage(image), width, height, regions, depths);
    }

    private static PixelGrid? ReadGrid(string path)
    {
        if (!ResourceLoader.Exists(path)) return null;
        Image? image = GD.Load<Texture2D>(path)?.GetImage();
        if (image is null) return null;
        if (image.IsCompressed()) image.Decompress();
        image.ClearMipmaps();
        image.Convert(Image.Format.Rgba8);
        return new PixelGrid(image.GetWidth(), image.GetHeight(), image.GetData());
    }
}
