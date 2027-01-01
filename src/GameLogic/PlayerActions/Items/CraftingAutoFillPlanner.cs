// <copyright file="CraftingAutoFillPlanner.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlayerActions.Craftings;

/// <summary>
/// Plans how to satisfy a crafting recipe using explicit selected slots plus stacked jewels,
/// materials, and talismans from the player's main and extended inventory.
/// </summary>
internal static class CraftingAutoFillPlanner
{
    /// <summary>
    /// Item group of the crafting talismans (<c>14:53</c> and <c>14:96</c>).
    /// </summary>
    private const byte TalismanGroup = 14;

    /// <summary>
    /// Item number of the Talisman of Luck (<c>14:53</c>).
    /// </summary>
    private const short TalismanOfLuckNumber = 53;

    /// <summary>
    /// Item number of the Talisman of Chaos Assembly (<c>14:96</c>).
    /// </summary>
    private const short TalismanOfChaosAssemblyNumber = 96;

    /// <summary>
    /// Plans the exact inventory allocations required for a recipe.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="crafting">The crafting recipe definition.</param>
    /// <param name="handler">The crafting handler.</param>
    /// <param name="selectedItems">The explicitly selected inventory items.</param>
    /// <param name="talismanOfLuckCount">The requested Talisman of Luck piece count (0 to 10).</param>
    /// <param name="useChaosAssemblyTalisman">Whether to include one Talisman of Chaos Assembly.</param>
    /// <returns>The planning result with allocations or the failure reason.</returns>
    public static PlanResult Plan(
        Player player,
        ItemCrafting crafting,
        IItemCraftingHandler handler,
        IReadOnlyList<Item> selectedItems,
        byte talismanOfLuckCount,
        bool useChaosAssemblyTalisman)
    {
        if (player.Inventory is not { } inventory)
        {
            return PlanResult.Fail(CraftingPreviewErrorCode.InvalidSelection);
        }

        if (talismanOfLuckCount > 10)
        {
            return PlanResult.Fail(CraftingPreviewErrorCode.InvalidSelection);
        }

        var available = BuildAvailablePool(inventory);
        var selectedSet = new HashSet<Item>(selectedItems, ReferenceEqualityComparer.Instance);

        if (handler is BaseEventTicketCrafting ticketHandler)
        {
            if (talismanOfLuckCount > 0 || useChaosAssemblyTalisman)
            {
                return PlanResult.Fail(CraftingPreviewErrorCode.InvalidSelection);
            }

            return PlanEventTicket(player, ticketHandler, available, selectedItems, selectedSet);
        }

        if (handler is FenrirUpgradeCrafting or FenrirUpgradeCraftingGold)
        {
            if (talismanOfLuckCount > 0 || useChaosAssemblyTalisman)
            {
                return PlanResult.Fail(CraftingPreviewErrorCode.InvalidSelection);
            }

            return PlanFenrirUpgrade(player, handler, available, selectedItems, selectedSet);
        }

        if (crafting.SimpleCraftingSettings is { } settings)
        {
            return PlanSimpleCrafting(player, handler, settings, available, selectedItems, selectedSet, talismanOfLuckCount, useChaosAssemblyTalisman);
        }

        return PlanResult.Fail(CraftingPreviewErrorCode.InvalidSelection);
    }

    /// <summary>
    /// Creates a read-only virtual storage populated with the planned allocations (cloning partial stacks).
    /// </summary>
    /// <param name="allocations">The planned allocations.</param>
    /// <returns>The read-only virtual storage.</returns>
    public static IStorage CreateVirtualStorage(IReadOnlyList<ItemAllocation> allocations)
    {
        var items = new List<Item>(allocations.Count);
        foreach (var allocation in allocations)
        {
            if (allocation.SourceItem.IsStackable() && allocation.TakePieces < CraftingRequiredItemLink.GetAllPieces(allocation.SourceItem))
            {
                items.Add(new TemporaryItem
                {
                    Definition = allocation.SourceItem.Definition,
                    Level = allocation.SourceItem.Level,
                    Durability = allocation.TakePieces,
                    HasSkill = allocation.SourceItem.HasSkill,
                    SocketCount = allocation.SourceItem.SocketCount,
                });
            }
            else
            {
                items.Add(allocation.SourceItem);
            }
        }

        return new VirtualCraftingStorage(items);
    }

