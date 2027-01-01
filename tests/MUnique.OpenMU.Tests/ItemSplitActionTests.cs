// <copyright file="ItemSplitActionTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.Views.Inventory;

/// <summary>
/// Tests the <see cref="ItemSplitAction"/>.
/// </summary>
[TestFixture]
public class ItemSplitActionTests
{
    private const byte SourceSlot = 12;

    /// <summary>
    /// Verifies that splitting to an explicit empty target slot decrements the source, clones metadata, places the new stack, and emits view notifications.
    /// </summary>
    [Test]
    public async Task ValidSplitUpdatesStacksAndNotifiesViewsAsync()
    {
        var player = await CreatePlayerAsync(0).ConfigureAwait(false);
        var jewelDef = CreateStackableDefinition();
        var source = CreateItem(jewelDef, 10, level: 2);
        source.ExpiresAt = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        await player.Inventory!.AddItemAsync(SourceSlot, source).ConfigureAwait(false);

        const byte targetSlot = 20;
        var success = await new ItemSplitAction().SplitItemAsync(player, ItemSplitAction.InventoryStorageId, SourceSlot, targetSlot, 4).ConfigureAwait(false);

        Assert.That(success, Is.True);
        Assert.That(source.Durability, Is.EqualTo(6));
        var created = player.Inventory.GetItem(targetSlot);
        Assert.That(created, Is.Not.Null);
        Assert.That(created!.Definition, Is.SameAs(jewelDef));
        Assert.That(created.Level, Is.EqualTo(2));
        Assert.That(created.ExpiresAt, Is.EqualTo(source.ExpiresAt));
        Assert.That(created.Durability, Is.EqualTo(4));

        Mock.Get(player.ViewPlugIns.GetPlugIn<IItemDurabilityChangedPlugIn>()!)
            .Verify(p => p.ItemDurabilityChangedAsync(source, false), Times.Once);
        Mock.Get(player.ViewPlugIns.GetPlugIn<IItemAppearPlugIn>()!)
            .Verify(p => p.ItemAppearAsync(created), Times.Once);
    }

    /// <summary>
    /// Verifies that auto-picking (<c>0xFF</c>) prefers the same section (main vs. extension).
    /// </summary>
    [Test]
    public async Task AutoPickPrefersSameSectionAsync()
    {
        var player = await CreatePlayerAsync(1).ConfigureAwait(false);
        var jewelDef = CreateStackableDefinition();

        // Source in extension section (76). Main slot 12 is empty, extension slot 77 is empty.
        var extSource = CreateItem(jewelDef, 10);
        await player.Inventory!.AddItemAsync(InventoryConstants.FirstExtensionItemSlotIndex, extSource).ConfigureAwait(false);

        var success = await new ItemSplitAction().SplitItemAsync(player, ItemSplitAction.InventoryStorageId, InventoryConstants.FirstExtensionItemSlotIndex, ItemSplitAction.AutoPickTargetSlot, 3).ConfigureAwait(false);

        Assert.That(success, Is.True);
        Assert.That(player.Inventory.GetItem((byte)(InventoryConstants.FirstExtensionItemSlotIndex + 1))?.Durability, Is.EqualTo(3));
        Assert.That(player.Inventory.GetItem(SourceSlot), Is.Null);
    }

    /// <summary>
    /// Verifies that auto-picking (<c>0xFF</c>) falls back to the other section when the source section is full.
    /// </summary>
    [Test]
    public async Task AutoPickFallsBackToOtherSectionWhenSourceSectionIsFullAsync()
    {
        var player = await CreatePlayerAsync(1).ConfigureAwait(false);
        var jewelDef = CreateStackableDefinition();
        var source = CreateItem(jewelDef, 10);
        await player.Inventory!.AddItemAsync(SourceSlot, source).ConfigureAwait(false);
        for (byte slot = (byte)(SourceSlot + 1); slot < InventoryConstants.FirstExtensionItemSlotIndex; slot++)
        {
            await player.Inventory.AddItemAsync(slot, CreateItem(jewelDef, 1)).ConfigureAwait(false);
        }

        var success = await new ItemSplitAction().SplitItemAsync(player, ItemSplitAction.InventoryStorageId, SourceSlot, ItemSplitAction.AutoPickTargetSlot, 3).ConfigureAwait(false);

        Assert.That(success, Is.True);
        Assert.That(source.Durability, Is.EqualTo(7));
        Assert.That(player.Inventory.GetItem(InventoryConstants.FirstExtensionItemSlotIndex)?.Durability, Is.EqualTo(3));
    }

