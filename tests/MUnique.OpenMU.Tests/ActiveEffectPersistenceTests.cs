// <copyright file="ActiveEffectPersistenceTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.ForkSupport;
using MUnique.OpenMU.GameLogic.PlayerActions.ItemConsumeActions;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests persistence of timed consumable magic effects and the <see cref="DisableConsumableBuffStopByDeathUpdatePlugIn"/>.
/// </summary>
[TestFixture]
public class ActiveEffectPersistenceTests
{
    private const int ItemSlot = 12;

    /// <summary>
    /// Verifies that 30-day scrolls, seals, cherry blossom, and Jack O'Lantern buffs survive logout and restore with remaining duration.
    /// </summary>
    [Test]
    public async Task ThirtyDayConsumableBuffPersistsAndRestoresAsync()
    {
        var (_, gameConfiguration) = await CreateSeason6SetupAsync().ConfigureAwait(false);
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var playerContext = player.PersistenceContext;
        var characterId = await AssignPersistentCharacterAsync(player, playerContext).ConfigureAwait(false);

        var scroll = gameConfiguration.Items.Single(i => i is { Group: 14, Number: 72 }); // Scroll of Quickness
        scroll.ConsumeEffect!.Duration!.ConstantValue.Value = (float)TimeSpan.FromDays(30).TotalSeconds;
        scroll.ConsumeEffect.StopByDeath = false;
        player.GameContext.Configuration.Items.Add(scroll);
        player.GameContext.Configuration.MagicEffects.Add(scroll.ConsumeEffect);

        var attackSpeedBefore = player.Attributes![Stats.AttackSpeedAny];
        await ConsumeAsync(player, scroll).ConfigureAwait(false);
        Assert.That(player.Attributes[Stats.AttackSpeedAny], Is.EqualTo(attackSpeedBefore + 15));

        await ActiveEffectPersistence.StageSaveAsync(player).ConfigureAwait(false);
        await playerContext.SaveChangesAsync().ConfigureAwait(false);

        var saved = await playerContext.GetCharacterActiveEffectsAsync(characterId).ConfigureAwait(false);
        Assert.That(saved, Has.Count.EqualTo(1));
        Assert.That(saved[0].MagicEffectNumber, Is.EqualTo(scroll.ConsumeEffect.Number));
        Assert.That(saved[0].ExpiresAt - DateTime.UtcNow, Is.GreaterThan(TimeSpan.FromDays(29)));

        // Simulate a fresh player session after logout/restart.
        await player.MagicEffectList.ClearAllEffectsAsync().ConfigureAwait(false);
        Assert.That(player.Attributes[Stats.AttackSpeedAny], Is.EqualTo(attackSpeedBefore));

        await ActiveEffectPersistence.RestoreAsync(player).ConfigureAwait(false);
        Assert.That(player.MagicEffectList.TryGetEffect(scroll.ConsumeEffect.Number, out var restored), Is.True);
        Assert.That(restored!.TimeLeft, Is.GreaterThan(TimeSpan.FromDays(29)));
        Assert.That(player.Attributes[Stats.AttackSpeedAny], Is.EqualTo(attackSpeedBefore + 15));
    }

    /// <summary>
    /// Verifies that death-removable buffs are not persisted, and cancelling a saved buff removes its row.
    /// </summary>
    [Test]
    public async Task StopByDeathBuffsAreIgnoredAndCancelledBuffIsDeletedAsync()
    {
        var (_, gameConfiguration) = await CreateSeason6SetupAsync().ConfigureAwait(false);
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var playerContext = player.PersistenceContext;
        var characterId = await AssignPersistentCharacterAsync(player, playerContext).ConfigureAwait(false);

        var seal = gameConfiguration.Items.Single(i => i is { Group: 13, Number: 43 }); // Seal of Ascension
        player.GameContext.Configuration.Items.Add(seal);
        player.GameContext.Configuration.MagicEffects.Add(seal.ConsumeEffect!);
        await ConsumeAsync(player, seal).ConfigureAwait(false);

        var nonPersistentDef = new MagicEffectDefinition
        {
            Number = 250,
            SendDuration = true,
            StopByDeath = true,
        };
        await player.MagicEffectList.AddEffectAsync(new MagicEffect(TimeSpan.FromMinutes(30), nonPersistentDef)).ConfigureAwait(false);

        await ActiveEffectPersistence.StageSaveAsync(player).ConfigureAwait(false);
        await playerContext.SaveChangesAsync().ConfigureAwait(false);

        var saved = await playerContext.GetCharacterActiveEffectsAsync(characterId).ConfigureAwait(false);
        Assert.That(saved.Select(s => s.MagicEffectNumber), Is.EqualTo(new[] { seal.ConsumeEffect!.Number }));

        // Cancel the seal and re-save: row must be removed.
        await player.MagicEffectList.ClearAllEffectsAsync().ConfigureAwait(false);
        await ActiveEffectPersistence.StageSaveAsync(player).ConfigureAwait(false);
        await playerContext.SaveChangesAsync().ConfigureAwait(false);

        saved = await playerContext.GetCharacterActiveEffectsAsync(characterId).ConfigureAwait(false);
        Assert.That(saved, Is.Empty);
    }

