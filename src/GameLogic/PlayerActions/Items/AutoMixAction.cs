// <copyright file="AutoMixAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

using System.Runtime.CompilerServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.GameLogic.CastleSiege;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.GameLogic.Views.NPC;
using Nito.AsyncEx;

/// <summary>
/// Handles authoritative crafting formula preview requests (<c>F3 74</c>) and atomic auto-mix
/// executions (<c>F3 72</c>) using stacked materials across the main and extended inventory.
/// </summary>
public sealed class AutoMixAction
{
    /// <summary>
    /// Sentinel slot value instructing <c>F3 74</c> / <c>F3 72</c> to inspect or execute against
    /// the player's current Chaos Machine temporary storage directly.
    /// </summary>
    public const byte TemporaryStorageSentinelSlot = 0xFE;

    /// <summary>
    /// Maximum number of explicit slots accepted in <c>F3 74</c> and <c>F3 72</c>.
    /// </summary>
    public const int MaximumSelectedSlots = 16;

    /// <summary>
    /// Maximum Talisman of Luck count accepted in <c>F3 74</c> and <c>F3 72</c>.
    /// </summary>
    public const byte MaximumTalismanOfLuckCount = 10;

    private static readonly ConditionalWeakTable<Player, AsyncLock> PlayerLocks = new();

    private readonly ItemCraftAction _craftAction = new();
    private readonly CastleSiegeTaxProvider _taxProvider = new();

    /// <summary>
    /// Computes the authoritative formula breakdown for a preview request (<c>F3 74</c>) without mutating
    /// any inventory or crafting storage state, and sends <c>F3 73</c> to the player.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="mixNumber">The requested recipe number (0 with <c>0xFE</c> auto-detects from temporary storage).</param>
    /// <param name="talismanOfLuckCount">The requested Talisman of Luck count (0 to 10).</param>
    /// <param name="useChaosAssemblyTalisman">Whether a Talisman of Chaos Assembly should be included.</param>
    /// <param name="selectedSlots">The explicitly selected inventory slots, or a single <c>0xFE</c> byte to inspect temporary storage.</param>
    /// <returns>The computed formula breakdown.</returns>
    public async ValueTask<CraftingRateBreakdown> PreviewFormulaAsync(
        Player player,
        ushort mixNumber,
        byte talismanOfLuckCount,
        bool useChaosAssemblyTalisman,
        ReadOnlyMemory<byte> selectedSlots)
    {
        var playerLock = PlayerLocks.GetOrCreateValue(player);
        using (await playerLock.LockAsync().ConfigureAwait(false))
        {
            var breakdown = await this.ComputeBreakdownAsync(
                player,
                mixNumber,
                talismanOfLuckCount,
                useChaosAssemblyTalisman,
                selectedSlots).ConfigureAwait(false);

            await player.InvokeViewPlugInAsync<IShowCraftingFormulaPreviewPlugIn>(
                p => p.ShowCraftingFormulaPreviewAsync(breakdown)).ConfigureAwait(false);
            return breakdown;
        }
    }

