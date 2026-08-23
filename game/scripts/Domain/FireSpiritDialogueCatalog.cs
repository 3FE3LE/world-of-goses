#nullable enable
using System;
using System.Collections.Generic;

namespace WorldofGoses.Domain;

/// <summary>
/// Catalog of the authored first night's main dialogue
/// (<c>docs/systems/first-night.md</c>). The catalog holds
/// stable <see cref="DialogueNode.Id"/>s and translation keys only;
/// the displayed text lives in the .po files keyed by
/// <see cref="Tr.FirstNight"/>. The UI resolves <see cref="DialogueNode.BodyKey"/>
/// via the active <c>LocaleManager</c>.
///
/// <para>
/// Every body key is suffixed with the founder's
/// <see cref="LineageId"/>, so the spirit reacts to each lineage
/// without branching the route or exposing internal labels (doc 19
/// §13–14). The route is strictly linear, and the only way to advance is
/// <c>CityWorld.TryCloseFirstNightDialogue</c>, which guards against closing
/// before the stage's trigger fires.
/// </para>
///
/// <para>
/// Where the position lives is the reason this catalog never had a runner
/// driving it: an <c>async</c> runner that holds its place across awaits
/// cannot honour invariant 13 of doc 19 — a save interrupted mid-line must
/// resume on the same line. The night persists
/// <see cref="FirstNightState.CurrentDialogueNodeId"/> instead, and the
/// runner that could not be used has been removed rather than kept waiting
/// for a consumer (#94).
/// </para>
/// </summary>
public static class FireSpiritDialogueCatalog
{
    /// <summary>Stage = <see cref="FirstNightStage.Manifested"/>. Greeting before the spirit arrives.</summary>
    public const string ManifestedGreetingId = "firstnight.manifested.greeting";

    /// <summary>Stage = <see cref="FirstNightStage.SpiritArrived"/>. Spirit greets and explains the cold.</summary>
    public const string SpiritArrivedId = "firstnight.spirit_arrived";

    /// <summary>Stage = <see cref="FirstNightStage.CampfireBuilt"/>. Spirit moves into the flame.</summary>
    public const string CampfireBuiltId = "firstnight.campfire_built";

    /// <summary>Stage = <see cref="FirstNightStage.ShelterBuilt"/>. Minimum cover acknowledged.</summary>
    public const string ShelterBuiltId = "firstnight.shelter_built";

    /// <summary>Stage = <see cref="FirstNightStage.OtherLightTold"/>. The second light and the expedition motive.</summary>
    public const string OtherLightToldId = "firstnight.other_light_told";

    /// <summary>Stage = <see cref="FirstNightStage.Sleeping"/>. The founder gives in to exhaustion.</summary>
    public const string SleepingId = "firstnight.sleeping";

    /// <summary>Every stable id the catalog exposes, in canonical order.</summary>
    public static IReadOnlyList<string> NodeIds { get; } = new[]
    {
        ManifestedGreetingId,
        SpiritArrivedId,
        CampfireBuiltId,
        ShelterBuiltId,
        OtherLightToldId,
        SleepingId,
    };

    /// <summary>The eight lineage suffixes the catalog supports.</summary>
    public static IReadOnlyList<LineageId> Lineages { get; } = new[]
    {
        LineageId.Ardhen,
        LineageId.Eirune,
        LineageId.Kovari,
        LineageId.Myrven,
        LineageId.Vaelun,
        LineageId.Orveth,
        LineageId.Caelith,
        LineageId.Theryn,
    };

    /// <summary>
    /// The node that opens at <paramref name="stage"/>, or <c>null</c>
    /// when the stage waits on a module or has no main-dialogue node
    /// (the two module-waiting stages <see cref="FirstNightStage.ColdExplained"/>
    /// and <see cref="FirstNightStage.ShelterExplained"/>, and the
    /// absorbing <see cref="FirstNightStage.Concluded"/>).
    /// </summary>
    public static DialogueNode? NodeFor(FirstNightStage stage, LineageId lineage)
    {
        string? id = IdForStage(stage);
        if (id is null) return null;
        DialogueVoice voice = VoiceFor(id);
        return new DialogueNode(
            id,
            voice == DialogueVoice.Speech ? DialogueSpeakerId.FireSpirit : DialogueSpeakerId.Narrator,
            voice,
            new DialogueText.Sentence(BodyKeyFor(id, lineage)));
    }