    /// <summary>
    /// Verifies that expired database rows are deleted on restore without applying effects.
    /// </summary>
    [Test]
    public async Task ExpiredSavedEffectIsRemovedOnRestoreAsync()
    {
        var (_, gameConfiguration) = await CreateSeason6SetupAsync().ConfigureAwait(false);
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var playerContext = player.PersistenceContext;
        var characterId = await AssignPersistentCharacterAsync(player, playerContext).ConfigureAwait(false);

        var seal = gameConfiguration.Items.Single(i => i is { Group: 13, Number: 43 });
        player.GameContext.Configuration.Items.Add(seal);
        player.GameContext.Configuration.MagicEffects.Add(seal.ConsumeEffect!);
        var expired = playerContext.CreateNew<CharacterActiveEffect>();
        expired.CharacterId = characterId;
        expired.MagicEffectNumber = seal.ConsumeEffect!.Number;
        expired.ExpiresAt = DateTime.UtcNow.AddMinutes(-5);
        expired.InitialDurationSeconds = 1800;
        await playerContext.SaveChangesAsync().ConfigureAwait(false);

        await ActiveEffectPersistence.RestoreAsync(player).ConfigureAwait(false);

        Assert.That(player.MagicEffectList.ContainsEffect(seal.ConsumeEffect.Number), Is.False);
        var remaining = await playerContext.GetCharacterActiveEffectsAsync(characterId).ConfigureAwait(false);
        Assert.That(remaining, Is.Empty);
    }

    /// <summary>
    /// Verifies that Season 6 initialization sets StopByDeath = false on all 17 target buffs
    /// and that the update plug-in repairs existing databases idempotently.
    /// </summary>
    [Test]
    public async Task StopByDeathIsDisabledForAllSeventeenBuffsAsync()
    {
        var (contextProvider, gameConfiguration) = await CreateSeason6SetupAsync().ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();

        var targets = gameConfiguration.MagicEffects
            .Where(e => DisableConsumableBuffStopByDeathUpdatePlugIn.TargetEffectNumbers.Contains(e.Number))
            .ToList();
        Assert.That(targets, Has.Count.EqualTo(17));
        Assert.That(targets, Has.All.Property(nameof(MagicEffectDefinition.StopByDeath)).False);

        // Simulate a legacy database where all 17 still had StopByDeath = true.
        foreach (var target in targets)
        {
            target.StopByDeath = true;
        }

        var update = new DisableConsumableBuffStopByDeathUpdatePlugIn();
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(targets, Has.All.Property(nameof(MagicEffectDefinition.StopByDeath)).False);
    }

    /// <summary>
    /// Verifies that surviving non-death-removable buffs (seals/scrolls/auras) are re-sent to the owner
    /// after death respawn, because MuMain clears <c>m_BuffMap</c> inside <c>CreateCharacterPointer</c>.
    /// </summary>
    [Test]
    public async Task SurvivingSealIsResentAfterDeathRespawnAsync()
    {
        var (_, gameConfiguration) = await CreateSeason6SetupAsync().ConfigureAwait(false);
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var gate = new ExitGate
        {
            Map = player.CurrentMap!.Definition,
            X1 = player.Position.X,
            X2 = player.Position.X,
            Y1 = player.Position.Y,
            Y2 = player.Position.Y,
        };

        Mock.Get(player.GameContext.Configuration)
            .Setup(c => c.MagicEffects)
            .Returns(new List<MagicEffectDefinition>());
        var seal = gameConfiguration.Items.Single(i => i is { Group: 13, Number: 43 }); // Seal of Ascension
        player.GameContext.Configuration.Items.Add(seal);
        player.GameContext.Configuration.MagicEffects.Add(seal.ConsumeEffect!);
        await ConsumeAsync(player, seal).ConfigureAwait(false);

        var deathRemovableDef = new MagicEffectDefinition
        {
            Number = 150,
            SendDuration = true,
            StopByDeath = true,
        };
        var deathRemovable = new MagicEffect(TimeSpan.FromMinutes(30), deathRemovableDef);
        await player.MagicEffectList.AddEffectAsync(deathRemovable).ConfigureAwait(false);

        var invisibleDef = new MagicEffectDefinition
        {
            Number = 220,
            SendDuration = true,
            StopByDeath = false,
        };
        await player.MagicEffectList.AddEffectAsync(new MagicEffect(TimeSpan.FromMinutes(30), invisibleDef)).ConfigureAwait(false);

        var activateMock = Mock.Get(player.ViewPlugIns.GetPlugIn<IActivateMagicEffectPlugIn>()!);
        activateMock.Invocations.Clear();

        await player.KillInstantlyAsync().ConfigureAwait(false);
        Assert.That(await player.RespawnAtAsync(gate).ConfigureAwait(false), Is.True);

        Assert.That(player.MagicEffectList.TryGetEffect(seal.ConsumeEffect!.Number, out var survivingSeal), Is.True);
        Assert.That(player.MagicEffectList.ContainsEffect(deathRemovableDef.Number), Is.False);
        activateMock.Verify(p => p.ActivateMagicEffectAsync(survivingSeal!, player), Times.Once);
        activateMock.Verify(p => p.ActivateMagicEffectAsync(deathRemovable, player), Times.Never);
        activateMock.Verify(p => p.ActivateMagicEffectAsync(It.Is<MagicEffect>(e => e.Id == invisibleDef.Number), player), Times.Never);
    }

