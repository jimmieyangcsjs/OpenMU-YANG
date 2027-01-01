// <copyright file="ItemStackActionTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;

/// <summary>
/// Tests the <see cref="ItemStackAction"/>.
/// </summary>
[TestFixture]
public class ItemStackActionTests
{
    private const byte StackSlot = 12;
    private const int Fee = 1_000_000;

    /// <summary>
    /// Verifies that the fee isn't charged when the inventory has no space for the dismantled jewels.
    /// </summary>
    [Test]
    public async Task DismantlingWithoutSpaceIsFreeAsync()
    {
        var (player, stack, single) = await CreatePlayerWithStackAsync().ConfigureAwait(false);
        player.Money = Fee;
        foreach (var slot in player.Inventory!.FreeSlots.Skip(9).ToList())
        {
            await player.Inventory.AddItemAsync(slot, CreateItem(single)).ConfigureAwait(false);
        }

        await new ItemStackAction().UnstackItemsAsync(player, 0, StackSlot).ConfigureAwait(false);

        Assert.That(player.Money, Is.EqualTo(Fee));
        Assert.That(player.Inventory.GetItem(StackSlot), Is.SameAs(stack));
    }

    /// <summary>
    /// Verifies that nothing is dismantled when the player can't pay the fee.
    /// </summary>
    [Test]
    public async Task DismantlingWithoutMoneyIsRefusedAsync()
    {
        var (player, stack, _) = await CreatePlayerWithStackAsync().ConfigureAwait(false);
        player.Money = Fee - 1;

        await new ItemStackAction().UnstackItemsAsync(player, 0, StackSlot).ConfigureAwait(false);

        Assert.That(player.Money, Is.EqualTo(Fee - 1));
        Assert.That(player.Inventory!.Items.Single(), Is.SameAs(stack));
    }

    /// <summary>
    /// Verifies that the fee is charged when the stack is dismantled into its jewels.
    /// </summary>
    [Test]
    public async Task DismantlingCostsTheFeeAsync()
    {
        var (player, stack, single) = await CreatePlayerWithStackAsync().ConfigureAwait(false);
        player.Money = Fee + 1;

        await new ItemStackAction().UnstackItemsAsync(player, 0, StackSlot).ConfigureAwait(false);

        Assert.That(player.Money, Is.EqualTo(1));
        Assert.That(player.Inventory!.Items, Does.Not.Contain(stack));
        Assert.That(player.Inventory.Items.Count(item => item.Definition == single), Is.EqualTo(10));
    }

    /// <summary>
    /// Verifies that Lahap packs 30 jewels out of a single stacked jewel without deleting the remainder.
    /// </summary>
    [Test]
    public async Task PackingFromStackedJewelDeductsDurabilityAsync()
    {
        var (player, single, mixed) = await CreatePlayerForPackingAsync().ConfigureAwait(false);
        var stack = CreateItem(single);
        stack.Durability = 50;
        await player.Inventory!.AddItemAsync(StackSlot, stack).ConfigureAwait(false);
        player.Money = 1_500_000;

        await new ItemStackAction().StackItemsAsync(player, 0, 30).ConfigureAwait(false);

        Assert.That(player.Money, Is.EqualTo(0));
        Assert.That(stack.Durability, Is.EqualTo(20));
        var packed = player.Inventory.Items.Single(i => i.Definition == mixed);
        Assert.That(packed.Level, Is.EqualTo(2));
        Assert.That(packed.Durability, Is.EqualTo(1));
        Mock.Get(player.ViewPlugIns.GetPlugIn<MUnique.OpenMU.GameLogic.Views.Inventory.IItemDurabilityChangedPlugIn>()!)
            .Verify(p => p.ItemDurabilityChangedAsync(stack, false), Times.Once);
        Mock.Get(player.ViewPlugIns.GetPlugIn<MUnique.OpenMU.GameLogic.Views.Inventory.IItemAppearPlugIn>()!)
            .Verify(p => p.ItemAppearAsync(packed), Times.Once);
    }