    /// <summary>
    /// Executes an atomic auto-mix (<c>F3 72</c>): validates NPC ownership and selected slots,
    /// deducts exact counts from stacked jewels/materials across the main and extended inventory,
    /// executes the crafting with full rollback on pre-roll failure, places results in inventory
    /// (falling back to temporary storage when full), and emits standard result, item updates, and refreshed <c>F3 73</c>.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="mixNumber">The requested recipe number.</param>
    /// <param name="socketSlot">The target socket slot index for socket mount/remove recipes.</param>
    /// <param name="talismanOfLuckCount">The requested Talisman of Luck count (0 to 10).</param>
    /// <param name="useChaosAssemblyTalisman">Whether to consume one Talisman of Chaos Assembly.</param>
    /// <param name="selectedSlots">The explicitly selected inventory slots, or a single <c>0xFE</c> byte to mix temporary storage directly.</param>
    /// <returns>The resulting <see cref="CraftingResult"/> and optional primary result item.</returns>
    public async ValueTask<(CraftingResult Result, Item? Item)> ExecuteAutoMixAsync(
        Player player,
        ushort mixNumber,
        byte socketSlot,
        byte talismanOfLuckCount,
        bool useChaosAssemblyTalisman,
        ReadOnlyMemory<byte> selectedSlots)
    {
        var playerLock = PlayerLocks.GetOrCreateValue(player);
        using (await playerLock.LockAsync().ConfigureAwait(false))
        {
            if (player.PlayerState.CurrentState != PlayerState.NpcDialogOpened
                || player.OpenedNpc?.Definition is not { } npcDefinition
                || player.Inventory is not { } inventory
                || player.TemporaryStorage is not { } temporaryStorage
                || player.TradingPartner is not null)
            {
                await player.InvokeViewPlugInAsync<IShowItemCraftingResultPlugIn>(p => p.ShowResultAsync(CraftingResult.IncorrectMixItems, null)).ConfigureAwait(false);
                await this.EmitRefreshedPreviewAsync(player, mixNumber, talismanOfLuckCount, useChaosAssemblyTalisman, selectedSlots).ConfigureAwait(false);
                return (CraftingResult.IncorrectMixItems, null);
            }

            if (selectedSlots.Length > MaximumSelectedSlots || talismanOfLuckCount > MaximumTalismanOfLuckCount)
            {
                await player.InvokeViewPlugInAsync<IShowItemCraftingResultPlugIn>(p => p.ShowResultAsync(CraftingResult.IncorrectMixItems, null)).ConfigureAwait(false);
                await this.EmitRefreshedPreviewAsync(player, mixNumber, talismanOfLuckCount, useChaosAssemblyTalisman, ReadOnlyMemory<byte>.Empty).ConfigureAwait(false);
                return (CraftingResult.IncorrectMixItems, null);
            }

            // Support direct TemporaryStorage execution when the client explicitly passes sentinel 0xFE.
            if (selectedSlots.Length == 1 && selectedSlots.Span[0] == TemporaryStorageSentinelSlot)
            {
                return await this._craftAction.MixItemsCoreAsync(player, (short)mixNumber, socketSlot, 1).ConfigureAwait(false);
            }

            if (selectedSlots.Span.IndexOf(TemporaryStorageSentinelSlot) >= 0 || temporaryStorage.Items.Any())
            {
                await player.InvokeViewPlugInAsync<IShowItemCraftingResultPlugIn>(p => p.ShowResultAsync(CraftingResult.IncorrectMixItems, null)).ConfigureAwait(false);
                await this.EmitRefreshedPreviewAsync(player, mixNumber, talismanOfLuckCount, useChaosAssemblyTalisman, selectedSlots).ConfigureAwait(false);
                return (CraftingResult.IncorrectMixItems, null);
            }

            var matchingRecipes = npcDefinition.ItemCraftings.Where(c => c.Number == mixNumber).ToList();
            if (matchingRecipes.Count == 0)
            {
                await player.InvokeViewPlugInAsync<IShowItemCraftingResultPlugIn>(p => p.ShowResultAsync(CraftingResult.IncorrectMixItems, null)).ConfigureAwait(false);
                await this.EmitBreakdownAsync(player, mixNumber, isNpcMatched: false, CraftingPreviewErrorCode.WrongNpc, npcDefinition.NpcWindow == NpcWindow.ChaosMachine).ConfigureAwait(false);
                return (CraftingResult.IncorrectMixItems, null);
            }

            var slotError = CraftingAutoFillPlanner.TryResolveSelectedSlots(player, selectedSlots.Span, out var selectedItems);
            if (slotError is { } invalidSlotError)
            {
                await player.InvokeViewPlugInAsync<IShowItemCraftingResultPlugIn>(p => p.ShowResultAsync(CraftingResult.IncorrectMixItems, null)).ConfigureAwait(false);
                await this.EmitBreakdownAsync(player, mixNumber, isNpcMatched: true, invalidSlotError, npcDefinition.NpcWindow == NpcWindow.ChaosMachine).ConfigureAwait(false);
                return (CraftingResult.IncorrectMixItems, null);
            }

            var (selectedCrafting, selectedHandler, plan) = this.SelectBestCandidate(player, matchingRecipes, selectedItems, talismanOfLuckCount, useChaosAssemblyTalisman);
            if (selectedCrafting is null || selectedHandler is null || !plan.IsSuccess)
            {
                var failCraftingResult = MapPreviewErrorToCraftingResult(plan.ErrorCode);
                await player.InvokeViewPlugInAsync<IShowItemCraftingResultPlugIn>(p => p.ShowResultAsync(failCraftingResult, null)).ConfigureAwait(false);
                await this.EmitBreakdownAsync(player, mixNumber, isNpcMatched: true, plan.ErrorCode, npcDefinition.NpcWindow == NpcWindow.ChaosMachine).ConfigureAwait(false);
                return (failCraftingResult, null);
            }

            // Stage exact item counts into TemporaryStorage with full rollback records.
            var stagedEntries = new List<StagedEntry>(plan.Allocations.Count);
            var mixRolled = false;
            (CraftingResult Result, Item? Item) mixOutcome = (CraftingResult.Failed, null);

            try
            {
                foreach (var allocation in plan.Allocations)
                {
                    var source = allocation.SourceItem;
                    var originalSlot = source.ItemSlot;
                    var originalDurability = source.Durability;
                    var totalPieces = CraftingRequiredItemLink.GetAllPieces(source);

                    if (source.IsStackable() && allocation.TakePieces < totalPieces)
                    {
                        var splitCopy = player.PersistenceContext.CreateNew<Item>();
                        splitCopy.Definition = source.Definition;
                        splitCopy.Level = source.Level;
                        splitCopy.Durability = allocation.TakePieces;
                        splitCopy.HasSkill = source.HasSkill;
                        splitCopy.SocketCount = source.SocketCount;

                        if (!await temporaryStorage.AddItemAsync(splitCopy).ConfigureAwait(false))
                        {
                            player.PersistenceContext.Detach(splitCopy);
                            await RollbackAsync(player, inventory, temporaryStorage, stagedEntries).ConfigureAwait(false);
                            await player.InvokeViewPlugInAsync<IShowItemCraftingResultPlugIn>(p => p.ShowResultAsync(CraftingResult.TooManyItems, null)).ConfigureAwait(false);
                            await this.EmitBreakdownAsync(player, mixNumber, isNpcMatched: true, CraftingPreviewErrorCode.InventoryFull, npcDefinition.NpcWindow == NpcWindow.ChaosMachine).ConfigureAwait(false);
                            return (CraftingResult.TooManyItems, null);
                        }

                        source.Durability -= allocation.TakePieces;
                        stagedEntries.Add(new StagedEntry(source, originalSlot, originalDurability, RemovedFromInventory: false, splitCopy));
                    }
                    else
                    {
                        await inventory.RemoveItemAsync(source).ConfigureAwait(false);
                        if (!await temporaryStorage.AddItemAsync(source).ConfigureAwait(false))
                        {
                            await inventory.AddItemAsync(originalSlot, source).ConfigureAwait(false);
                            await RollbackAsync(player, inventory, temporaryStorage, stagedEntries).ConfigureAwait(false);
                            await player.InvokeViewPlugInAsync<IShowItemCraftingResultPlugIn>(p => p.ShowResultAsync(CraftingResult.TooManyItems, null)).ConfigureAwait(false);
                            await this.EmitBreakdownAsync(player, mixNumber, isNpcMatched: true, CraftingPreviewErrorCode.InventoryFull, npcDefinition.NpcWindow == NpcWindow.ChaosMachine).ConfigureAwait(false);
                            return (CraftingResult.TooManyItems, null);
                        }

                        stagedEntries.Add(new StagedEntry(source, originalSlot, originalDurability, RemovedFromInventory: true, source));
                    }
                }

                mixOutcome = await selectedHandler.DoMixAsync(player, socketSlot, 1).ConfigureAwait(false);
                mixRolled = mixOutcome.Result is CraftingResult.Success or CraftingResult.Failed;
            }
            catch (Exception ex)
            {
                player.Logger.LogError(ex, "Auto-mix {MixNumber} failed unexpectedly for player {Player}. Rolling back staged items.", mixNumber, player.Name);
                await RollbackAsync(player, inventory, temporaryStorage, stagedEntries).ConfigureAwait(false);
                await player.InvokeViewPlugInAsync<IShowItemCraftingResultPlugIn>(p => p.ShowResultAsync(CraftingResult.Failed, null)).ConfigureAwait(false);
                await this.EmitRefreshedPreviewAsync(player, mixNumber, talismanOfLuckCount, useChaosAssemblyTalisman, selectedSlots).ConfigureAwait(false);
                return (CraftingResult.Failed, null);
            }

            if (!mixRolled)
            {
                await RollbackAsync(player, inventory, temporaryStorage, stagedEntries).ConfigureAwait(false);
                await player.InvokeViewPlugInAsync<IShowItemCraftingResultPlugIn>(p => p.ShowResultAsync(mixOutcome.Result, null)).ConfigureAwait(false);
                await this.EmitBreakdownAsync(player, mixNumber, isNpcMatched: true, BaseItemCraftingHandler.MapCraftingError(mixOutcome.Result), npcDefinition.NpcWindow == NpcWindow.ChaosMachine).ConfigureAwait(false);
                return (mixOutcome.Result, null);
            }

            // Notify client of exact deductions on inventory items.
            foreach (var entry in stagedEntries)
            {
                if (entry.RemovedFromInventory)
                {
                    await player.InvokeViewPlugInAsync<IItemRemovedPlugIn>(p => p.RemoveItemAsync(entry.OriginalSlot)).ConfigureAwait(false);
                }
                else
                {
                    await player.InvokeViewPlugInAsync<IItemDurabilityChangedPlugIn>(p => p.ItemDurabilityChangedAsync(entry.SourceItem, false)).ConfigureAwait(false);
                }
            }

            // Move surviving/created items back into player inventory (original slot preferred), leaving leftovers in TemporaryStorage if full.
            var remainingTempItems = temporaryStorage.Items.ToList();
            Item? returnedPrimaryItem = mixOutcome.Item;
            foreach (var resultItem in remainingTempItems)
            {
                var matchedEntry = stagedEntries.FirstOrDefault(e => e.RemovedFromInventory && ReferenceEquals(e.SourceItem, resultItem));
                await temporaryStorage.RemoveItemAsync(resultItem).ConfigureAwait(false);

                var placed = matchedEntry is not null && await inventory.AddItemAsync(matchedEntry.OriginalSlot, resultItem).ConfigureAwait(false);
                if (!placed)
                {
                    placed = await inventory.AddItemAsync(resultItem).ConfigureAwait(false);
                }

                if (placed)
                {
                    await player.InvokeViewPlugInAsync<IItemAppearPlugIn>(p => p.ItemAppearAsync(resultItem)).ConfigureAwait(false);
                }
                else
                {
                    // Fallback: keep the item safely in TemporaryStorage so nothing is ever lost.
                    await temporaryStorage.AddItemAsync(resultItem).ConfigureAwait(false);
                }
            }

            var finalTempItems = temporaryStorage.Items.ToList();
            await player.InvokeViewPlugInAsync<IShowItemCraftingResultPlugIn>(
                p => p.ShowResultAsync(mixOutcome.Result, finalTempItems.Count > 1 ? null : returnedPrimaryItem)).ConfigureAwait(false);

            if (npcDefinition.NpcWindow != NpcWindow.CombineLuckyItem)
            {
                var storeKind = npcDefinition.NpcWindow == NpcWindow.PetTrainer && mixOutcome.Result != CraftingResult.Success
                    ? StoreKind.ResurrectionFailed
                    : StoreKind.ChaosMachine;
                await player.InvokeViewPlugInAsync<IShowMerchantStoreItemListPlugIn>(
                    p => p.ShowMerchantStoreItemListAsync(finalTempItems, storeKind)).ConfigureAwait(false);
            }

            await this.EmitRefreshedPreviewAsync(player, mixNumber, talismanOfLuckCount, useChaosAssemblyTalisman, ReadOnlyMemory<byte>.Empty).ConfigureAwait(false);
            return mixOutcome;
        }
    }

