using System.Linq;
using System.Reflection;
using WorldofGoses.Domain;
using WorldofGoses.Persistence;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// The story's decisions are city state, recorded as ids and read by whoever
/// needs them (#97).
/// </summary>
/// <remarks>
/// The founder's onboarding is the conversation these tests use because it is
/// the one the game already has: eleven questions, answered by the player, whose
/// answers were being persisted inside the citizen's profile with nothing able
/// to read them. <c>TestHelpers.NewHeroWorld</c> builds a founder who never
/// answered anything, so these tests answer the questionnaire the way the game
/// does instead of asserting against a founder that skipped it.
/// </remarks>
public sealed class DecisionLedgerTests
{
    [Fact]
    public void TheFoundersAnswersAreRecordedWhenTheFounderIsCreated()
    {
        CityWorld world = NewAnsweredWorld();

        var recorded = world.Decisions.For(FounderNarrativeCatalog.ConversationId);

        // The count comes from the catalogue, never from a number written here.
        Assert.Equal(FounderNarrativeCatalog.Questions.Count, recorded.Count);
        foreach (FounderNarrativeQuestion question in FounderNarrativeCatalog.Questions)
        {
            string? answer = world.Decisions.AnswerFor(
                FounderNarrativeCatalog.ConversationId,
                question.Id);
            Assert.NotNull(answer);
            Assert.Contains(answer, question.Choices.Select(choice => choice.Id));
        }
    }

    /// <summary>
    /// Re-entering a conversation must not rewrite what was decided. The rule is
    /// the domain's, not a courtesy the UI does for it: a surface that forgets to
    /// hide a resolved branch cannot corrupt the story.
    /// </summary>
    [Fact]
    public void AnAnsweredDecisionIsNeverOverwritten()
    {
        CityWorld world = TestHelpers.NewHeroWorld();
        Assert.True(world.RecordDecision("spirit.trail", "follow", "yes"));

        Assert.False(world.RecordDecision("spirit.trail", "follow", "no"));

        Assert.Equal("yes", world.Decisions.AnswerFor("spirit.trail", "follow"));
        Assert.Single(world.Decisions.For("spirit.trail"));
    }

    [Fact]
    public void DecisionsSurviveSaveAndLoad()
    {
        CityWorld world = NewAnsweredWorld();
        Assert.True(world.RecordDecision("spirit.trail", "follow", "yes"));

        CityWorld restored = WorldPersistence.FromSave(WorldPersistence.Capture(world));

        Assert.Equal("yes", restored.Decisions.AnswerFor("spirit.trail", "follow"));
        Assert.Equal(
            world.Decisions.Records.Select(r => (r.ConversationId, r.DecisionId, r.AnswerId)),
            restored.Decisions.Records.Select(r => (r.ConversationId, r.DecisionId, r.AnswerId)));
    }

    /// <summary>
    /// A v44 save inherits the answers it was already carrying inside the
    /// founder's profile. The data existed; the migration only moves where it
    /// lives, which is what a migration is for.
    /// </summary>
    [Fact]
    public void MigrateV44ToV45_InheritsTheAnswersTheSaveAlreadyCarried()
    {
        WorldSave legacy = WorldPersistence.Capture(NewAnsweredWorld());
        legacy.Version = 44;
        legacy.Decisions.Clear();

        WorldSave migrated = WorldPersistence.MigrateV44ToV45(legacy);

        Assert.Equal(45, migrated.Version);
        Assert.Equal(FounderNarrativeCatalog.Questions.Count, migrated.Decisions.Count);
        Assert.All(
            migrated.Decisions,
            decision => Assert.Equal(FounderNarrativeCatalog.ConversationId, decision.ConversationId));
        WorldPersistence.Validate(WorldPersistence.MigrateToCurrent(migrated));
    }

    /// <summary>
    /// A city that answered nothing migrates to an empty ledger and loads. No
    /// decisions is a valid city, not a lossy one.
    /// </summary>
    [Fact]
    public void MigrateV44ToV45_ACityWithNoAnswersLoadsWithNoDecisions()
    {
        WorldSave legacy = WorldPersistence.Capture(TestHelpers.NewHeroWorld());
        legacy.Version = 44;
        legacy.Decisions.Clear();

        WorldSave migrated = WorldPersistence.MigrateV44ToV45(legacy);

        Assert.Empty(migrated.Decisions);
        Assert.Empty(WorldPersistence.FromSave(
            WorldPersistence.MigrateToCurrent(migrated)).Decisions.Records);
    }

    /// <summary>
    /// Why a later consequence needs no migration: the save holds what was asked
    /// and what was answered, and nothing about what either means. A boolean like
    /// <c>SpiritTrusted</c> in this shape would freeze one reading of an answer
    /// into every existing file.
    /// </summary>
    [Fact]
    public void TheSavedDecisionCarriesIdsAndNothingElse()
    {
        var stored = typeof(DecisionRecordSave)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(property => property.Name)
            .OrderBy(name => name, System.StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(new[] { "AnswerId", "ConversationId", "DecisionId", "Tick" }, stored);
        Assert.All(
            typeof(DecisionRecordSave).GetProperties(BindingFlags.Public | BindingFlags.Instance),
            property => Assert.True(
                property.PropertyType == typeof(string) || property.PropertyType == typeof(int),
                $"{property.Name} is {property.PropertyType.Name}: a decision is stored as ids, " +
                "so a bool or an enum here would be a conclusion frozen into every save."));
    }

    /// <summary>A founder who answered the questionnaire, the way the game builds one.</summary>
    private static CityWorld NewAnsweredWorld()
    {
        FounderOnboardingResult onboarding = FounderNarrativeScorer.Calculate(
            FounderNarrativeTests.CompleteWithFirstChoices());
        var world = new CityWorld();
        HeroCreationResult created = world.TryCreateHero(new HeroCreationRequest(
            "Aster",
            CitizenProfile.CreateFounder(onboarding, GenderId.Masculine),
            GenderId.Masculine,
            onboarding));
        Assert.True(created.IsSuccess, created.Outcome.ToString());
        return world;
    }
}