    /// <summary>
    /// Validates and resolves explicitly selected inventory slots from the player's main and extended inventory.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="selectedSlots">The requested inventory slot indices.</param>
    /// <param name="selectedItems">The resolved items.</param>
    /// <returns><c>null</c>, if all slots are valid; otherwise, the error code.</returns>
    public static CraftingPreviewErrorCode? TryResolveSelectedSlots(
        Player player,
        ReadOnlySpan<byte> selectedSlots,
        out List<Item> selectedItems)
    {
        selectedItems = new List<Item>(selectedSlots.Length);
        if (player.Inventory is not { } inventory)
        {
            return CraftingPreviewErrorCode.InvalidSelection;
        }

        var seenSlots = new HashSet<byte>();
        foreach (var slot in selectedSlots)
        {
            if (slot < InventoryConstants.EquippableSlotsCount || !seenSlots.Add(slot))
            {
                return CraftingPreviewErrorCode.InvalidSelection;
            }

            var item = inventory.GetItem(slot);
            if (item?.Definition is null || item.IsTimeLimited())
            {
                return CraftingPreviewErrorCode.InvalidSelection;
            }

            selectedItems.Add(item);
        }

        return null;
    }

    private static List<AvailableItem> BuildAvailablePool(IInventoryStorage inventory)
    {
        return inventory.Items
            .Where(item => item.ItemSlot >= InventoryConstants.EquippableSlotsCount
                           && item.Definition is not null
                           && !item.IsTimeLimited())
            .Select(item => new AvailableItem(item, CraftingRequiredItemLink.GetAllPieces(item)))
            .ToList();
    }

    private static bool IsTalismanOfLuck(ItemCraftingRequiredItem requirement)
    {
        return requirement.PossibleItems.Count > 0
               && requirement.PossibleItems.All(item => item.Group == TalismanGroup && item.Number == TalismanOfLuckNumber);
    }

    private static bool IsTalismanOfChaosAssembly(ItemCraftingRequiredItem requirement)
    {
        return requirement.PossibleItems.Count > 0
               && requirement.PossibleItems.All(item => item.Group == TalismanGroup && item.Number == TalismanOfChaosAssemblyNumber);
    }

    private static bool IsTalismanItem(Item item)
    {
        return item.Definition is { Group: TalismanGroup, Number: TalismanOfLuckNumber or TalismanOfChaosAssemblyNumber };
    }

    private static bool MatchesRequirement(IItemCraftingHandler handler, Item item, ItemCraftingRequiredItem requiredItem)
    {
        if (item.Definition is null)
        {
            return false;
        }

        var baseMatch = (!requiredItem.PossibleItems.Any() || requiredItem.PossibleItems.Contains(item.Definition))
                        && item.Level >= requiredItem.MinimumItemLevel
                        && item.Level <= requiredItem.MaximumItemLevel
                        && requiredItem.RequiredItemOptions.All(optionType => item.ItemOptions.Any(o => o.ItemOption?.OptionType == optionType));
        if (!baseMatch)
        {
            return false;
        }

        if (handler is DinorantCrafting
            && requiredItem.PossibleItems.Any(p => new ItemIdentifier(p.Number, p.Group) == ItemConstants.Uniria)
            && item.Durability < 255)
        {
            return false;
        }

        if (handler is GuardianOptionCrafting && requiredItem.Reference == GuardianOptionCrafting.ItemReference)
        {
            return item.Definition.PossibleItemOptions.Any(o => o.PossibleOptions.Any(p => p.OptionType == ItemOptionTypes.GuardianOption))
                   && item.ItemOptions.All(o => o.ItemOption?.OptionType != ItemOptionTypes.GuardianOption);
        }

        return true;
    }