    private static CraftingResult MapPreviewErrorToCraftingResult(CraftingPreviewErrorCode errorCode)
    {
        return errorCode switch
        {
            CraftingPreviewErrorCode.MissingPrimary or CraftingPreviewErrorCode.MissingMaterials => CraftingResult.LackingMixItems,
            CraftingPreviewErrorCode.InsufficientZen => CraftingResult.NotEnoughMoney,
            CraftingPreviewErrorCode.InventoryFull => CraftingResult.TooManyItems,
            _ => CraftingResult.IncorrectMixItems,
        };
    }

    private static async ValueTask RollbackAsync(
        Player player,
        IInventoryStorage inventory,
        IStorage temporaryStorage,
        List<StagedEntry> stagedEntries)
    {
        for (var i = stagedEntries.Count - 1; i >= 0; i--)
        {
            var entry = stagedEntries[i];
            if (entry.RemovedFromInventory)
            {
                if (temporaryStorage.Items.Any(item => ReferenceEquals(item, entry.SourceItem)))
                {
                    await temporaryStorage.RemoveItemAsync(entry.SourceItem).ConfigureAwait(false);
                }

                if (inventory.GetItem(entry.OriginalSlot) is null)
                {
                    await inventory.AddItemAsync(entry.OriginalSlot, entry.SourceItem).ConfigureAwait(false);
                }
            }
            else
            {
                entry.SourceItem.Durability = entry.OriginalDurability;
                if (entry.StagedItem is not null)
                {
                    if (temporaryStorage.Items.Any(item => ReferenceEquals(item, entry.StagedItem)))
                    {
                        await temporaryStorage.RemoveItemAsync(entry.StagedItem).ConfigureAwait(false);
                    }

                    player.PersistenceContext.Detach(entry.StagedItem);
                }
            }
        }
    }

