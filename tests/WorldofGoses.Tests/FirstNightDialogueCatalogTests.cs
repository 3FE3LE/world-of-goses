using System;
using System.Collections.Generic;
using System.Linq;
using WorldofGoses.Domain;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// The first-night catalog (<c>Domain/FireSpiritDialogueCatalog.cs</c>) is
/// the only source of ids and translation keys the night's
/// non-modal dialogue strip resolves against. It must therefore:
/// <list type="bullet">
///   <item>Expose one stable id per stage that opens a main-dialogue node.</item>
///   <item>Carry a body variant for every <see cref="LineageId"/> the
///         project supports, with no missing-key fallbacks at runtime.</item>
///   <item>Keep the id constant across lineages — variation lives in the
///         body, not in the route (doc 19 §13–14).</item>
///   <item>Recognise the stages that wait on a module (no dialogue yet)
///         and the absorbing <c>Concluded</c> stage as <c>null</c>.</item>
/// </list>
/// </summary>
public sealed class FirstNightDialogueCatalogTests
{
    [Fact]
    public void CatalogExposesExactlySixStableNodeIds()
    {
        // Manifested, SpiritArrived, CampfireBuilt, ShelterBuilt, OtherLightTold, Sleeping.
        // ColdExplained and ShelterExplained wait on a module; Concluded is absorbing.
        Assert.Equal(6, FireSpiritDialogueCatalog.NodeIds.Count);
        Assert.Contains(FireSpiritDialogueCatalog.ManifestedGreetingId, FireSpiritDialogueCatalog.NodeIds);
        Assert.Contains(FireSpiritDialogueCatalog.SpiritArrivedId, FireSpiritDialogueCatalog.NodeIds);
        Assert.Contains(FireSpiritDialogueCatalog.CampfireBuiltId, FireSpiritDialogueCatalog.NodeIds);
        Assert.Contains(FireSpiritDialogueCatalog.ShelterBuiltId, FireSpiritDialogueCatalog.NodeIds);
        Assert.Contains(FireSpiritDialogueCatalog.OtherLightToldId, FireSpiritDialogueCatalog.NodeIds);
        Assert.Contains(FireSpiritDialogueCatalog.SleepingId, FireSpiritDialogueCatalog.NodeIds);
    }

    [Fact]
    public void CatalogExposesAllEightLineages()
    {
        Assert.Equal(8, FireSpiritDialogueCatalog.Lineages.Count);
        Assert.Contains(LineageId.Ardhen, FireSpiritDialogueCatalog.Lineages);
        Assert.Contains(LineageId.Eirune, FireSpiritDialogueCatalog.Lineages);
        Assert.Contains(LineageId.Kovari, FireSpiritDialogueCatalog.Lineages);
        Assert.Contains(LineageId.Myrven, FireSpiritDialogueCatalog.Lineages);
        Assert.Contains(LineageId.Vaelun, FireSpiritDialogueCatalog.Lineages);
        Assert.Contains(LineageId.Orveth, FireSpiritDialogueCatalog.Lineages);
        Assert.Contains(LineageId.Caelith, FireSpiritDialogueCatalog.Lineages);
        Assert.Contains(LineageId.Theryn, FireSpiritDialogueCatalog.Lineages);
    }

    [Theory]
    [MemberData(nameof(Lineages))]
    public void EveryNodeHasABodyKeyForEveryLineage(LineageId lineage)
    {
        foreach (string nodeId in FireSpiritDialogueCatalog.NodeIds)
        {
            string bodyKey = FireSpiritDialogueCatalog.BodyKeyFor(nodeId, lineage);
            Assert.False(
                string.IsNullOrWhiteSpace(bodyKey),
                $"Body key for ({nodeId}, {lineage.Value}) is empty.");
            Assert.StartsWith("firstnight.", bodyKey);
        }
    }

    [Fact]
    public void NodeForDialogueStagesReturnsANode()
    {
        foreach (FirstNightStage stage in DialogueStages())
        {
            foreach (LineageId lineage in FireSpiritDialogueCatalog.Lineages)
            {
                DialogueNode? node = FireSpiritDialogueCatalog.NodeFor(stage, lineage);
                Assert.NotNull(node);
                // Every node used to claim the fire spirit as its speaker,
                // including the five bodies written as third-person narration
                // about it. A node is now attributed to whoever actually says
                // it, so the UI can present narration as narration.
                Assert.Equal(
                    node!.Voice == DialogueVoice.Speech
                        ? DialogueSpeakerId.FireSpirit
                        : DialogueSpeakerId.Narrator,
                    node.Speaker);
                DialogueText.Sentence body = Assert.IsType<DialogueText.Sentence>(node.Body);
                Assert.StartsWith("firstnight.", body.Key);
                Assert.Empty(body.Values);
            }
        }
    }

    /// <summary>
    /// Guards the split itself. If every beat drifted back to one voice the
    /// assertions above would still pass while the night lost the distinction
    /// between the world describing a scene and the spirit talking to you.
    /// </summary>
    [Fact]
    public void NightCarriesBothNarrationAndSpokenBeats()
    {
        var voices = new HashSet<DialogueVoice>();
        foreach (FirstNightStage stage in DialogueStages())
        {
            DialogueNode? node = FireSpiritDialogueCatalog.NodeFor(stage, LineageId.Ardhen);
            if (node is not null) voices.Add(node.Voice);
        }

        Assert.Contains(DialogueVoice.Narration, voices);
        Assert.Contains(DialogueVoice.Speech, voices);
    }