    private static PlanResult PlanSimpleCrafting(
        Player player,
        IItemCraftingHandler handler,
        SimpleCraftingSettings settings,
        List<AvailableItem> available,
        IReadOnlyList<Item> selectedItems,
        HashSet<Item> selectedSet,
        byte talismanOfLuckCount,
        bool useChaosAssemblyTalisman)
    {
        var allocations = new List<ItemAllocation>();
        var matchedSelected = new HashSet<Item>(ReferenceEqualityComparer.Instance);

        var luckRequirement = settings.RequiredItems.FirstOrDefault(IsTalismanOfLuck);
        var assemblyRequirement = settings.RequiredItems.FirstOrDefault(IsTalismanOfChaosAssembly);

        if (talismanOfLuckCount > 0 && luckRequirement is null)
        {
            return PlanResult.Fail(CraftingPreviewErrorCode.InvalidSelection);
        }

        if (useChaosAssemblyTalisman && assemblyRequirement is null)
        {
            return PlanResult.Fail(CraftingPreviewErrorCode.InvalidSelection);
        }

        // First reserve explicitly selected non-talisman items against matching requirements.
        var takenPerRequirement = new Dictionary<ItemCraftingRequiredItem, int>(ReferenceEqualityComparer.Instance);
        var orderedRequirements = settings.RequiredItems
            .OrderByDescending(r => r.MinimumAmount)
            .ThenByDescending(r => r.Reference)
            .ToList();

        foreach (var selected in selectedItems)
        {
            if (IsTalismanItem(selected))
            {
                return PlanResult.Fail(CraftingPreviewErrorCode.InvalidSelection);
            }

            var requirement = orderedRequirements.FirstOrDefault(r =>
                !IsTalismanOfLuck(r)
                && !IsTalismanOfChaosAssembly(r)
                && (r.MaximumAmount == 0 || takenPerRequirement.GetValueOrDefault(r) < r.MaximumAmount)
                && MatchesRequirement(handler, selected, r));

            if (requirement is null)
            {
                return PlanResult.Fail(CraftingPreviewErrorCode.InvalidSelection);
            }

            var entry = available.FirstOrDefault(a => ReferenceEquals(a.Item, selected));
            if (entry is null || entry.Remaining <= 0)
            {
                return PlanResult.Fail(CraftingPreviewErrorCode.InvalidSelection);
            }

            var alreadyTaken = takenPerRequirement.GetValueOrDefault(requirement);
            var take = requirement.MaximumAmount > 0
                ? Math.Min(entry.Remaining, requirement.MaximumAmount - alreadyTaken)
                : entry.Remaining;

            if (take <= 0)
            {
                return PlanResult.Fail(CraftingPreviewErrorCode.InvalidSelection);
            }

            entry.Remaining -= take;
            takenPerRequirement[requirement] = alreadyTaken + take;
            allocations.Add(new ItemAllocation(selected, take));
            matchedSelected.Add(selected);
        }

        if (matchedSelected.Count != selectedSet.Count)
        {
            return PlanResult.Fail(CraftingPreviewErrorCode.InvalidSelection);
        }

        // Handle mutually exclusive tier requirements (e.g. Level 380 Guardian Option has 3 optional tier slots for 1 item).
        var isSingleReferencedGroup = settings.RequiredItems.Any(r => r.MinimumAmount == 0 && r.Reference > 0);
        if (isSingleReferencedGroup)
        {
            var referencedRequirements = settings.RequiredItems.Where(r => r.Reference > 0).ToList();
            if (referencedRequirements.All(r => takenPerRequirement.GetValueOrDefault(r) == 0))
            {
                // Auto-pick the first eligible primary item only if none was supplied explicitly.
                var picked = false;
                foreach (var req in referencedRequirements)
                {
                    if (TryTakePieces(available, item => !selectedSet.Contains(item) && MatchesRequirement(handler, item, req), 1, allocations))
                    {
                        takenPerRequirement[req] = 1;
                        picked = true;
                        break;
                    }
                }

                if (!picked)
                {
                    return PlanResult.Fail(CraftingPreviewErrorCode.MissingPrimary);
                }
            }
        }

        // Auto-fill all remaining required amounts (and requested talismans).
        foreach (var requirement in orderedRequirements)
        {
            int targetAmount;
            if (IsTalismanOfLuck(requirement))
            {
                targetAmount = talismanOfLuckCount;
            }
            else if (IsTalismanOfChaosAssembly(requirement))
            {
                targetAmount = useChaosAssemblyTalisman ? 1 : 0;
            }
            else
            {
                targetAmount = requirement.MinimumAmount;
            }

            var needed = targetAmount - takenPerRequirement.GetValueOrDefault(requirement);
            if (needed <= 0)
            {
                continue;
            }

            var isPrimary = requirement.Reference > 0
                            || (!requirement.PossibleItems.Any() && requirement.MinimumAmount > 0);
            var taken = TakeUpToPieces(available, item => MatchesRequirement(handler, item, requirement), needed, allocations);
            if (taken < needed)
            {
                return PlanResult.Fail(isPrimary ? CraftingPreviewErrorCode.MissingPrimary : CraftingPreviewErrorCode.MissingMaterials);
            }

            takenPerRequirement[requirement] = takenPerRequirement.GetValueOrDefault(requirement) + taken;
        }

        // Verify socket compatibility if needed.
        if (handler is MountSeedSphereCrafting)
        {
            var virtualStorage = CreateVirtualStorage(allocations);
            if (handler is BaseItemCraftingHandler baseHandler
                && baseHandler.TryGetRequiredItems(player, virtualStorage, out _, out _, out _) is { } error)
            {
                return PlanResult.Fail(BaseItemCraftingHandler.MapCraftingError(error));
            }
        }

        return PlanResult.Success(allocations);
    }