    private async ValueTask<CraftingRateBreakdown> ComputeBreakdownAsync(
        Player player,
        ushort mixNumber,
        byte talismanOfLuckCount,
        bool useChaosAssemblyTalisman,
        ReadOnlyMemory<byte> selectedSlots)
    {
        if (selectedSlots.Length > MaximumSelectedSlots || talismanOfLuckCount > MaximumTalismanOfLuckCount)
        {
            return CraftingRateBreakdown.Empty(mixNumber, isNpcMatched: false, CraftingPreviewErrorCode.InvalidSelection);
        }

        // 0xFE sentinel: inspect the current Chaos Machine temporary storage directly.
        if (selectedSlots.Length == 1 && selectedSlots.Span[0] == TemporaryStorageSentinelSlot)
        {
            return await this.InspectTemporaryStorageAsync(player, mixNumber).ConfigureAwait(false);
        }

        if (selectedSlots.Span.IndexOf(TemporaryStorageSentinelSlot) >= 0)
        {
            return CraftingRateBreakdown.Empty(mixNumber, isNpcMatched: false, CraftingPreviewErrorCode.InvalidSelection);
        }

        var (recipes, isNpcMatched, isChaosMachineRecipe) = this.ResolveRecipes(player, mixNumber);
        if (recipes.Count == 0)
        {
            return await this.CreateEmptyBreakdownWithTaxAsync(player, mixNumber, isNpcMatched: false, CraftingPreviewErrorCode.WrongNpc, isChaosMachineRecipe).ConfigureAwait(false);
        }

        var slotError = CraftingAutoFillPlanner.TryResolveSelectedSlots(player, selectedSlots.Span, out var selectedItems);
        if (slotError is { } invalidSlotError)
        {
            return await this.CreateEmptyBreakdownWithTaxAsync(player, mixNumber, isNpcMatched, invalidSlotError, isChaosMachineRecipe).ConfigureAwait(false);
        }

        var (crafting, handler, plan) = this.SelectBestCandidate(player, recipes, selectedItems, talismanOfLuckCount, useChaosAssemblyTalisman);
        if (crafting is null || handler is null || !plan.IsSuccess)
        {
            return await this.CreateEmptyBreakdownWithTaxAsync(player, mixNumber, isNpcMatched, plan.ErrorCode, isChaosMachineRecipe).ConfigureAwait(false);
        }

        var virtualStorage = CraftingAutoFillPlanner.CreateVirtualStorage(plan.Allocations);
        return await handler.GetRateBreakdownAsync(
            player,
            mixNumber,
            runCount: 1,
            isNpcMatched: isNpcMatched,
            applyChaosTax: isChaosMachineRecipe,
            storageOverride: virtualStorage).ConfigureAwait(false);
    }