    /// <summary>
    /// The build stages are beats too, and they are narration: the copy speaks
    /// about the spirit in the third person. They used to reach the balloon
    /// through a call that passed no attribution at all and therefore always
    /// drew a speech tail.
    /// </summary>
    [Theory]
    [InlineData(FirstNightStage.ColdExplained)]
    [InlineData(FirstNightStage.ShelterExplained)]
    public void DirectiveNodeIsNarrationAndCarriesRecipeQuantities(FirstNightStage stage)
    {
        DialogueNode? node = FireSpiritDialogueCatalog.DirectiveNodeFor(stage);

        Assert.NotNull(node);
        Assert.Equal(DialogueVoice.Narration, node!.Voice);
        Assert.Equal(DialogueSpeakerId.Narrator, node.Speaker);
        // Every number the player reads is a model value, never copy: the leaf
        // that carries it is a Quantity, and the resource is named by the
        // renderer rather than spelled out in a translated string.
        var quantities = new List<int>();
        var materials = new List<ResourceType>();
        Collect(node.Body, quantities, materials);
        IReadOnlyList<RecipeInput> inputs =
            FoundingSiteRules.InputsFor(FirstNightRules.ModuleFor(stage));
        Assert.Equal(inputs.Select(input => input.Amount).OrderBy(amount => amount), quantities.OrderBy(amount => amount));
        Assert.Equal(inputs.Select(input => input.Resource).OrderBy(resource => resource), materials.OrderBy(resource => resource));
    }

    [Fact]
    public void DirectiveNodeIsNullWhereNoModuleIsPending()
    {
        Assert.Null(FireSpiritDialogueCatalog.DirectiveNodeFor(FirstNightStage.Manifested));
        Assert.Null(FireSpiritDialogueCatalog.DirectiveNodeFor(FirstNightStage.Concluded));
    }

    private static void Collect(
        DialogueText text,
        List<int> quantities,
        List<ResourceType> materials)
    {
        switch (text)
        {
            case DialogueText.Sentence sentence:
                foreach (DialogueText value in sentence.Values) Collect(value, quantities, materials);
                break;
            case DialogueText.Quantity quantity:
                quantities.Add(quantity.Value);
                break;
            case DialogueText.Material material:
                materials.Add(material.Resource);
                break;
        }
    }

    [Theory]
    [InlineData(FirstNightStage.ColdExplained)]
    [InlineData(FirstNightStage.ShelterExplained)]
    [InlineData(FirstNightStage.Concluded)]
    public void NodeForModuleOrConcludedStagesReturnsNull(FirstNightStage stage)
    {
        // ColdExplained and ShelterExplained wait on a module — no dialogue to render.
        // Concluded is absorbing — the strip is gone.
        DialogueNode? node = FireSpiritDialogueCatalog.NodeFor(stage, LineageId.Ardhen);
        Assert.Null(node);
    }

    [Fact]
    public void NodeIdDoesNotChangeAcrossLineages()
    {
        // The route is strictly linear; the spirit reacts to the lineage via
        // body text only, never via different node ids (doc 19 §13–14).
        foreach (FirstNightStage stage in DialogueStages())
        {
            string? referenceId = null;
            foreach (LineageId lineage in FireSpiritDialogueCatalog.Lineages)
            {
                DialogueNode? node = FireSpiritDialogueCatalog.NodeFor(stage, lineage);
                Assert.NotNull(node);
                if (referenceId is null)
                {
                    referenceId = node!.Id;
                }
                else
                {
                    Assert.Equal(referenceId, node!.Id);
                }
            }
        }
    }

    [Fact]
    public void UnknownLineageFallsBackToTheArdhenVariant()
    {
        // A save whose lineage is corrupt or from a future build must not
        // crash the UI: the catalog resolves to the Ardhen body instead of
        // throwing on a missing lineage entry.
        var unknown = new LineageId("atlantis");
        foreach (string nodeId in FireSpiritDialogueCatalog.NodeIds)
        {
            string fallback = FireSpiritDialogueCatalog.BodyKeyFor(nodeId, LineageId.Ardhen);
            string unknownResult = FireSpiritDialogueCatalog.BodyKeyFor(nodeId, unknown);
            Assert.Equal(fallback, unknownResult);
        }
    }

    [Fact]
    public void UnknownNodeIdThrowsSoACorruptSaveCannotSilentlyRender()
    {
        // The opposite failure mode: a hand-edited save with a bogus node id
        // must not render as if everything were fine. The catalog throws so
        // the controller can fall back to closing the open dialogue and
        // leaving the player on the world, not on a frozen line.
        Assert.Throws<ArgumentOutOfRangeException>(
            () => FireSpiritDialogueCatalog.BodyKeyFor("firstnight.nonexistent", LineageId.Ardhen));
    }

    [Fact]
    public void IsKnownIdAcceptsCatalogIdsAndRejectsOthers()
    {
        foreach (string nodeId in FireSpiritDialogueCatalog.NodeIds)
        {
            Assert.True(FireSpiritDialogueCatalog.IsKnownId(nodeId));
        }
        Assert.False(FireSpiritDialogueCatalog.IsKnownId(null));
        Assert.False(FireSpiritDialogueCatalog.IsKnownId(""));
        Assert.False(FireSpiritDialogueCatalog.IsKnownId("firstnight.unknown"));
    }

    public static IEnumerable<object[]> Lineages =>
        FireSpiritDialogueCatalog.Lineages.Select(lineage => new object[] { lineage });

    private static IEnumerable<FirstNightStage> DialogueStages() => new[]
    {
        FirstNightStage.Manifested,
        FirstNightStage.SpiritArrived,
        FirstNightStage.CampfireBuilt,
        FirstNightStage.ShelterBuilt,
        FirstNightStage.OtherLightTold,
        FirstNightStage.Sleeping,
    };
}