    private static PlanResult PlanEventTicket(
        Player player,
        BaseEventTicketCrafting ticketHandler,
        List<AvailableItem> available,
        IReadOnlyList<Item> selectedItems,
        HashSet<Item> selectedSet)
    {
        var (item1Name, item2Name, eventType) = ticketHandler switch
        {
            BloodCastleTicketCrafting => ("Scroll of Archangel", "Blood Bone", (MiniGameType?)MiniGameType.BloodCastle),
            DevilSquareTicketCrafting => ("Devil's Eye", "Devil's Key", (MiniGameType?)MiniGameType.DevilSquare),
            IllusionTempleTicketCrafting => ("Old Scroll", "Illusion Sorcerer Covenant", (MiniGameType?)MiniGameType.IllusionTemple),
            _ => (string.Empty, string.Empty, (MiniGameType?)null),
        };

        if (string.IsNullOrEmpty(item1Name))
        {
            return PlanResult.Fail(CraftingPreviewErrorCode.InvalidSelection);
        }

        var allocations = new List<ItemAllocation>();
        Item? first = null;
        Item? second = null;
        var hasChaos = false;

        foreach (var item in selectedItems)
        {
            var name = item.Definition?.Name.ValueInNeutralLanguage;
            if (name == item1Name && first is null)
            {
                first = item;
            }
            else if (name == item2Name && second is null)
            {
                second = item;
            }
            else if (name == "Jewel of Chaos" && !hasChaos)
            {
                hasChaos = true;
                var chaosEntry = available.First(a => ReferenceEquals(a.Item, item));
                chaosEntry.Remaining -= 1;
                allocations.Add(new ItemAllocation(item, 1));
            }
            else
            {
                return PlanResult.Fail(CraftingPreviewErrorCode.InvalidSelection);
            }
        }

        bool IsValidLevel(byte level) => eventType is not { } type
            || player.GameContext.Configuration.MiniGameDefinitions.Any(d => d.Type == type && d.TicketItemLevel == level);

        if (first is not null && second is not null)
        {
            if (first.Level != second.Level || !IsValidLevel(first.Level))
            {
                return PlanResult.Fail(CraftingPreviewErrorCode.InvalidSelection);
            }
        }
        else if (first is not null)
        {
            if (!IsValidLevel(first.Level))
            {
                return PlanResult.Fail(CraftingPreviewErrorCode.InvalidSelection);
            }

            second = available.FirstOrDefault(a =>
                !selectedSet.Contains(a.Item)
                && a.Remaining > 0
                && a.Item.Definition?.Name.ValueInNeutralLanguage == item2Name
                && a.Item.Level == first.Level)?.Item;
            if (second is null)
            {
                return PlanResult.Fail(CraftingPreviewErrorCode.MissingMaterials);
            }
        }
        else if (second is not null)
        {
            if (!IsValidLevel(second.Level))
            {
                return PlanResult.Fail(CraftingPreviewErrorCode.InvalidSelection);
            }

            first = available.FirstOrDefault(a =>
                !selectedSet.Contains(a.Item)
                && a.Remaining > 0
                && a.Item.Definition?.Name.ValueInNeutralLanguage == item1Name
                && a.Item.Level == second.Level)?.Item;
            if (first is null)
            {
                return PlanResult.Fail(CraftingPreviewErrorCode.MissingMaterials);
            }
        }
        else
        {
            foreach (var candidate1 in available.Where(a => a.Remaining > 0 && a.Item.Definition?.Name.ValueInNeutralLanguage == item1Name))
            {
                if (!IsValidLevel(candidate1.Item.Level))
                {
                    continue;
                }

                var candidate2 = available.FirstOrDefault(a =>
                    !ReferenceEquals(a.Item, candidate1.Item)
                    && a.Remaining > 0
                    && a.Item.Definition?.Name.ValueInNeutralLanguage == item2Name
                    && a.Item.Level == candidate1.Item.Level);
                if (candidate2 is not null)
                {
                    first = candidate1.Item;
                    second = candidate2.Item;
                    break;
                }
            }

            if (first is null || second is null)
            {
                return PlanResult.Fail(CraftingPreviewErrorCode.MissingMaterials);
            }
        }

        available.First(a => ReferenceEquals(a.Item, first)).Remaining -= 1;
        available.First(a => ReferenceEquals(a.Item, second)).Remaining -= 1;
        allocations.Add(new ItemAllocation(first, 1));
        allocations.Add(new ItemAllocation(second, 1));

        if (!hasChaos && !TryTakePieces(available, item => item.Definition?.Name.ValueInNeutralLanguage == "Jewel of Chaos", 1, allocations))
        {
            return PlanResult.Fail(CraftingPreviewErrorCode.MissingMaterials);
        }

        return PlanResult.Success(allocations);
    }