    private async ValueTask<CraftingRateBreakdown> InspectTemporaryStorageAsync(Player player, ushort mixNumber)
    {
        var npc = player.OpenedNpc?.Definition;
        var isChaosMachineNpc = npc?.NpcWindow == NpcWindow.ChaosMachine;
        if (npc is null)
        {
            return CraftingRateBreakdown.Empty(mixNumber, isNpcMatched: false, CraftingPreviewErrorCode.WrongNpc);
        }

        var candidates = mixNumber == 0
            ? npc.ItemCraftings.OrderByDescending(c => c.Number).ToList()
            : npc.ItemCraftings.Where(c => c.Number == mixNumber).ToList();

        if (candidates.Count == 0)
        {
            return await this.CreateEmptyBreakdownWithTaxAsync(player, mixNumber, isNpcMatched: false, CraftingPreviewErrorCode.WrongNpc, isChaosMachineNpc).ConfigureAwait(false);
        }

        foreach (var crafting in candidates)
        {
            var handler = this._craftAction.GetCraftingHandler(crafting, player.Logger);
            if (handler.TryGetRequiredItems(player, out _, out _) is null)
            {
                return await handler.GetRateBreakdownAsync(
                    player,
                    (ushort)crafting.Number,
                    runCount: 1,
                    isNpcMatched: true,
                    applyChaosTax: isChaosMachineNpc).ConfigureAwait(false);
            }

            for (var runCount = ItemCraftAction.GetMaximumRunCount(crafting, handler); runCount > 1; runCount--)
            {
                if (handler.GetPreview(player, runCount) is not null)
                {
                    return await handler.GetRateBreakdownAsync(
                        player,
                        (ushort)crafting.Number,
                        runCount: runCount,
                        isNpcMatched: true,
                        applyChaosTax: isChaosMachineNpc).ConfigureAwait(false);
                }
            }
        }

        var fallbackError = player.TemporaryStorage?.Items.Any() == true
            ? CraftingPreviewErrorCode.InvalidSelection
            : CraftingPreviewErrorCode.MissingPrimary;
        return await this.CreateEmptyBreakdownWithTaxAsync(player, mixNumber, isNpcMatched: true, fallbackError, isChaosMachineNpc).ConfigureAwait(false);
    }

