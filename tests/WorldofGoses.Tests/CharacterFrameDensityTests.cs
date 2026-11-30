using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using WorldofGoses;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// World art is drawn at 1:1 density: one source pixel is one pixel of the
/// base render, before zoom and street perspective (inventory §1.4). For
/// characters that means the native 64x64 LPC cell, never padded to 128 and
/// then halved. These pin the frame every body ships, the scene offset that
/// stands it on its feet, and that the macro does not rescale it.
/// </summary>
public class CharacterFrameDensityTests
{
    private const int Frame = PresentationConstants.CitizenFrameSize;

    [Fact]
    public void MacroDrawsTheCharacterFrameAtOneToOne()
    {
        Assert.Equal(Vector2.One, CitizenSpriteCarrier.ScaleForState(CitizenSpriteCarrier.VisualState.Macro));
    }

    [Fact]
    public void EveryBodyShipsTheNative64Frame_StandingOnItsBaseline()
    {
        string lineages = Path.Combine(FindRepositoryRoot(), "game", "assets", "characters", "lineages");
        string[] metadata = Directory.GetFiles(lineages, "metadata.json", SearchOption.AllDirectories);
        Assert.NotEmpty(metadata);
        foreach (string path in metadata)
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
            int[] size = doc.RootElement.GetProperty("frame_size").EnumerateArray().Select(e => e.GetInt32()).ToArray();
            int[] baseline = doc.RootElement.GetProperty("baseline").EnumerateArray().Select(e => e.GetInt32()).ToArray();
            Assert.True(size.SequenceEqual(new[] { Frame, Frame }), $"{path}: frame {string.Join('x', size)}");
            Assert.True(baseline.SequenceEqual(new[] { Frame / 2, Frame - 2 }), $"{path}: baseline {string.Join(',', baseline)}");

            string body = Path.GetDirectoryName(path)!;
            foreach (string scene in Directory.GetFiles(body, "*.tscn"))
                Assert.Contains($"offset = Vector2(0, {-(Frame - 2 - Frame / 2)})", File.ReadAllText(scene));
            Assert.Empty(Directory.GetFiles(Path.Combine(body, "textures"), "*_128.png"));
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "AGENTS.md")) &&
                Directory.Exists(Path.Combine(directory.FullName, "docs")))
            {
                return directory.FullName;
            }
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate the repository root from the test output directory.");
    }
}
