// <copyright file="ItemStackingSafetyTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions.ItemConsumeActions;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests full-chain stacking safety for consumption, full-bag pickup, and per-piece pricing.
/// </summary>
[TestFixture]
public class ItemStackingSafetyTests
{
    /// <summary>
    /// Verifies that consuming 1 jewel from a stack of 5 decrements durability to 4 and notifies durability change without deleting the stack.
    /// </summary>
    [Test]
    public async Task ConsumingOneJewelFromStackDecrementsAndNotifiesAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.GameContext.PlugInManager.RegisterPlugIn<IItemConsumeHandlerPlugIn, BlessJewelConsumeHandlerPlugIn>();
        var blessDef = new ItemDefinition { Group = 14, Number = 13, Width = 1, Height = 1, Durability = 255 };
        var jewel = CreateItem(blessDef, 5);
        var weaponDef = new Persistence.BasicModel.ItemDefinition { Group = 0, Number = 0, Width = 1, Height = 2, Durability = 20, MaximumItemLevel = 15, ItemSlot = new Persistence.BasicModel.ItemSlotType { ItemSlots = { InventoryConstants.LeftHandSlot } } };
        var weapon = CreateItem(weaponDef, 20);
        await player.Inventory!.AddItemAsync(12, jewel).ConfigureAwait(false);
        await player.Inventory.AddItemAsync(13, weapon).ConfigureAwait(false);

        await new ItemConsumeAction().HandleConsumeRequestAsync(player, 12, 13, FruitUsage.Undefined).ConfigureAwait(false);

        Assert.That(jewel.Durability, Is.EqualTo(4));
        Assert.That(weapon.Level, Is.EqualTo(1));
        Assert.That(player.Inventory.GetItem(12), Is.SameAs(jewel));
        Mock.Get(player.ViewPlugIns.GetPlugIn<IItemDurabilityChangedPlugIn>()!)
            .Verify(p => p.ItemDurabilityChangedAsync(jewel, true), Times.Once);
        Mock.Get(player.ViewPlugIns.GetPlugIn<IItemRemovedPlugIn>()!)
            .Verify(p => p.RemoveItemAsync(It.IsAny<byte>()), Times.Never);
    }

    /// <summary>
    /// Verifies that picking up a dropped jewel into a completely full inventory succeeds when an existing partial stack can absorb it.
    /// </summary>
    [Test]
    public async Task PickupIntoFullBagStacksOntoPartialStackAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var blessDef = new ItemDefinition { Group = 14, Number = 13, Width = 1, Height = 1, Durability = 255 };
        var partialStack = CreateItem(blessDef, 50);
        await player.Inventory!.AddItemAsync(12, partialStack).ConfigureAwait(false);
        for (byte slot = 13; slot < InventoryConstants.FirstExtensionItemSlotIndex; slot++)
        {
            await player.Inventory.AddItemAsync(slot, CreateItem(new ItemDefinition { Group = 14, Number = 14, Width = 1, Height = 1, Durability = 255 }, 255)).ConfigureAwait(false);
        }

        Assert.That(player.Inventory.CheckInvSpace(CreateItem(blessDef, 1)), Is.Null);
        var dropped = new DroppedItem(CreateItem(blessDef, 1), player.Position, player.CurrentMap!, null, null);
        await player.CurrentMap!.AddAsync(dropped).ConfigureAwait(false);

        await new PickupItemAction().PickupItemAsync(player, dropped.Id).ConfigureAwait(false);

        Assert.That(partialStack.Durability, Is.EqualTo(51));
        Mock.Get(player.ViewPlugIns.GetPlugIn<IItemPickUpFailedPlugIn>()!)
            .Verify(p => p.ItemPickUpFailedAsync(ItemPickFailReason.ItemStacked), Times.Once);
        Mock.Get(player.ViewPlugIns.GetPlugIn<IItemDurabilityChangedPlugIn>()!)
            .Verify(p => p.ItemDurabilityChangedAsync(partialStack, false), Times.Once);
    }

    /// <summary>
    /// Verifies that jewel buying and selling prices scale accurately by stack size and clamp at maximum price.
    /// </summary>
    [Test]
    public async Task JewelStackPriceScalesPerPieceAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        await new MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.DataInitialization(contextProvider, NullLoggerFactory.Instance)
            .CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var calculator = new ItemPriceCalculator(gameConfiguration);

        var blessDef = gameConfiguration.Items.Single(i => i.Group == 14 && i.Number == 13);
        var blessStack = CreateItem(blessDef, 10);
        Assert.That(calculator.CalculateFinalBuyingPrice(blessStack), Is.EqualTo(90_000_000));
        Assert.That(calculator.CalculateSellingPrice(blessStack, blessStack.Durability()), Is.EqualTo(30_000_000));

        var guardianDef = gameConfiguration.Items.Single(i => i.Group == 14 && i.Number == 31);
        var largeGuardianStack = CreateItem(guardianDef, 100);
        Assert.That(calculator.CalculateFinalBuyingPrice(largeGuardianStack), Is.EqualTo(3_000_000_000));
        Assert.That(calculator.CalculateSellingPrice(largeGuardianStack, largeGuardianStack.Durability()), Is.EqualTo(1_000_000_000));
    }

    private static Item CreateItem(ItemDefinition definition, double durability)
    {
        var item = new Mock<Item>();
        item.SetupAllProperties();
        item.Setup(i => i.ItemOptions).Returns(new List<ItemOptionLink>());
        item.Setup(i => i.ItemSetGroups).Returns(new List<ItemOfItemSet>());
        item.Object.Definition = definition;
        item.Object.Durability = durability;
        return item.Object;
    }
}
