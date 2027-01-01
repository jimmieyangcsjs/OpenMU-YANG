// <copyright file="ItemCraftAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

using System.Collections.Concurrent;
using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Views.NPC;

/// <summary>
/// The action to craft items with crafting NPCs.
/// </summary>
public class ItemCraftAction
{
    private readonly ConcurrentDictionary<ItemCrafting, IItemCraftingHandler> _craftingHandlerCache = new();

    /// <summary>
    /// Mixes the items at the currently opened crafting NPC.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="craftingNumber">The <see cref="ItemCrafting.Number"/> which the client sent.</param>
    /// <param name="socketSlot">The socket slot.</param>
    /// <param name="runCount">How many times the crafting should be executed, up to <see cref="ItemCrafting.MaximumRunCount"/>.</param>
    public async ValueTask MixItemsAsync(Player player, short craftingNumber, byte socketSlot, byte runCount = 1)
    {
        await this.MixItemsCoreAsync(player, craftingNumber, socketSlot, runCount).ConfigureAwait(false);
    }

    /// <summary>
    /// Finds the relevant <see cref="ItemCrafting"/> by testing the mix items against every crafting's item requirements.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns>The relevant <see cref="ItemCrafting"/>.</returns>
    public ItemCrafting? FindAppropriateCraftingByItems(Player player)
    {
        if (player.OpenedNpc?.Definition is { } npc)
        {
            // Wing crafting is similar but has one extra requirement (chaos weapon) than
            // chaos weapon crafting, so we set a descending order so it gets checked first
            foreach (var itemCrafting in npc.ItemCraftings.OrderByDescending(c => c.Number))
            {
                if (this.GetCraftingHandler(itemCrafting, player.Logger).TryGetRequiredItems(player, out _, out _) is null)
                {
                    return itemCrafting;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Shows the crafting which matches the items of the crafting dialog, with its success rate and price,
    /// if the client of the player supports it.
    /// </summary>
    /// <param name="player">The player.</param>
    public async ValueTask ShowCraftingPreviewAsync(Player player)
    {
        var previewPlugIn = player.ViewPlugIns.GetPlugIn<IShowItemCraftingPreviewPlugIn>();
        var formulaPlugIn = player.ViewPlugIns.GetPlugIn<IShowCraftingFormulaPreviewPlugIn>();
        if (previewPlugIn is null && formulaPlugIn is null)
        {
            return;
        }

        var isChaosMachineNpc = player.OpenedNpc?.Definition?.NpcWindow == NpcWindow.ChaosMachine;

        // Same order as in FindAppropriateCraftingByItems, but the items may also be the ones of more than one run.
        foreach (var crafting in player.OpenedNpc?.Definition?.ItemCraftings.OrderByDescending(c => c.Number) ?? Enumerable.Empty<ItemCrafting>())
        {
            var handler = this.GetCraftingHandler(crafting, player.Logger);
            if (handler.TryGetRequiredItems(player, out _, out _) is null)
            {
                if (handler.GetPreview(player) is var (successRate, price))
                {
                    if (previewPlugIn is not null)
                    {
                        await previewPlugIn.ShowCraftingPreviewAsync(crafting, successRate, price, 1).ConfigureAwait(false);
                    }

                    if (formulaPlugIn is not null)
                    {
                        var breakdown = await handler.GetRateBreakdownAsync(player, (ushort)crafting.Number, 1, isNpcMatched: true, applyChaosTax: isChaosMachineNpc).ConfigureAwait(false);
                        await formulaPlugIn.ShowCraftingFormulaPreviewAsync(breakdown).ConfigureAwait(false);
                    }

                    return;
                }

                break;
            }

            // More than one run only when the items don't match one run, e.g. 4 jewels of a crafting
            // which takes any number of them are one run for 4 results, not 4 runs.
            for (var runCount = GetMaximumRunCount(crafting, handler); runCount > 1; runCount--)
            {
                if (handler.GetPreview(player, runCount) is var (successRateOfRuns, priceOfRuns))
                {
                    if (previewPlugIn is not null)
                    {
                        await previewPlugIn.ShowCraftingPreviewAsync(crafting, successRateOfRuns, priceOfRuns, runCount).ConfigureAwait(false);
                    }

                    if (formulaPlugIn is not null)
                    {
                        var breakdown = await handler.GetRateBreakdownAsync(player, (ushort)crafting.Number, runCount, isNpcMatched: true, applyChaosTax: isChaosMachineNpc).ConfigureAwait(false);
                        await formulaPlugIn.ShowCraftingFormulaPreviewAsync(breakdown).ConfigureAwait(false);
                    }

                    return;
                }
            }
        }

        if (previewPlugIn is not null)
        {
            await previewPlugIn.ShowCraftingPreviewAsync(null, 0, 0, 0).ConfigureAwait(false);
        }

        if (formulaPlugIn is not null)
        {
            var hasCraftings = player.OpenedNpc?.Definition?.ItemCraftings.Any() == true;
            await formulaPlugIn.ShowCraftingFormulaPreviewAsync(CraftingRateBreakdown.Empty(0, hasCraftings, CraftingPreviewErrorCode.MissingPrimary)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Gets the most runs of a crafting: what its data allows (at least one), capped by what its handler supports.
    /// </summary>
    /// <param name="crafting">The crafting definition.</param>
    /// <param name="handler">The crafting handler.</param>
    /// <returns>The maximum number of runs supported.</returns>
    internal static byte GetMaximumRunCount(ItemCrafting crafting, IItemCraftingHandler handler) =>
        Math.Min(Math.Max((byte)1, crafting.MaximumRunCount), Math.Max((byte)1, handler.MaximumRunCount));

    /// <summary>
    /// Mixes the items at the currently opened crafting NPC and returns the exact crafting outcome.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="craftingNumber">The <see cref="ItemCrafting.Number"/> which the client sent.</param>
    /// <param name="socketSlot">The socket slot.</param>
    /// <param name="runCount">How many times the crafting should be executed.</param>
    /// <returns>The crafting result and optional resulting item.</returns>
    internal async ValueTask<(CraftingResult Result, Item? Item)> MixItemsCoreAsync(Player player, short craftingNumber, byte socketSlot, byte runCount = 1)
    {
        var npcStats = player.OpenedNpc?.Definition;

        var crafting = this.FindCrafting(player, npcStats, craftingNumber);
        var craftingHandler = crafting is null ? null : this.GetCraftingHandler(crafting, player.Logger);
        if (crafting is null || craftingHandler is null || runCount < 1 || runCount > GetMaximumRunCount(crafting, craftingHandler))
        {
            await player.InvokeViewPlugInAsync<IShowItemCraftingResultPlugIn>(p => p.ShowResultAsync(CraftingResult.IncorrectMixItems, null)).ConfigureAwait(false);
            return (CraftingResult.IncorrectMixItems, null);
        }

        (CraftingResult, Item?) result;
        try
        {
            result = runCount == 1
                ? await craftingHandler.DoMixAsync(player, socketSlot).ConfigureAwait(false)
                : await craftingHandler.DoMixAsync(player, socketSlot, runCount).ConfigureAwait(false);
        }
        catch
        {
            result = (CraftingResult.LackingMixItems, null);
        }

        var itemList = player.TemporaryStorage?.Items.ToList() ?? new List<Item>();
        await player.InvokeViewPlugInAsync<IShowItemCraftingResultPlugIn>(p => p.ShowResultAsync(result.Item1, itemList.Count > 1 ? null : result.Item2)).ConfigureAwait(false);
        if (npcStats!.NpcWindow != NpcWindow.CombineLuckyItem)
        {
            // The lucky item dialog gets its result item with the crafting result. The item list would put the
            // items into the chaos machine dialog of the client instead.
            var storeKind = npcStats.NpcWindow == NpcWindow.PetTrainer && result.Item1 != CraftingResult.Success
                ? StoreKind.ResurrectionFailed
                : StoreKind.ChaosMachine;
            await player.InvokeViewPlugInAsync<IShowMerchantStoreItemListPlugIn>(
                p => p.ShowMerchantStoreItemListAsync(itemList, storeKind))
                .ConfigureAwait(false);
        }

        await this.ShowCraftingPreviewAsync(player).ConfigureAwait(false);
        return result;
    }

    /// <summary>
    /// Gets the crafting handler for the specified crafting definition.
    /// </summary>
    /// <param name="crafting">The crafting definition.</param>
    /// <param name="logger">The logger.</param>
    /// <returns>The crafting handler.</returns>
    internal IItemCraftingHandler GetCraftingHandler(ItemCrafting crafting, ILogger logger)
    {
        // This action may be shared between players, e.g. by the message handlers, so the cache must be thread-safe.
        return this._craftingHandlerCache.GetOrAdd(crafting, this.CreateCraftingHandler, logger);
    }

    /// <summary>
    /// Finds the crafting of the npc with the mix type identifier which the client sent.
    /// </summary>
    /// <remarks>
    /// The client sends the same identifier for some different combinations, e.g. for creating
    /// the Golden Box and the Silver Box. Then, the crafting whose required items are in the dialog is taken.
    /// </remarks>
    private ItemCrafting? FindCrafting(Player player, MonsterDefinition? npc, short craftingNumber)
    {
        var craftings = npc?.ItemCraftings.Where(c => c.Number == craftingNumber).ToList();
        if (craftings is not { Count: > 0 })
        {
            return null;
        }

        if (craftings.Count == 1)
        {
            return craftings[0];
        }

        return craftings.FirstOrDefault(c => this.GetCraftingHandler(c, player.Logger).TryGetRequiredItems(player, out _, out _) is null)
               ?? craftings[0];
    }

    private IItemCraftingHandler CreateCraftingHandler(ItemCrafting crafting, ILogger logger)
    {
        if (!string.IsNullOrWhiteSpace(crafting.ItemCraftingHandlerClassName))
        {
            if (ItemCraftingHandlerFactory.Create(crafting.ItemCraftingHandlerClassName, crafting.SimpleCraftingSettings, logger) is { } handler)
            {
                return handler;
            }

            // Not a handler of a known factory, e.g. an assembly qualified type name.
            var type = Type.GetType(crafting.ItemCraftingHandlerClassName);
            if (type != null)
            {
                if (type.BaseType == typeof(SimpleItemCraftingHandler))
                {
                    return (IItemCraftingHandler)Activator.CreateInstance(type, crafting.SimpleCraftingSettings)!;
                }

                return (IItemCraftingHandler)Activator.CreateInstance(type)!;
            }

            throw new ArgumentException($"Item crafting handler '{crafting.ItemCraftingHandlerClassName}' not found.", nameof(crafting));
        }

        if (crafting.SimpleCraftingSettings != null)
        {
            return new SimpleItemCraftingHandler(crafting.SimpleCraftingSettings);
        }

        throw new ArgumentException("No simple crafting settings or item crafting handler name specified.", nameof(crafting));
    }
}