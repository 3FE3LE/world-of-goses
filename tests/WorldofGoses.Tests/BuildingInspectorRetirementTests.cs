using System;
using System.IO;
using System.Linq;
using System.Reflection;
using WorldofGoses;
using WorldofGoses.Domain;
using WorldofGoses.Ui;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// Regression coverage for the #20 contract: the contextual
/// <see cref="BuildingInspector"/> replaced the fullscreen top-level
/// <c>BuildingDetailView</c>. These tests pin the contract that
/// selecting a building no longer creates a top-level navigation,
/// keeps the same snapshot, the same commands, and the same
/// subpanels; the BuildingDetailView class is gone.
/// </summary>
public class BuildingInspectorRetirementTests
{
    [Fact]
    public void BuildingDetailViewClassIsGone()
    {
        // The C# class `BuildingDetailView` was retired in #20. Any
        // reference to it would be churn, since the contextual
        // BuildingInspector replaces it. Pin the fact by reflecting on
        // the World of Goses assembly.
        Assembly asm = typeof(BuildingInspector).Assembly;
        Type? oldView = asm.GetType("WorldofGoses.BuildingDetailView", throwOnError: false);
        Assert.Null(oldView);
    }

    [Fact]
    public void BuildingInspectorLivesOnThePresentationLayer()
    {
        // Sanity: the inspector is a Godot Control (so it can host
        // signals and child panels) and exposes the four
        // command/event hooks the macro used to drive. The methods
        // have to be there with the same shape as the predecessor
        // for the controller wiring to keep working.
        Type t = typeof(BuildingInspector);
        Assert.True(typeof(Godot.Control).IsAssignableFrom(t));
        Assert.NotNull(t.GetMethod("ShowBuilding", BindingFlags.Public | BindingFlags.Instance));
        Assert.NotNull(t.GetMethod("HideBuilding", BindingFlags.Public | BindingFlags.Instance));
    }

