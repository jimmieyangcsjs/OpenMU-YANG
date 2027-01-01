// <copyright file="ComboStateMachineTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.Skills;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests <see cref="ComboStateMachine"/> using the Season 6 Blade Knight / Blade Master combo definition.
/// </summary>
[TestFixture]
public class ComboStateMachineTests
{
    private GameConfiguration _gameConfiguration = null!;

    /// <summary>
    /// Initializes the Season 6 game configuration.
    /// </summary>
    [OneTimeSetUp]
    public async Task SetUpAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.DataInitialization(contextProvider, NullLoggerFactory.Instance);
        await dataInitialization.CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        this._gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
    }

    /// <summary>
    /// Verifies that both Blade Knight and Blade Master can complete a combo finishing with Strike of Destruction.
    /// </summary>
    /// <param name="classNumber">The character class number.</param>
    [TestCase((byte)CharacterClassNumber.BladeKnight)]
    [TestCase((byte)CharacterClassNumber.BladeMaster)]
    public async Task StrikeOfDestructionCompletesComboAsStep3Async(byte classNumber)
    {
        var comboDefinition = this.GetComboDefinition(classNumber);
        var stateMachine = ComboStateMachine.Create(comboDefinition);
        var step1 = this.GetSkill(SkillNumber.Cyclone);
        var step2 = this.GetSkill(SkillNumber.DeathStab);
        var step3 = this.GetSkill(SkillNumber.StrikeofDestruction);

        Assert.That(await stateMachine.RegisterSkillAsync(step1).ConfigureAwait(false), Is.False);
        Assert.That(await stateMachine.RegisterSkillAsync(step2).ConfigureAwait(false), Is.False);
        Assert.That(await stateMachine.RegisterSkillAsync(step3).ConfigureAwait(false), Is.True);
        Assert.That(stateMachine.CurrentState, Is.SameAs(stateMachine.InitialState));
    }

    /// <summary>
    /// Verifies that master skill variants match their base combo steps via <see cref="MasterSkillExtensions.GetBaseSkill(Skill)"/>.
    /// </summary>
    [Test]
    public async Task MasterSkillVariantsCompleteComboViaBaseSkillAsync()
    {
        var comboDefinition = this.GetComboDefinition((byte)CharacterClassNumber.BladeMaster);
        var stateMachine = ComboStateMachine.Create(comboDefinition);
        var cycloneMaster = this.GetSkill(SkillNumber.CycloneStrengthener);
        var twistingSlashMaster = this.GetSkill(SkillNumber.TwistingSlashMastery);
        var strikeOfDestructionMaster = this.GetSkill(SkillNumber.StrikeofDestrStr);

        Assert.That(strikeOfDestructionMaster.GetBaseSkill(), Is.SameAs(this.GetSkill(SkillNumber.StrikeofDestruction)));
        Assert.That(await stateMachine.RegisterSkillAsync(cycloneMaster).ConfigureAwait(false), Is.False);
        Assert.That(await stateMachine.RegisterSkillAsync(twistingSlashMaster).ConfigureAwait(false), Is.False);
        Assert.That(await stateMachine.RegisterSkillAsync(strikeOfDestructionMaster).ConfigureAwait(false), Is.True);
    }

    /// <summary>
    /// Verifies that using Strike of Destruction as both step 2 and step 3 does not complete the combo.
    /// </summary>
    [Test]
    public async Task SameSkillCannotBeRepeatedForStep2AndStep3Async()
    {
        var comboDefinition = this.GetComboDefinition((byte)CharacterClassNumber.BladeKnight);
        var stateMachine = ComboStateMachine.Create(comboDefinition);
        var step1 = this.GetSkill(SkillNumber.Slash);
        var strike = this.GetSkill(SkillNumber.StrikeofDestruction);

        Assert.That(await stateMachine.RegisterSkillAsync(step1).ConfigureAwait(false), Is.False);
        Assert.That(await stateMachine.RegisterSkillAsync(strike).ConfigureAwait(false), Is.False);
        Assert.That(await stateMachine.RegisterSkillAsync(strike).ConfigureAwait(false), Is.False);
        Assert.That(stateMachine.CurrentState, Is.SameAs(stateMachine.InitialState));
    }

    /// <summary>
    /// Verifies that Strike of Destruction at step 2 can finish with another step 3 skill.
    /// </summary>
    [Test]
    public async Task StrikeOfDestructionAsStep2TransitionsToOtherStep3Async()
    {
        var comboDefinition = this.GetComboDefinition((byte)CharacterClassNumber.BladeMaster);
        var stateMachine = ComboStateMachine.Create(comboDefinition);

        Assert.That(await stateMachine.RegisterSkillAsync(this.GetSkill(SkillNumber.Uppercut)).ConfigureAwait(false), Is.False);
        Assert.That(await stateMachine.RegisterSkillAsync(this.GetSkill(SkillNumber.StrikeofDestrStr)).ConfigureAwait(false), Is.False);
        Assert.That(await stateMachine.RegisterSkillAsync(this.GetSkill(SkillNumber.RagefulBlow)).ConfigureAwait(false), Is.True);
    }

    /// <summary>
    /// Verifies the Season 6 timeout is 3 seconds and that exceeding <see cref="SkillComboDefinition.MaximumCompletionTime"/> resets the combo state.
    /// </summary>
    [Test]
    public async Task TimeoutResetsComboStateAsync()
    {
        var season6Combo = this.GetComboDefinition((byte)CharacterClassNumber.BladeKnight);
        Assert.That(season6Combo.MaximumCompletionTime, Is.EqualTo(TimeSpan.FromSeconds(3)));

        var step1 = this.GetSkill(SkillNumber.Cyclone);
        var step2 = this.GetSkill(SkillNumber.DeathStab);
        var step3 = this.GetSkill(SkillNumber.StrikeofDestruction);
        var shortTimeoutCombo = new Persistence.BasicModel.SkillComboDefinition
        {
            MaximumCompletionTime = TimeSpan.FromMilliseconds(50),
        };
        shortTimeoutCombo.Steps.Add(new Persistence.BasicModel.SkillComboStep { Skill = step1, Order = 1 });
        shortTimeoutCombo.Steps.Add(new Persistence.BasicModel.SkillComboStep { Skill = step2, Order = 2 });
        shortTimeoutCombo.Steps.Add(new Persistence.BasicModel.SkillComboStep { Skill = step3, Order = 3, IsFinalStep = true });

        var stateMachine = ComboStateMachine.Create(shortTimeoutCombo);
        Assert.That(await stateMachine.RegisterSkillAsync(step1).ConfigureAwait(false), Is.False);
        Assert.That(await stateMachine.RegisterSkillAsync(step2).ConfigureAwait(false), Is.False);

        await Task.Delay(TimeSpan.FromMilliseconds(80)).ConfigureAwait(false);

        Assert.That(await stateMachine.RegisterSkillAsync(step3).ConfigureAwait(false), Is.False);
        Assert.That(stateMachine.CurrentState, Is.SameAs(stateMachine.InitialState));
    }

    private SkillComboDefinition GetComboDefinition(byte classNumber)
    {
        var characterClass = this._gameConfiguration.CharacterClasses.Single(c => c.Number == classNumber);
        while (characterClass.ComboDefinition is null && characterClass.NextGenerationClass is not null)
        {
            break;
        }

        return characterClass.ComboDefinition
            ?? this._gameConfiguration.CharacterClasses.Single(c => c.NextGenerationClass == characterClass).ComboDefinition!;
    }

    private Skill GetSkill(SkillNumber skillNumber)
    {
        return this._gameConfiguration.Skills.Single(s => s.Number == (short)skillNumber);
    }
}