    private static PlanResult PlanFenrirUpgrade(
        Player player,
        IItemCraftingHandler handler,
        List<AvailableItem> available,
        IReadOnlyList<Item> selectedItems,
        HashSet<Item> selectedSet)
    {
        var allocations = new List<ItemAllocation>();
        Item? fenrir = null;
        var fodder = new List<Item>();

        static bool IsEligibleFodder(Item item)
        {
            return item.IsWearable()
                   && item.Level >= 4
                   && item.ItemOptions.Any(o => o.ItemOption?.OptionType == ItemOptionTypes.Option);
        }

        foreach (var item in selectedItems)
        {
            var name = item.Definition?.Name.ValueInNeutralLanguage;
            if (name == "Horn of Fenrir" && fenrir is null)
            {
                fenrir = item;
            }
            else if (IsEligibleFodder(item))
            {
                fodder.Add(item);
            }
            else
            {
                return PlanResult.Fail(CraftingPreviewErrorCode.InvalidSelection);
            }
        }

        if (fenrir is null)
        {
            fenrir = available.FirstOrDefault(a =>
                !selectedSet.Contains(a.Item)
                && a.Remaining > 0
                && a.Item.Definition?.Name.ValueInNeutralLanguage == "Horn of Fenrir")?.Item;
            if (fenrir is null)
            {
                return PlanResult.Fail(CraftingPreviewErrorCode.MissingPrimary);
            }
        }

        if (fodder.Count == 0)
        {
            return PlanResult.Fail(CraftingPreviewErrorCode.MissingPrimary);
        }

        available.First(a => ReferenceEquals(a.Item, fenrir)).Remaining -= 1;
        allocations.Add(new ItemAllocation(fenrir, 1));
        foreach (var item in fodder)
        {
            available.First(a => ReferenceEquals(a.Item, item)).Remaining -= 1;
            allocations.Add(new ItemAllocation(item, 1));
        }

        if (!TryTakePieces(available, item => item.Definition?.Name.ValueInNeutralLanguage == "Jewel of Chaos", 1, allocations))
        {
            return PlanResult.Fail(CraftingPreviewErrorCode.MissingMaterials);
        }

        if (TakeUpToPieces(available, item => item.Definition?.Name.ValueInNeutralLanguage == "Jewel of Life", 5, allocations) < 5)
        {
            return PlanResult.Fail(CraftingPreviewErrorCode.MissingMaterials);
        }

        var virtualStorage = CreateVirtualStorage(allocations);
        if (handler is BaseItemCraftingHandler baseHandler
            && baseHandler.TryGetRequiredItems(player, virtualStorage, out _, out _, out _) is { } error)
        {
            return PlanResult.Fail(BaseItemCraftingHandler.MapCraftingError(error));
        }

        return PlanResult.Success(allocations);
    }

    private static bool TryTakePieces(
        List<AvailableItem> available,
        Func<Item, bool> predicate,
        int needed,
        List<ItemAllocation> allocations)
    {
        return TakeUpToPieces(available, predicate, needed, allocations) == needed;
    }