    /// <summary>
    /// The beat the player is asked to build something at, as a node like any
    /// other. This used to be composed in the scene and handed to the balloon
    /// through a second call that never passed attribution, so it always drew a
    /// speech tail — narration presented as the spirit narrating itself. The
    /// numbers come from the real recipe, never from the copy (DEC-0014 §4).
    /// </summary>
    /// <remarks>
    /// The inputs fold right with <c>firstnight.directive.join</c>. Every recipe
    /// the founding site has takes two, which reads exactly as before; a future
    /// three-input recipe would read "a y b y c" until the copy grows a list
    /// key, and that is a copy decision, not a silent one.
    /// </remarks>
    public static DialogueNode? DirectiveNodeFor(FirstNightStage stage)
    {
        if (!FirstNightRules.WaitsForModule(stage)) return null;
        FoundingSiteModule module = FirstNightRules.ModuleFor(stage);
        IReadOnlyList<RecipeInput> inputs = FoundingSiteRules.InputsFor(module);
        if (inputs.Count == 0) return null;

        DialogueText needed = AmountOf(inputs[inputs.Count - 1]);
        for (int index = inputs.Count - 2; index >= 0; index--)
        {
            needed = new DialogueText.Sentence(
                Tr.FirstNight.DirectiveJoin,
                new[] { AmountOf(inputs[index]), needed });
        }

        return new DialogueNode(
            DirectiveIdFor(module),
            DialogueSpeakerId.Narrator,
            DialogueVoice.Narration,
            new DialogueText.Sentence(
                module == FoundingSiteModule.Campfire
                    ? Tr.FirstNight.DirectiveCampfire
                    : Tr.FirstNight.DirectiveBedroll,
                new[] { needed }));
    }

    /// <summary>Stable id of a directive beat, so a save can name where the night stands.</summary>
    public static string DirectiveIdFor(FoundingSiteModule module) =>
        module == FoundingSiteModule.Campfire
            ? "firstnight.directive.campfire"
            : "firstnight.directive.bedroll";

    private static DialogueText AmountOf(RecipeInput input) =>
        new DialogueText.Sentence(
            Tr.FirstNight.DirectiveAmount,
            new DialogueText[]
            {
                new DialogueText.Quantity(input.Amount),
                new DialogueText.Material(input.Resource),
            });

    /// <summary>
    /// The translation key for the body of <paramref name="nodeId"/>
    /// as spoken to a founder of <paramref name="lineage"/>. Falls back
    /// to the Ardhen variant when the lineage has no dedicated entry,
    /// so an unknown lineage never produces a missing-key error in the
    /// UI — the worst case is a generic greeting.
    /// </summary>
    public static string BodyKeyFor(string nodeId, LineageId lineage)
    {
        if (NodeBodyKeys.TryGetValue(nodeId, out IReadOnlyDictionary<string, string>? byLineage)
            && byLineage.TryGetValue(lineage.Value, out string? key))
        {
            return key;
        }
        if (NodeBodyKeys.TryGetValue(nodeId, out byLineage)
            && byLineage.TryGetValue(LineageId.Ardhen.Value, out string? fallback))
        {
            return fallback;
        }
        throw new ArgumentOutOfRangeException(
            nameof(nodeId), nodeId, "Unknown first-night dialogue node id.");
    }

    /// <summary>
    /// Validates that <paramref name="nodeId"/> is one of the catalog's
    /// stable ids. Used by the controller when restoring a save with
    /// a persisted <see cref="FirstNightState.CurrentDialogueNodeId"/>
    /// so a hand-edited or corrupt save does not crash the UI.
    /// </summary>
    public static bool IsKnownId(string? nodeId)
    {
        if (nodeId is null) return false;
        return NodeBodyKeys.ContainsKey(nodeId);
    }