    private (List<ItemCrafting> Recipes, bool IsNpcMatched, bool IsChaosMachineRecipe) ResolveRecipes(Player player, ushort mixNumber)
    {
        if (player.OpenedNpc?.Definition is { } openedNpc)
        {
            var npcRecipes = openedNpc.ItemCraftings.Where(c => c.Number == mixNumber).ToList();
            if (npcRecipes.Count > 0)
            {
                return (npcRecipes, true, openedNpc.NpcWindow == NpcWindow.ChaosMachine);
            }
        }

        var owningNpc = player.GameContext.Configuration.Monsters
            .FirstOrDefault(m => m.ItemCraftings.Any(c => c.Number == mixNumber));
        if (owningNpc is null)
        {
            return ([], false, false);
        }

        return (owningNpc.ItemCraftings.Where(c => c.Number == mixNumber).ToList(), false, owningNpc.NpcWindow == NpcWindow.ChaosMachine);
    }

    private (ItemCrafting? Crafting, IItemCraftingHandler? Handler, CraftingAutoFillPlanner.PlanResult Plan) SelectBestCandidate(
        Player player,
        IReadOnlyList<ItemCrafting> recipes,
        IReadOnlyList<Item> selectedItems,
        byte talismanOfLuckCount,
        bool useChaosAssemblyTalisman)
    {
        ItemCrafting? firstCrafting = null;
        IItemCraftingHandler? firstHandler = null;
        CraftingAutoFillPlanner.PlanResult firstPlan = CraftingAutoFillPlanner.PlanResult.Fail(CraftingPreviewErrorCode.InvalidSelection);

        foreach (var crafting in recipes)
        {
            var handler = this._craftAction.GetCraftingHandler(crafting, player.Logger);
            var plan = CraftingAutoFillPlanner.Plan(player, crafting, handler, selectedItems, talismanOfLuckCount, useChaosAssemblyTalisman);
            if (plan.IsSuccess)
            {
                return (crafting, handler, plan);
            }

            if (firstCrafting is null)
            {
                firstCrafting = crafting;
                firstHandler = handler;
                firstPlan = plan;
            }
        }

        return (firstCrafting, firstHandler, firstPlan);
    }