    private static int TakeUpToPieces(
        List<AvailableItem> available,
        Func<Item, bool> predicate,
        int needed,
        List<ItemAllocation> allocations)
    {
        var taken = 0;

        // Prefer smaller partial stacks first so full 255-stacks remain untouched where possible.
        foreach (var entry in available
                     .Where(a => a.Remaining > 0 && predicate(a.Item))
                     .OrderBy(a => a.Remaining)
                     .ThenBy(a => a.Item.ItemSlot))
        {
            var take = Math.Min(entry.Remaining, needed - taken);
            entry.Remaining -= take;
            taken += take;

            var existingIndex = allocations.FindIndex(a => ReferenceEquals(a.SourceItem, entry.Item));
            if (existingIndex >= 0)
            {
                var existing = allocations[existingIndex];
                allocations[existingIndex] = new ItemAllocation(existing.SourceItem, existing.TakePieces + take);
            }
            else
            {
                allocations.Add(new ItemAllocation(entry.Item, take));
            }

            if (taken >= needed)
            {
                break;
            }
        }

        return taken;
    }

    /// <summary>
    /// Represents a slice of pieces taken from an inventory item.
    /// </summary>
    /// <param name="SourceItem">The source item in the player's inventory.</param>
    /// <param name="TakePieces">The exact number of pieces to consume from <paramref name="SourceItem"/>.</param>
    internal readonly record struct ItemAllocation(Item SourceItem, int TakePieces);

    /// <summary>
    /// Represents the outcome of planning a crafting recipe from the player's inventory.
    /// </summary>
    /// <param name="ErrorCode">The error code, or <see cref="CraftingPreviewErrorCode.Ok"/>.</param>
    /// <param name="Allocations">The planned allocations.</param>
    internal readonly record struct PlanResult(CraftingPreviewErrorCode ErrorCode, IReadOnlyList<ItemAllocation> Allocations)
    {
        /// <summary>
        /// Gets a value indicating whether the plan succeeded.
        /// </summary>
        public bool IsSuccess => this.ErrorCode == CraftingPreviewErrorCode.Ok;

        /// <summary>
        /// Creates a successful plan result.
        /// </summary>
        /// <param name="allocations">The planned allocations.</param>
        /// <returns>The successful plan result.</returns>
        public static PlanResult Success(IReadOnlyList<ItemAllocation> allocations) => new(CraftingPreviewErrorCode.Ok, allocations);

        /// <summary>
        /// Creates a failed plan result.
        /// </summary>
        /// <param name="errorCode">The error code.</param>
        /// <returns>The failed plan result.</returns>
        public static PlanResult Fail(CraftingPreviewErrorCode errorCode) => new(errorCode, []);
    }

    private sealed class AvailableItem(Item item, int remaining)
    {
        public Item Item { get; } = item;

        public int Remaining { get; set; } = remaining;
    }

    /// <summary>
    /// Lightweight read-only <see cref="IStorage"/> view used for non-mutating formula previews.
    /// </summary>
    private sealed class VirtualCraftingStorage(IReadOnlyList<Item> items) : IStorage
    {
        public ItemStorage ItemStorage => throw new NotSupportedException();

        public IEnumerable<Item> Items => items;

        public IEnumerable<byte> FreeSlots => [];

        public IEnumerable<IStorage> Extensions => [];

        public ValueTask<bool> AddItemAsync(byte slot, Item item) => throw new NotSupportedException();

        public ValueTask<bool> AddItemAsync(Item item) => throw new NotSupportedException();

        public bool TryAddMoney(int value) => throw new NotSupportedException();

        public bool TryRemoveMoney(int value) => throw new NotSupportedException();

        public byte? CheckInvSpace(Item item) => throw new NotSupportedException();

        public bool FitsAfterRemoval(ItemDefinition definition, ICollection<Item> removedItems) => true;

        public bool CanAddItems(IEnumerable<Item> items, ICollection<Item>? removedItems = null) => true;

        public ValueTask<bool> TryTakeAllAsync(IStorage anotherStorage) => throw new NotSupportedException();

        public Item? GetItem(byte inventorySlot) => items.FirstOrDefault(i => i.ItemSlot == inventorySlot);

        public IEnumerable<Item> FindItemsByDefinition(ItemDefinition definition) => items.Where(i => i.Definition == definition);

        public ValueTask RemoveItemAsync(Item item) => throw new NotSupportedException();

        public bool ContainsSlot(byte slot) => items.Any(i => i.ItemSlot == slot);

        public void Clear() => throw new NotSupportedException();
    }
}