    /// <summary>
    /// Verifies that Lahap sums and deducts across multiple partial stacks, removing depleted stacks and updating the partially consumed one.
    /// </summary>
    [Test]
    public async Task PackingAcrossMultipleStacksRemovesDepletedAndUpdatesPartialAsync()
    {
        var (player, single, mixed) = await CreatePlayerForPackingAsync().ConfigureAwait(false);
        var small1 = CreateItem(single);
        small1.Durability = 1;
        var small2 = CreateItem(single);
        small2.Durability = 4;
        var larger = CreateItem(single);
        larger.Durability = 10;
        await player.Inventory!.AddItemAsync(12, small1).ConfigureAwait(false);
        await player.Inventory.AddItemAsync(13, small2).ConfigureAwait(false);
        await player.Inventory.AddItemAsync(14, larger).ConfigureAwait(false);
        player.Money = 500_000;

        await new ItemStackAction().StackItemsAsync(player, 0, 10).ConfigureAwait(false);

        Assert.That(player.Inventory.Items, Does.Not.Contain(small1));
        Assert.That(player.Inventory.Items, Does.Not.Contain(small2));
        Assert.That(larger.Durability, Is.EqualTo(5));
        Assert.That(player.Inventory.Items.Single(i => i.Definition == mixed).Level, Is.EqualTo(0));
        Mock.Get(player.ViewPlugIns.GetPlugIn<MUnique.OpenMU.GameLogic.Views.Inventory.IItemRemovedPlugIn>()!)
            .Verify(p => p.RemoveItemAsync(12), Times.Once);
        Mock.Get(player.ViewPlugIns.GetPlugIn<MUnique.OpenMU.GameLogic.Views.Inventory.IItemRemovedPlugIn>()!)
            .Verify(p => p.RemoveItemAsync(13), Times.Once);
        Mock.Get(player.ViewPlugIns.GetPlugIn<MUnique.OpenMU.GameLogic.Views.Inventory.IItemDurabilityChangedPlugIn>()!)
            .Verify(p => p.ItemDurabilityChangedAsync(larger, false), Times.Once);
    }

    /// <summary>
    /// Verifies that Lahap refuses to pack when no inventory slot would be free after deducting from a partial stack.
    /// </summary>
    [Test]
    public async Task PackingFromFullBagWithoutDepletingStackIsRefusedAsync()
    {
        var (player, single, mixed) = await CreatePlayerForPackingAsync().ConfigureAwait(false);
        var stack = CreateItem(single);
        stack.Durability = 50;
        await player.Inventory!.AddItemAsync(StackSlot, stack).ConfigureAwait(false);
        var blocker = new ItemDefinition { Width = 1, Height = 1, Durability = 1 };
        for (byte slot = (byte)(StackSlot + 1); slot < MUnique.OpenMU.DataModel.InventoryConstants.FirstExtensionItemSlotIndex; slot++)
        {
            await player.Inventory.AddItemAsync(slot, CreateItem(blocker)).ConfigureAwait(false);
        }

        player.Money = 500_000;
        await new ItemStackAction().StackItemsAsync(player, 0, 10).ConfigureAwait(false);

        Assert.That(player.Money, Is.EqualTo(500_000));
        Assert.That(stack.Durability, Is.EqualTo(50));
        Assert.That(player.Inventory.Items.Any(i => i.Definition == mixed), Is.False);
    }

    private static async ValueTask<(Player Player, ItemDefinition Single, ItemDefinition Mixed)> CreatePlayerForPackingAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var single = new ItemDefinition { Group = 14, Number = 13, Width = 1, Height = 1, Durability = 255 };
        var mixed = new ItemDefinition { Group = 12, Number = 30, Width = 1, Height = 1, Durability = 1 };
        var mix = new JewelMix { Number = 0, SingleJewel = single, MixedJewel = mixed };
        Mock.Get(player.GameContext.Configuration).Setup(c => c.JewelMixes).Returns(new List<JewelMix> { mix });
        player.GameContext.Configuration.MaximumInventoryMoney = int.MaxValue;
        player.OpenedNpc = new Mock<NonPlayerCharacter>(new MonsterSpawnArea(), new MonsterDefinition { NpcWindow = NpcWindow.Lahap }, player.CurrentMap!).Object;
        return (player, single, mixed);
    }

    private static async ValueTask<(Player Player, Item Stack, ItemDefinition Single)> CreatePlayerWithStackAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var single = new ItemDefinition { Width = 1, Height = 1, Durability = 1 };
        var mixed = new ItemDefinition { Width = 1, Height = 1, Durability = 1 };
        var mix = new JewelMix { Number = 0, SingleJewel = single, MixedJewel = mixed };
        Mock.Get(player.GameContext.Configuration).Setup(c => c.JewelMixes).Returns(new List<JewelMix> { mix });
        player.GameContext.Configuration.MaximumInventoryMoney = int.MaxValue;
        player.OpenedNpc = new Mock<NonPlayerCharacter>(new MonsterSpawnArea(), new MonsterDefinition { NpcWindow = NpcWindow.Lahap }, player.CurrentMap!).Object;

        var stack = CreateItem(mixed);
        await player.Inventory!.AddItemAsync(StackSlot, stack).ConfigureAwait(false);
        return (player, stack, single);
    }

    private static Item CreateItem(ItemDefinition definition)
    {
        var item = new Mock<Item>();
        item.SetupAllProperties();
        item.Setup(i => i.ItemOptions).Returns(new List<ItemOptionLink>());
        item.Setup(i => i.ItemSetGroups).Returns(new List<ItemOfItemSet>());
        item.Object.Definition = definition;
        item.Object.Durability = 1;
        return item.Object;
    }
}
