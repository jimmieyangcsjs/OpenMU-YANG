// <copyright file="ItemSplitAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

using MUnique.OpenMU.GameLogic.Views.Inventory;

/// <summary>
/// Action to split a stackable item inside the player's inventory into two stacks.
/// </summary>
public class ItemSplitAction
{
    /// <summary>
    /// The storage id representing the player's inventory in the split protocol.
    /// </summary>
    public const byte InventoryStorageId = 0;

    /// <summary>
    /// The sentinel target slot requesting automatic selection of the first empty slot, preferring the source section.
    /// </summary>
    public const byte AutoPickTargetSlot = 0xFF;

    /// <summary>
    /// Splits <paramref name="splitCount"/> pieces off the stack at <paramref name="sourceSlot"/> into <paramref name="targetSlot"/>.
    /// </summary>
    /// <param name="player">The player performing the split.</param>
    /// <param name="storage">The storage identifier (only <see cref="InventoryStorageId"/> is supported).</param>
    /// <param name="sourceSlot">The source inventory slot index (12..203).</param>
    /// <param name="targetSlot">The destination inventory slot index, or <see cref="AutoPickTargetSlot"/> for automatic selection.</param>
    /// <param name="splitCount">The number of pieces to move to the new stack (<c>1..item.Durability - 1</c>).</param>
    /// <returns><c>true</c> if the stack was split; otherwise, <c>false</c>.</returns>
    public async ValueTask<bool> SplitItemAsync(Player player, byte storage, byte sourceSlot, byte targetSlot, byte splitCount)
    {
        if (storage != InventoryStorageId)
        {
            return false;
        }

        // Only allow inventory mutation when no trade, crafting dialog, or inventory backup transaction is active.
        // Player.IsVaultLocked only guards the vault storage and remains true while exploring with a PIN-protected vault.
        if (player.PlayerState.CurrentState != PlayerState.EnteredWorld
            || player.TradeSession is { HasEnded: false }
            || player.BackupInventory is not null
            || player.Inventory is not { } inventory)
        {
            return false;
        }

        var lastInventorySlot = GetLastInventorySlot(player);
        if (sourceSlot < InventoryConstants.EquippableSlotsCount || sourceSlot > lastInventorySlot)
        {
            return false;
        }

        if (inventory.GetItem(sourceSlot) is not { } sourceItem || sourceItem.Definition is null)
        {
            return false;
        }

        if (!sourceItem.IsStackable())
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.ItemCannotBeSplit)).ConfigureAwait(false);
            return false;
        }

        var currentCount = sourceItem.Durability();
        if (splitCount == 0 || splitCount >= currentCount)
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.InvalidItemSplitCount)).ConfigureAwait(false);
            return false;
        }

        byte resolvedTargetSlot;
        if (targetSlot == AutoPickTargetSlot)
        {
            if (TryAutoPickTargetSlot(inventory, sourceSlot) is not { } autoSlot)
            {
                await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.InventoryNotEnoughSpace)).ConfigureAwait(false);
                return false;
            }

            resolvedTargetSlot = autoSlot;
        }
        else
        {
            if (targetSlot < InventoryConstants.EquippableSlotsCount
                || targetSlot > lastInventorySlot
                || targetSlot == sourceSlot
                || inventory.GetItem(targetSlot) is not null)
            {
                return false;
            }

            resolvedTargetSlot = targetSlot;
        }

        var newItem = player.PersistenceContext.CreateNew<Item>();
        newItem.AssignValues(sourceItem);
        newItem.Durability = splitCount;

        sourceItem.Durability -= splitCount;
        bool added;
        try
        {
            added = await inventory.AddItemAsync(resolvedTargetSlot, newItem).ConfigureAwait(false);
        }
        catch
        {
            sourceItem.Durability += splitCount;
            player.PersistenceContext.Detach(newItem);
            throw;
        }

        if (!added)
        {
            sourceItem.Durability += splitCount;
            player.PersistenceContext.Detach(newItem);
            return false;
        }

        await player.InvokeViewPlugInAsync<IItemDurabilityChangedPlugIn>(p => p.ItemDurabilityChangedAsync(sourceItem, false)).ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<IItemAppearPlugIn>(p => p.ItemAppearAsync(newItem)).ConfigureAwait(false);
        return true;
    }

    private static byte GetLastInventorySlot(Player player)
    {
        var maxInventorySize = InventoryConstants.EquippableSlotsCount + player.InventorySize;
        var cappedEnd = Math.Min(maxInventorySize, InventoryConstants.FirstStoreItemSlotIndex);
        return (byte)(cappedEnd - 1);
    }

    private static byte? TryAutoPickTargetSlot(IInventoryStorage inventory, byte sourceSlot)
    {
        var sourceInMainSection = sourceSlot < InventoryConstants.FirstExtensionItemSlotIndex;
        byte? fallbackSlot = null;
        foreach (var freeSlot in inventory.FreeSlots)
        {
            if (freeSlot == sourceSlot)
            {
                continue;
            }

            var candidateInMainSection = freeSlot < InventoryConstants.FirstExtensionItemSlotIndex;
            if (candidateInMainSection == sourceInMainSection)
            {
                return freeSlot;
            }

            fallbackSlot ??= freeSlot;
        }

        return fallbackSlot;
    }
}
