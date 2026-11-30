using System;
using System.IO;
using System.Text.Json;
using WorldofGoses;
using WorldofGoses.Domain;
using WorldofGoses.Prototypes;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// GitHub #104: every kind the macro draws as a volume ships its four views,
/// and the volume it draws is exactly the solid part of the footprint the
/// domain reserves — the navigation obstacle is that solid part, so a wider or
/// narrower house would show citizens walking through, or around, nothing.
/// Reads the export lock, which records each view's size.
/// </summary>
public class StructureViewsArtTests
{
    public static TheoryData<BuildingKind> VolumeKinds()
    {
        var data = new TheoryData<BuildingKind>();
        foreach (BuildingKind kind in Enum.GetValues<BuildingKind>())
            if (BuildingArt.GetVolumeSubject(kind) is not null) data.Add(kind);
        return data;
    }

    [Theory]
    [MemberData(nameof(VolumeKinds))]
    public void VolumeKind_ShipsFourViews_AndItsFacadeMatchesTheReservedFrontage(BuildingKind kind)
    {
        string root = FindRepositoryRoot();
        string subject = BuildingArt.GetVolumeSubject(kind)!;
        string lockPath = Path.Combine(root, "art", "exports", "buildings", subject + ".views.json");
        Assert.True(File.Exists(lockPath), $"{kind} is drawn as a volume but {lockPath} does not exist; export it.");

        using JsonDocument lockFile = JsonDocument.Parse(File.ReadAllText(lockPath));
        JsonElement views = lockFile.RootElement.GetProperty("views");
        foreach (string view in new[] { BuildingArt.FrontView, BuildingArt.SideView, BuildingArt.TopView, BuildingArt.BackView })
        {
            Assert.True(views.TryGetProperty(view, out _), $"{subject} has no '{view}' view.");
            string promoted = Path.Combine(root, "game", "assets", "buildings", $"{subject}_{view}.png");
            Assert.True(File.Exists(promoted), $"{promoted} was not promoted.");
        }

        // The drawn house is the solid part of its footprint: the side
        // setbacks and the front access strip stay free, as they do for
        // navigation. Art is never stretched to fit (frontage §12.2).
        HalfTileRect solid = BuildingFootprintCatalog.Get(BuildingFootprintCatalog.ProfileIdFor(kind)).SolidArea;
        float halfTilePx = MacroViewConstants.TileUnitPx * 0.5f;
        int frontWidth = views.GetProperty(BuildingArt.FrontView).GetProperty("size")[0].GetInt32();
        int sideDepth = views.GetProperty(BuildingArt.SideView).GetProperty("size")[0].GetInt32();
        Assert.Equal(solid.Width * halfTilePx, frontWidth);
        Assert.Equal(solid.Height * halfTilePx, sideDepth);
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