    [Fact]
    public void BuildingInspectorHasNoBackToCityButton()
    {
        // Acceptance: no BackToCity specific to the building surface.
        // The inspector closes through its own contextual action; the
        // macro is never left. Substring "Back" appears nowhere in the
        // member names that govern behaviour.
        Type t = typeof(BuildingInspector);
        foreach (MemberInfo m in t.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic))
        {
            if (m is FieldInfo fi)
            {
                Assert.False(fi.Name.Contains("Back") && !fi.Name.Contains("Backing"),
                    $"Field {fi.Name} implies navigation back");
            }
            if (m is PropertyInfo pi)
            {
                Assert.False(pi.Name.Contains("Back") && !pi.Name.Contains("Backing"),
                    $"Property {pi.Name} implies navigation back");
            }
            if (m is MethodInfo mi)
            {
                Assert.False(mi.Name.Contains("Back") && !mi.Name.Contains("Backing"),
                    $"Method {mi.Name} implies navigation back");
            }
        }
    }

    [Fact]
    public void BuildingDetailSnapshotStillSpellsTheThreeBuildingShapes()
    {
        // The snapshot and commands survive the retirement; the
        // inspector is only a presentation move. The surface is
        // restricted to the same fields the controller used to
        // project, and the three specialisations (productive, home,
        // town hall) still answer through IsHome / IsTownHall /
        // IsForest properties.
        Type t = typeof(BuildingDetailSnapshot);
        Assert.NotNull(t.GetProperty("IsHome"));
        Assert.NotNull(t.GetProperty("IsTownHall"));
        Assert.NotNull(t.GetProperty("IsForest"));
        // Snapshot is still constructed through `From`, not directly.
        Assert.NotNull(t.GetMethod("From", BindingFlags.Public | BindingFlags.Static));
    }

    [Fact]
    public void BuildingInspectorExistsAndUsesTheSameSubpanels()
    {
        // The contextual inspector reuses AssignmentPanel +
        // ProductionPanel + ResourceInventoryPanel (with the
        // BuildingDetailSnapshot read model). None of those have
        // changed and no new framework was introduced.
        Assembly asm = typeof(BuildingInspector).Assembly;
        Assert.NotNull(asm.GetType("WorldofGoses.AssignmentPanel", throwOnError: false));
        Assert.NotNull(asm.GetType("WorldofGoses.ProductionPanel", throwOnError: false));
        Assert.NotNull(asm.GetType("WorldofGoses.Ui.ResourceInventoryPanel", throwOnError: false));
    }

    [Fact]
    public void BuildingInspector_TscnAuthored_AsSidePanel()
    {
        // Acceptance: the static structure of the inspector lives in
        // CityPrototype.tscn and is no longer fullscreen. The script
        // must not call SetAnchorsAndOffsetsPreset(FullRect) on
        // itself — the .tscn owns the layout.
        string path = Path.Combine(TestHelpers.FindRepositoryRoot(),
            "game", "scripts", "BuildingInspector.cs");
        string source = File.ReadAllText(path);
        Assert.DoesNotContain("LayoutPreset.FullRect", source);
    }

    [Fact]
    public void BuildingInspector_TscnNode_IsNamedBuildingInspector()
    {
        // The .tscn rebuilt the shell under the contextual name.
        string tscn = Path.Combine(TestHelpers.FindRepositoryRoot(),
            "game", "scenes", "CityPrototype.tscn");
        string content = File.ReadAllText(tscn);
        Assert.Contains("[node name=\"BuildingInspector\"", content);
        Assert.DoesNotContain("[node name=\"DetailBackground\"", content);
    }

    [Fact]
    public void BuildingInspector_TscnIsAnchoredToTheRightSideAndAsWideAsItsContent()
    {
        // The inspector sits over the macro on the right edge, sized by a negative
        // offset_left. A plain Control does not grow to fit its children, so that
        // width has to hold the composed content plus the safe-area insets on both
        // sides. It once said 460 against content needing 824, and the shelter's
        // column and the back button were drawn off the right of the screen (#101).
        string tscn = Path.Combine(TestHelpers.FindRepositoryRoot(),
            "game", "scenes", "CityPrototype.tscn");
        string[] lines = File.ReadAllLines(tscn);
        int idx = System.Array.FindIndex(lines, l => l.Contains("[node name=\"BuildingInspector\""));
        Assert.True(idx >= 0);
        string header = string.Join(' ', lines.Skip(idx).Take(20));
        Assert.Contains("anchor_left = 1.0", header);

        float width = -ReadFloat(lines.Skip(idx).Take(20), "offset_left = ");
        int content = System.Array.FindIndex(lines, l => l.StartsWith("[node name=\"Content\"")
            && l.Contains("parent=\"GameUiShell/ScreenContent/BuildingInspector/SafeArea/Layout\""));
        Assert.True(content >= 0);
        string minimum = lines.Skip(content).Take(6)
            .First(l => l.StartsWith("custom_minimum_size = Vector2("));
        float contentWidth = float.Parse(
            minimum["custom_minimum_size = Vector2(".Length..].Split(',')[0],
            System.Globalization.CultureInfo.InvariantCulture);
        // Read from the container's source rather than copied: the node needs the
        // engine to construct, and a copied 8 would stay green if the inset grew.
        string safeArea = File.ReadAllText(Path.Combine(TestHelpers.FindRepositoryRoot(),
            "game", "scripts", "Ui", "SafeAreaMarginContainer.cs"));
        System.Text.RegularExpressions.Match inset = System.Text.RegularExpressions.Regex.Match(
            safeArea, @"MinimumInset \{ get; set; \} = (\d+);");
        Assert.True(inset.Success, "SafeAreaMarginContainer.MinimumInset default not found");
        int safeAreaMinimumInset = int.Parse(inset.Groups[1].Value);
        Assert.True(
            width >= contentWidth + 2 * safeAreaMinimumInset,
            $"inspector is {width} wide but its content needs {contentWidth} plus insets");
    }

    private static float ReadFloat(System.Collections.Generic.IEnumerable<string> lines, string prefix) =>
        float.Parse(
            lines.First(l => l.StartsWith(prefix))[prefix.Length..],
            System.Globalization.CultureInfo.InvariantCulture);
}