    /// <summary>
    /// Verifies that splitting with <c>0xFF</c> fails cleanly when all inventory sections are full.
    /// </summary>
    [Test]
    public async Task FullBagRefusesSplitAsync()
    {
        var player = await CreatePlayerAsync(0).ConfigureAwait(false);
        var jewelDef = CreateStackableDefinition();
        var source = CreateItem(jewelDef, 10);
        await player.Inventory!.AddItemAsync(SourceSlot, source).ConfigureAwait(false);
        for (byte slot = (byte)(SourceSlot + 1); slot < InventoryConstants.FirstExtensionItemSlotIndex; slot++)
        {
            await player.Inventory.AddItemAsync(slot, CreateItem(jewelDef, 1)).ConfigureAwait(false);
        }

        var success = await new ItemSplitAction().SplitItemAsync(player, ItemSplitAction.InventoryStorageId, SourceSlot, ItemSplitAction.AutoPickTargetSlot, 3).ConfigureAwait(false);

        Assert.That(success, Is.False);
        Assert.That(source.Durability, Is.EqualTo(10));
        Mock.Get(player.ViewPlugIns.GetPlugIn<IItemAppearPlugIn>()!)
            .Verify(p => p.ItemAppearAsync(It.IsAny<Item>()), Times.Never);
    }

    /// <summary>
    /// Verifies that splitting is refused when a trade, crafting dialog, or inventory backup is active.
    /// </summary>
    [Test]
    public async Task RefusesSplitDuringTradeOrCraftingAsync()
    {
        var player = await CreatePlayerAsync(0).ConfigureAwait(false);
        var jewelDef = CreateStackableDefinition();
        var source = CreateItem(jewelDef, 10);
        await player.Inventory!.AddItemAsync(SourceSlot, source).ConfigureAwait(false);

        await player.PlayerState.TryAdvanceToAsync(PlayerState.NpcDialogOpened).ConfigureAwait(false);
        Assert.That(await new ItemSplitAction().SplitItemAsync(player, 0, SourceSlot, 13, 2).ConfigureAwait(false), Is.False);

        await player.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        player.BackupInventory = new BackupItemStorage(player.Inventory.ItemStorage);
        Assert.That(await new ItemSplitAction().SplitItemAsync(player, 0, SourceSlot, 13, 2).ConfigureAwait(false), Is.False);

        Assert.That(source.Durability, Is.EqualTo(10));
    }

    /// <summary>
    /// Verifies that invalid counts, non-stackable items, unsupported storage ids, and occupied/invalid target slots are rejected.
    /// </summary>
    /// <param name="storage">The storage id.</param>
    /// <param name="targetSlot">The target slot.</param>
    /// <param name="splitCount">The requested split count.</param>
    [TestCase((byte)1, (byte)13, (byte)2)]
    [TestCase((byte)0, (byte)13, (byte)0)]
    [TestCase((byte)0, (byte)13, (byte)10)]
    [TestCase((byte)0, (byte)13, (byte)15)]
    [TestCase((byte)0, (byte)12, (byte)2)]
    [TestCase((byte)0, (byte)11, (byte)2)]
    [TestCase((byte)0, (byte)76, (byte)2)]
    [TestCase((byte)0, (byte)14, (byte)2)]
    public async Task InvalidParametersRefuseSplitAsync(byte storage, byte targetSlot, byte splitCount)
    {
        var player = await CreatePlayerAsync(0).ConfigureAwait(false);
        var jewelDef = CreateStackableDefinition();
        var source = CreateItem(jewelDef, 10);
        await player.Inventory!.AddItemAsync(SourceSlot, source).ConfigureAwait(false);
        await player.Inventory.AddItemAsync(14, CreateItem(jewelDef, 1)).ConfigureAwait(false);

        var success = await new ItemSplitAction().SplitItemAsync(player, storage, SourceSlot, targetSlot, splitCount).ConfigureAwait(false);

        Assert.That(success, Is.False);
        Assert.That(source.Durability, Is.EqualTo(10));
    }

    /// <summary>
    /// Verifies that non-stackable items cannot be split.
    /// </summary>
    [Test]
    public async Task NonStackableItemRefusesSplitAsync()
    {
        var player = await CreatePlayerAsync(0).ConfigureAwait(false);
        var nonStackable = new ItemDefinition { Group = 14, Number = 13, Width = 1, Height = 1, Durability = 1 };
        var source = CreateItem(nonStackable, 5);
        await player.Inventory!.AddItemAsync(SourceSlot, source).ConfigureAwait(false);

        var success = await new ItemSplitAction().SplitItemAsync(player, 0, SourceSlot, 13, 2).ConfigureAwait(false);

        Assert.That(success, Is.False);
        Assert.That(source.Durability, Is.EqualTo(5));
    }

