// <copyright file="ExperienceSealRulesTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.ForkSupport;
using MUnique.OpenMU.GameLogic.PlayerActions.ItemConsumeActions;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests for <see cref="ExperienceSealRules"/> and <see cref="SplitConsumableBuffSubTypesUpdatePlugIn"/>.
/// </summary>
[TestFixture]
public class ExperienceSealRulesTests
{
    private const int ItemSlot = 12;

    private GameConfiguration _gameConfiguration = null!;

    /// <summary>
    /// Creates the season 6 configuration once for all tests.
    /// </summary>
    [OneTimeSetUp]
    public async Task SetUpAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new Persistence.Initialization.VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory());
        await dataInitialization.CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        this._gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
    }

    /// <summary>
    /// Non-master characters can stack all normal seals and are blocked from using master seals without consuming the item.
    /// </summary>
    [Test]
    public async ValueTask NonMasterStacksNormalSealsAndCannotUseMasterSealsAsync()
    {
        var player = await this.CreatePlayerWithClassAsync(isMaster: false).ConfigureAwait(false);

        Assert.That(await this.ConsumeAsync(player, 13, 43).ConfigureAwait(false), Is.True);
        Assert.That(await this.ConsumeAsync(player, 13, 44).ConfigureAwait(false), Is.True);
        Assert.That(await this.ConsumeAsync(player, 13, 45).ConfigureAwait(false), Is.True);
        Assert.That(await this.ConsumeAsync(player, 13, 62).ConfigureAwait(false), Is.True);

        var masterItem = this.CreateItem(13, 93);
        await player.Inventory!.AddItemAsync(ItemSlot, masterItem).ConfigureAwait(false);
        var masterOk = await new ApplyMagicEffectConsumeHandlerPlugIn()
            .ConsumeItemAsync(player, masterItem, null, FruitUsage.Undefined)
            .ConfigureAwait(false);

        Assert.That(masterOk, Is.False);
        Assert.That(masterItem.Durability, Is.EqualTo(1));
        Assert.That(
            player.MagicEffectList.GetActiveEffectsSnapshot().Select(e => e.Definition.Number),
            Is.EquivalentTo(new short[] { 29, 30, 31, 87 }));
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowMessagePlugIn>()!)
            .Verify(v => v.ShowMessageAsync(It.Is<string>(s => s.Contains("大师职业")), MessageType.BlueNormal), Times.Once);
    }

    /// <summary>
    /// Master characters can stack master seals and are blocked from using normal seals without consuming the item.
    /// </summary>
    [Test]
    public async ValueTask MasterStacksMasterSealsAndCannotUseNormalSealsAsync()
    {
        var player = await this.CreatePlayerWithClassAsync(isMaster: true).ConfigureAwait(false);

        Assert.That(await this.ConsumeAsync(player, 13, 93).ConfigureAwait(false), Is.True);
        Assert.That(await this.ConsumeAsync(player, 13, 94).ConfigureAwait(false), Is.True);
        Assert.That(await this.ConsumeAsync(player, 13, 45).ConfigureAwait(false), Is.True);

        var normalItem = this.CreateItem(13, 44);
        await player.Inventory!.AddItemAsync(ItemSlot, normalItem).ConfigureAwait(false);
        var normalOk = await new ApplyMagicEffectConsumeHandlerPlugIn()
            .ConsumeItemAsync(player, normalItem, null, FruitUsage.Undefined)
            .ConfigureAwait(false);

        Assert.That(normalOk, Is.False);
        Assert.That(normalItem.Durability, Is.EqualTo(1));
        Assert.That(
            player.MagicEffectList.GetActiveEffectsSnapshot().Select(e => e.Definition.Number),
            Is.EquivalentTo(new short[] { 31, 101, 102 }));
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowMessagePlugIn>()!)
            .Verify(v => v.ShowMessageAsync(It.Is<string>(s => s.Contains("大师职业")), MessageType.BlueNormal), Times.Once);
    }

    /// <summary>
    /// Activating a master seal disposes all previously active normal seals (and vice versa).
    /// </summary>
    [Test]
    public async ValueTask CrossTierSealRemovesOppositeTierOnlyAsync()
    {
        var player = await this.CreatePlayerWithClassAsync(isMaster: false).ConfigureAwait(false);
        Assert.That(await this.ConsumeAsync(player, 13, 43).ConfigureAwait(false), Is.True);
        Assert.That(await this.ConsumeAsync(player, 13, 44).ConfigureAwait(false), Is.True);
        Assert.That(await this.ConsumeAsync(player, 14, 97).ConfigureAwait(false), Is.True);

        Mock.Get(player.SelectedCharacter!.CharacterClass!).SetupGet(c => c.IsMasterClass).Returns(true);
        Assert.That(await this.ConsumeAsync(player, 13, 93).ConfigureAwait(false), Is.True);

        var active = player.MagicEffectList.GetActiveEffectsSnapshot().Select(e => e.Definition.Number).ToList();
        Assert.That(active, Is.EquivalentTo(new short[] { 89, 101 }));
    }

    /// <summary>
    /// Scrolls, Jack O'Lantern buffs, Cherry Blossom buffs, and Elixirs stack freely together.
    /// </summary>
    [Test]
    public async ValueTask NonSealConsumableBuffsStackFreelyAsync()
    {
        var player = await this.CreatePlayerWithClassAsync(isMaster: false).ConfigureAwait(false);
        var items = new (byte Group, short Number)[]
        {
            (14, 97), (14, 98),
            (14, 46), (14, 47), (14, 48), (14, 49), (14, 50),
            (14, 85), (14, 86), (14, 87),
            (14, 78), (14, 79), (14, 80), (14, 81), (14, 82),
        };

        foreach (var (group, number) in items)
        {
            Assert.That(await this.ConsumeAsync(player, group, number).ConfigureAwait(false), Is.True, $"Failed consuming {group}/{number}");
        }

        Assert.That(player.MagicEffectList.GetActiveEffectsSnapshot(), Has.Count.EqualTo(items.Length));
    }

    /// <summary>
    /// SplitConsumableBuffSubTypesUpdatePlugIn assigns unique SubTypes idempotently.
    /// </summary>
    [Test]
    public async ValueTask SplitSubTypesUpdatePlugInIsIdempotentAndUniqueAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new Persistence.Initialization.VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory());
        await dataInitialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);
        using var context = provider.CreateNewContext();
        var config = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();

        foreach (var effect in config.MagicEffects.Where(e => SplitConsumableBuffSubTypesUpdatePlugIn.TargetSubTypes.ContainsKey(e.Number)))
        {
            effect.SubType = 24;
        }

        var update = new SplitConsumableBuffSubTypesUpdatePlugIn();
        await update.ApplyUpdateAsync(context, config).ConfigureAwait(false);
        await update.ApplyUpdateAsync(context, config).ConfigureAwait(false);

        var assigned = config.MagicEffects
            .Where(e => SplitConsumableBuffSubTypesUpdatePlugIn.TargetSubTypes.ContainsKey(e.Number))
            .ToList();
        Assert.That(assigned, Has.Count.EqualTo(SplitConsumableBuffSubTypesUpdatePlugIn.TargetSubTypes.Count));
        Assert.That(assigned.Select(e => e.SubType).Distinct().Count(), Is.EqualTo(assigned.Count));
        foreach (var effect in assigned)
        {
            Assert.That(effect.SubType, Is.EqualTo(SplitConsumableBuffSubTypesUpdatePlugIn.TargetSubTypes[effect.Number]));
        }
    }

    private Item CreateItem(byte group, short number)
    {
        return new Item
        {
            Definition = this._gameConfiguration.Items.Single(i => i.Group == group && i.Number == number),
            Durability = 1,
        };
    }

    private async ValueTask<Player> CreatePlayerWithClassAsync(bool isMaster)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        Mock.Get(player.SelectedCharacter!.CharacterClass!).SetupGet(c => c.IsMasterClass).Returns(isMaster);
        return player;
    }

    private async ValueTask<bool> ConsumeAsync(Player player, byte group, short number)
    {
        var item = this.CreateItem(group, number);
        await player.Inventory!.AddItemAsync(ItemSlot, item).ConfigureAwait(false);
        var ok = await new ApplyMagicEffectConsumeHandlerPlugIn()
            .ConsumeItemAsync(player, item, null, FruitUsage.Undefined)
            .ConfigureAwait(false);
        if (!ok)
        {
            await player.Inventory.RemoveItemAsync(item).ConfigureAwait(false);
        }

        return ok;
    }
}