    private static string? IdForStage(FirstNightStage stage) => stage switch
    {
        FirstNightStage.Manifested => ManifestedGreetingId,
        FirstNightStage.SpiritArrived => SpiritArrivedId,
        FirstNightStage.CampfireBuilt => CampfireBuiltId,
        FirstNightStage.ShelterBuilt => ShelterBuiltId,
        FirstNightStage.OtherLightTold => OtherLightToldId,
        FirstNightStage.Sleeping => SleepingId,
        FirstNightStage.ColdExplained => null,
        FirstNightStage.ShelterExplained => null,
        FirstNightStage.Concluded => null,
        _ => null,
    };

    // Frozen lookup resolved at type-initialisation time: 6 nodes × 8 lineages = 48 entries.
    // No mutation path: the catalog is a static resource, not a registry.
    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>
        NodeBodyKeys = new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            [ManifestedGreetingId] = new Dictionary<string, string>
            {
                [LineageId.Ardhen.Value] = Tr.FirstNight.ManifestedBodyArdhen,
                [LineageId.Eirune.Value] = Tr.FirstNight.ManifestedBodyEirune,
                [LineageId.Kovari.Value] = Tr.FirstNight.ManifestedBodyKovari,
                [LineageId.Myrven.Value] = Tr.FirstNight.ManifestedBodyMyrven,
                [LineageId.Vaelun.Value] = Tr.FirstNight.ManifestedBodyVaelun,
                [LineageId.Orveth.Value] = Tr.FirstNight.ManifestedBodyOrveth,
                [LineageId.Caelith.Value] = Tr.FirstNight.ManifestedBodyCaelith,
                [LineageId.Theryn.Value] = Tr.FirstNight.ManifestedBodyTheryn,
            },
            [SpiritArrivedId] = new Dictionary<string, string>
            {
                [LineageId.Ardhen.Value] = Tr.FirstNight.SpiritArrivedBodyArdhen,
                [LineageId.Eirune.Value] = Tr.FirstNight.SpiritArrivedBodyEirune,
                [LineageId.Kovari.Value] = Tr.FirstNight.SpiritArrivedBodyKovari,
                [LineageId.Myrven.Value] = Tr.FirstNight.SpiritArrivedBodyMyrven,
                [LineageId.Vaelun.Value] = Tr.FirstNight.SpiritArrivedBodyVaelun,
                [LineageId.Orveth.Value] = Tr.FirstNight.SpiritArrivedBodyOrveth,
                [LineageId.Caelith.Value] = Tr.FirstNight.SpiritArrivedBodyCaelith,
                [LineageId.Theryn.Value] = Tr.FirstNight.SpiritArrivedBodyTheryn,
            },
            [CampfireBuiltId] = new Dictionary<string, string>
            {
                [LineageId.Ardhen.Value] = Tr.FirstNight.CampfireBuiltBodyArdhen,
                [LineageId.Eirune.Value] = Tr.FirstNight.CampfireBuiltBodyEirune,
                [LineageId.Kovari.Value] = Tr.FirstNight.CampfireBuiltBodyKovari,
                [LineageId.Myrven.Value] = Tr.FirstNight.CampfireBuiltBodyMyrven,
                [LineageId.Vaelun.Value] = Tr.FirstNight.CampfireBuiltBodyVaelun,
                [LineageId.Orveth.Value] = Tr.FirstNight.CampfireBuiltBodyOrveth,
                [LineageId.Caelith.Value] = Tr.FirstNight.CampfireBuiltBodyCaelith,
                [LineageId.Theryn.Value] = Tr.FirstNight.CampfireBuiltBodyTheryn,
            },
            [ShelterBuiltId] = new Dictionary<string, string>
            {
                [LineageId.Ardhen.Value] = Tr.FirstNight.ShelterBuiltBodyArdhen,
                [LineageId.Eirune.Value] = Tr.FirstNight.ShelterBuiltBodyEirune,
                [LineageId.Kovari.Value] = Tr.FirstNight.ShelterBuiltBodyKovari,
                [LineageId.Myrven.Value] = Tr.FirstNight.ShelterBuiltBodyMyrven,
                [LineageId.Vaelun.Value] = Tr.FirstNight.ShelterBuiltBodyVaelun,
                [LineageId.Orveth.Value] = Tr.FirstNight.ShelterBuiltBodyOrveth,
                [LineageId.Caelith.Value] = Tr.FirstNight.ShelterBuiltBodyCaelith,
                [LineageId.Theryn.Value] = Tr.FirstNight.ShelterBuiltBodyTheryn,
            },
            [OtherLightToldId] = new Dictionary<string, string>
            {
                [LineageId.Ardhen.Value] = Tr.FirstNight.OtherLightToldBodyArdhen,
                [LineageId.Eirune.Value] = Tr.FirstNight.OtherLightToldBodyEirune,
                [LineageId.Kovari.Value] = Tr.FirstNight.OtherLightToldBodyKovari,
                [LineageId.Myrven.Value] = Tr.FirstNight.OtherLightToldBodyMyrven,
                [LineageId.Vaelun.Value] = Tr.FirstNight.OtherLightToldBodyVaelun,
                [LineageId.Orveth.Value] = Tr.FirstNight.OtherLightToldBodyOrveth,
                [LineageId.Caelith.Value] = Tr.FirstNight.OtherLightToldBodyCaelith,
                [LineageId.Theryn.Value] = Tr.FirstNight.OtherLightToldBodyTheryn,
            },
            [SleepingId] = new Dictionary<string, string>
            {
                [LineageId.Ardhen.Value] = Tr.FirstNight.SleepingBodyArdhen,
                [LineageId.Eirune.Value] = Tr.FirstNight.SleepingBodyEirune,
                [LineageId.Kovari.Value] = Tr.FirstNight.SleepingBodyKovari,
                [LineageId.Myrven.Value] = Tr.FirstNight.SleepingBodyMyrven,
                [LineageId.Vaelun.Value] = Tr.FirstNight.SleepingBodyVaelun,
                [LineageId.Orveth.Value] = Tr.FirstNight.SleepingBodyOrveth,
                [LineageId.Caelith.Value] = Tr.FirstNight.SleepingBodyCaelith,
                [LineageId.Theryn.Value] = Tr.FirstNight.SleepingBodyTheryn,
            },
        };

    /// <summary>
    /// Whether each authored beat is spoken or narrated, declared per beat.
    /// </summary>
    /// <remarks>
    /// This was a <c>HashSet</c> of ids with one member in it and the criterion
    /// in a comment. Same fact, now stated where the beat is defined: five of the
    /// six bodies are narration written in the third person <em>about</em> the
    /// spirit — "el espíritu se detiene, sorprendido" — and one is the spirit
    /// talking. Which beats should be rewritten <em>as</em> speech is a narrative
    /// call over 48 keys, not this table's job; the table only stops the game
    /// from misattributing what is already written.
    /// </remarks>
    private static readonly IReadOnlyDictionary<string, DialogueVoice> Voices =
        new Dictionary<string, DialogueVoice>(StringComparer.Ordinal)
        {
            [ManifestedGreetingId] = DialogueVoice.Narration,
            [SpiritArrivedId] = DialogueVoice.Narration,
            [CampfireBuiltId] = DialogueVoice.Narration,
            [ShelterBuiltId] = DialogueVoice.Speech,
            [OtherLightToldId] = DialogueVoice.Narration,
            [SleepingId] = DialogueVoice.Narration,
        };

    /// <summary>The voice of <paramref name="nodeId"/>; narration when unknown.</summary>
    public static DialogueVoice VoiceFor(string nodeId) =>
        Voices.TryGetValue(nodeId, out DialogueVoice voice) ? voice : DialogueVoice.Narration;
}