    private async ValueTask<CraftingRateBreakdown> CreateEmptyBreakdownWithTaxAsync(
        Player player,
        ushort mixNumber,
        bool isNpcMatched,
        CraftingPreviewErrorCode errorCode,
        bool applyChaosTax)
    {
        var isTaxExempt = applyChaosTax && await this._taxProvider.IsExemptAsync(player).ConfigureAwait(false);
        var taxPercent = applyChaosTax
            ? (byte)Math.Clamp(await this._taxProvider.GetChaosTaxAsync(player).ConfigureAwait(false), 0, CastleSiegeTaxProvider.MaximumPercentageTax)
            : (byte)0;
        return CraftingRateBreakdown.Empty(mixNumber, isNpcMatched, errorCode, taxPercent, isTaxExempt);
    }

    private async ValueTask EmitBreakdownAsync(
        Player player,
        ushort mixNumber,
        bool isNpcMatched,
        CraftingPreviewErrorCode errorCode,
        bool applyChaosTax)
    {
        var breakdown = await this.CreateEmptyBreakdownWithTaxAsync(player, mixNumber, isNpcMatched, errorCode, applyChaosTax).ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<IShowCraftingFormulaPreviewPlugIn>(p => p.ShowCraftingFormulaPreviewAsync(breakdown)).ConfigureAwait(false);
    }

    private async ValueTask EmitRefreshedPreviewAsync(
        Player player,
        ushort mixNumber,
        byte talismanOfLuckCount,
        bool useChaosAssemblyTalisman,
        ReadOnlyMemory<byte> selectedSlots)
    {
        if (player.ViewPlugIns.GetPlugIn<IShowCraftingFormulaPreviewPlugIn>() is not { } plugIn)
        {
            return;
        }

        var breakdown = await this.ComputeBreakdownAsync(player, mixNumber, talismanOfLuckCount, useChaosAssemblyTalisman, selectedSlots).ConfigureAwait(false);
        await plugIn.ShowCraftingFormulaPreviewAsync(breakdown).ConfigureAwait(false);
    }

    private sealed record StagedEntry(
        Item SourceItem,
        byte OriginalSlot,
        double OriginalDurability,
        bool RemovedFromInventory,
        Item? StagedItem);
}
