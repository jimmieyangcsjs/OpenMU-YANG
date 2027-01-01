// <copyright file="StrikeOfDestructionComboStepDataTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.Skills;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests the addition of Strike of Destruction (#232) as Blade Knight combo step 3.
/// </summary>
[TestFixture]
internal class StrikeOfDestructionComboStepDataTest
{
    /// <summary>
    /// Verifies that a freshly initialized Season 6 database contains Strike of Destruction as combo step 3.
    /// </summary>
    [Test]
    public async Task NewDatabaseContainsStrikeOfDestructionStep3Async()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;

        AssertComboStep3(gameConfiguration);
    }

    /// <summary>
    /// Verifies that an existing database missing combo step 3 is repaired by the update plug-in.
    /// </summary>
    [Test]
    public async Task UpdateAddsMissingStep3Async()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        var combo = GetBladeKnightCombo(gameConfiguration);
        var step3 = combo.Steps.Single(s => s.Order == 3 && s.Skill?.Number == (short)SkillNumber.StrikeofDestruction);
        combo.Steps.Remove(step3);

        var update = new AddStrikeOfDestructionComboStepUpdatePlugIn();
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        AssertComboStep3(gameConfiguration);
    }

    /// <summary>
    /// Verifies that applying the update plug-in a second time changes nothing.
    /// </summary>
    [Test]
    public async Task UpdateIsIdempotentAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        var combo = GetBladeKnightCombo(gameConfiguration);
        var stepCountBefore = combo.Steps.Count;

        var update = new AddStrikeOfDestructionComboStepUpdatePlugIn();
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(combo.Steps.Count, Is.EqualTo(stepCountBefore));
        AssertComboStep3(gameConfiguration);
    }

    private static SkillComboDefinition GetBladeKnightCombo(GameConfiguration gameConfiguration)
    {
        return gameConfiguration.CharacterClasses
            .Single(c => c.Number == (byte)CharacterClassNumber.BladeKnight)
            .ComboDefinition!;
    }

    private static void AssertComboStep3(GameConfiguration gameConfiguration)
    {
        var combo = GetBladeKnightCombo(gameConfiguration);
        Assert.That(combo.MaximumCompletionTime, Is.EqualTo(TimeSpan.FromSeconds(3)));
        var step3Matches = combo.Steps
            .Where(s => s.Order == 3 && s.Skill?.Number == (short)SkillNumber.StrikeofDestruction)
            .ToList();
        Assert.That(step3Matches, Has.Count.EqualTo(1));
        Assert.That(step3Matches[0].IsFinalStep, Is.True);
    }

    private static async Task<(IContext Context, GameConfiguration GameConfiguration)> CreateSeason6ConfigurationAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory());
        await dataInitialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);

        var context = contextProvider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        return (context, gameConfiguration);
    }
}