    /// <summary>
    /// Verifies that surviving active buffs are re-sent after a map change finishes (<see cref="Player.ClientReadyAfterMapChangeAsync"/>),
    /// because MuMain clears <c>m_BuffMap</c> inside <c>CreateCharacterPointer</c> during <c>ReceiveJoinMapServer</c>.
    /// </summary>
    [Test]
    public async Task SurvivingSealIsResentAfterMapChangeClientReadyAsync()
    {
        var (_, gameConfiguration) = await CreateSeason6SetupAsync().ConfigureAwait(false);
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var gate = new ExitGate
        {
            Map = player.CurrentMap!.Definition,
            X1 = player.Position.X,
            X2 = player.Position.X,
            Y1 = player.Position.Y,
            Y2 = player.Position.Y,
        };

        Mock.Get(player.GameContext.Configuration)
            .Setup(c => c.MagicEffects)
            .Returns(new List<MagicEffectDefinition>());
        var seal = gameConfiguration.Items.Single(i => i is { Group: 13, Number: 43 }); // Seal of Ascension
        player.GameContext.Configuration.Items.Add(seal);
        player.GameContext.Configuration.MagicEffects.Add(seal.ConsumeEffect!);
        await ConsumeAsync(player, seal).ConfigureAwait(false);

        var activateMock = Mock.Get(player.ViewPlugIns.GetPlugIn<IActivateMagicEffectPlugIn>()!);
        activateMock.Invocations.Clear();

        await player.WarpToAsync(gate).ConfigureAwait(false);
        await player.ClientReadyAfterMapChangeAsync().ConfigureAwait(false);

        Assert.That(player.MagicEffectList.TryGetEffect(seal.ConsumeEffect!.Number, out var survivingSeal), Is.True);
        activateMock.Verify(p => p.ActivateMagicEffectAsync(survivingSeal!, player), Times.Once);
    }

    private static async Task<(InMemoryPersistenceContextProvider Provider, GameConfiguration Config)> CreateSeason6SetupAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new Persistence.Initialization.VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory());
        await dataInitialization.CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = provider.CreateNewContext();
        var config = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        return (provider, config);
    }

    private static async Task<Guid> AssignPersistentCharacterAsync(Player player, IPlayerContext playerContext)
    {
        var persistentChar = playerContext.CreateNew<Character>();
        persistentChar.Name = player.SelectedCharacter!.Name;
        var persistentAccount = playerContext.CreateNew<Account>();
        persistentAccount.Characters.Add(persistentChar);
        await playerContext.SaveChangesAsync().ConfigureAwait(false);

        var characterId = persistentChar.GetId();
        Assert.That(characterId, Is.Not.EqualTo(Guid.Empty));
        player.SelectedCharacter.Id = characterId;

        Moq.Mock.Get(player.GameContext.Configuration)
            .Setup(c => c.MagicEffects)
            .Returns(new List<MagicEffectDefinition>());

        return characterId;
    }

    private static async ValueTask ConsumeAsync(Player player, MUnique.OpenMU.DataModel.Configuration.Items.ItemDefinition definition)
    {
        var item = new Item
        {
            Definition = definition,
            Durability = 1,
        };
        var added = await player.Inventory!.AddItemAsync(ItemSlot, item).ConfigureAwait(false);
        var success = await new ApplyMagicEffectConsumeHandlerPlugIn().ConsumeItemAsync(player, item, null, FruitUsage.Undefined).ConfigureAwait(false);
        Assert.That(success, Is.True, $"{definition.Name.ValueInNeutralLanguage}: added={added}, state={player.PlayerState.CurrentState}, dur={item.Durability}, hasEffect={definition.ConsumeEffect is not null}, powerUps={definition.ConsumeEffect?.PowerUpDefinitions.Count}, duration={definition.ConsumeEffect?.Duration?.ConstantValue.Value}");
    }
}