    /// <summary>
    /// Verifies that targeting a cell covered by another item's footprint fails without mutating the source stack.
    /// </summary>
    [Test]
    public async Task OccupiedFootprintRollsBackCleanlyAsync()
    {
        var player = await CreatePlayerAsync(0).ConfigureAwait(false);
        var jewelDef = CreateStackableDefinition();
        var source = CreateItem(jewelDef, 10);
        await player.Inventory!.AddItemAsync(SourceSlot, source).ConfigureAwait(false);
        var tallItem = CreateItem(new ItemDefinition { Width = 1, Height = 2, Durability = 1 }, 1);
        await player.Inventory.AddItemAsync(13, tallItem).ConfigureAwait(false);

        // Slot 21 is directly below slot 13 (13 + RowSize 8) and occupied by tallItem's footprint.
        var success = await new ItemSplitAction().SplitItemAsync(player, 0, SourceSlot, 21, 3).ConfigureAwait(false);

        Assert.That(success, Is.False);
        Assert.That(source.Durability, Is.EqualTo(10));
        Assert.That(player.Inventory.GetItem(21), Is.Null);
    }

    /// <summary>
    /// Verifies the frozen <c>C1 08 F3 71</c> packet handler metadata, valid dispatch, and malformed packet rejection.
    /// </summary>
    [Test]
    public async Task WireHandlerDispatchesValidPacketAndIgnoresMalformedAsync()
    {
        var handlerType = typeof(MUnique.OpenMU.GameServer.MessageHandler.Character.ItemSplitRequestHandlerPlugIn);
        var minClient = (MUnique.OpenMU.GameServer.MinimumClientAttribute)Attribute.GetCustomAttribute(handlerType, typeof(MUnique.OpenMU.GameServer.MinimumClientAttribute))!;
        Assert.That(minClient.Client, Is.EqualTo(new MUnique.OpenMU.Network.PlugIns.ClientVersion(106, 3, MUnique.OpenMU.Network.PlugIns.ClientLanguage.Invariant)));

        var groupAttr = (MUnique.OpenMU.GameServer.MessageHandler.BelongsToGroupAttribute)Attribute.GetCustomAttribute(handlerType, typeof(MUnique.OpenMU.GameServer.MessageHandler.BelongsToGroupAttribute))!;
        Assert.That(groupAttr.GroupKey, Is.EqualTo((byte)0xF3));

        var handler = new MUnique.OpenMU.GameServer.MessageHandler.Character.ItemSplitRequestHandlerPlugIn();
        Assert.That(handler.Key, Is.EqualTo((byte)0x71));

        var player = await CreatePlayerAsync(0).ConfigureAwait(false);
        var jewelDef = CreateStackableDefinition();
        var source = CreateItem(jewelDef, 10);
        await player.Inventory!.AddItemAsync(SourceSlot, source).ConfigureAwait(false);

        // Wrong length and wrong subcode must be ignored.
        await handler.HandlePacketAsync(player, new byte[] { 0xC1, 0x07, 0xF3, 0x71, 0x00, SourceSlot, 0xFF }).ConfigureAwait(false);
        await handler.HandlePacketAsync(player, new byte[] { 0xC1, 0x08, 0xF3, 0x72, 0x00, SourceSlot, 0xFF, 0x02 }).ConfigureAwait(false);
        Assert.That(source.Durability, Is.EqualTo(10));

        // Valid frozen 8-byte layout: C1 08 F3 71 [storage=0] [sourceSlot=12] [targetSlot=0xFF] [splitCount=4].
        await handler.HandlePacketAsync(player, new byte[] { 0xC1, 0x08, 0xF3, 0x71, 0x00, SourceSlot, 0xFF, 0x04 }).ConfigureAwait(false);
        Assert.That(source.Durability, Is.EqualTo(6));
        Assert.That(player.Inventory.GetItem((byte)(SourceSlot + 1))?.Durability, Is.EqualTo(4));
    }

    private static async ValueTask<Player> CreatePlayerAsync(byte inventoryExtensions)
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var player = new TestPlayer(gameContext);
        var character = PlayerTestHelper.CreateCharacter(gameContext);
        Mock.Get(character).Setup(c => c.WaitingItems).Returns(new List<WaitingItem>());
        character.InventoryExtensions = inventoryExtensions;
        await PlayerTestHelper.EnterWorldAsync(player, character).ConfigureAwait(false);
        return player;
    }

    private sealed class TestPlayer : Player
    {
        public TestPlayer(IGameContext gameContext)
            : base(gameContext)
        {
        }

        protected override MUnique.OpenMU.PlugIns.ICustomPlugInContainer<MUnique.OpenMU.GameLogic.Views.IViewPlugIn> CreateViewPlugInContainer()
        {
            return new MockViewPlugInContainer();
        }
    }

    private static ItemDefinition CreateStackableDefinition()
    {
        return new ItemDefinition { Group = 14, Number = 13, Width = 1, Height = 1, Durability = 255 };
    }

    private static Item CreateItem(ItemDefinition definition, double durability, byte level = 0)
    {
        var item = new Mock<Item>();
        item.SetupAllProperties();
        item.Setup(i => i.ItemOptions).Returns(new List<ItemOptionLink>());
        item.Setup(i => i.ItemSetGroups).Returns(new List<ItemOfItemSet>());
        item.Object.Definition = definition;
        item.Object.Durability = durability;
        item.Object.Level = level;
        return item.Object;
    }
}
