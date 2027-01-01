// <copyright file="FenrirUpgradeCraftingGold.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Craftings;

using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.Views.NPC;

/// <summary>
/// A crafting to upgrade a Red Fenrir to a Blue, Black or Golden one.
/// A golden can be crafted by adding only excellent items to the mix.
/// </summary>
public class FenrirUpgradeCraftingGold : BaseItemCraftingHandler
{
    private const byte MaximumSuccessRateCap = 79;

    /// <inheritdoc/>
    public override CraftingResult? TryGetRequiredItems(Player player, out IList<CraftingRequiredItemLink> items, out byte successRateByItems)
    {
        return this.TryGetRequiredItems(player, null, out items, out successRateByItems, out _);
    }

    /// <inheritdoc/>
    internal override CraftingResult? TryGetRequiredItems(
        Player player,
        IStorage? storageOverride,
        out IList<CraftingRequiredItemLink> items,
        out byte successRateByItems,
        out List<CraftingRateFactor> itemFactors)
    {
        successRateByItems = 0;
        itemFactors = [];
        items = new List<CraftingRequiredItemLink>(4);
        var inputItems = (storageOverride ?? player.TemporaryStorage!).Items.ToList();
        var itemsLevelAndOption4gold = inputItems
            .Where(item => item.Level >= 11
                && item.ItemOptions.Any(o => o.ItemOption?.OptionType == ItemOptionTypes.Option)
                && item.IsExcellent())
            .ToList();
        var itemsLevelAndOption4 = inputItems
            .Where(item => (item.Level >= 11
                    && item.ItemOptions.Any(o => o.ItemOption?.OptionType == ItemOptionTypes.Option)
                    && !item.IsExcellent())
                || (item.Level >= 4
                    && item.Level <= 10
                    && item.ItemOptions.Any(o => o.ItemOption?.OptionType == ItemOptionTypes.Option)))
            .ToList();
        var randomWeapons = itemsLevelAndOption4
            .Where(item => item.IsWearable()
                && item.Definition!.BasePowerUpAttributes.Any(a => a.TargetAttribute == Stats.AttackSpeedByWeapon))
            .ToList();

        var randomArmors = itemsLevelAndOption4
           .Where(item => item.IsWearable()
                && item.Definition!.BasePowerUpAttributes.Any(a => a.TargetAttribute == Stats.DefenseBase))
           .ToList();

        var randomWeaponsGold = itemsLevelAndOption4gold
            .Where(item => item.IsWearable()
                && item.Definition!.BasePowerUpAttributes.Any(a => a.TargetAttribute == Stats.AttackSpeedByWeapon))
            .ToList();

        var randomArmorsGold = itemsLevelAndOption4gold
            .Where(item => item.IsWearable()
                && item.Definition!.BasePowerUpAttributes.Any(a => a.TargetAttribute == Stats.DefenseBase))
            .ToList();

        if (randomArmors.Any() && randomWeapons.Any())
        {
            // Either Weapons or Armors, not both
            return CraftingResult.IncorrectMixItems;
        }

        if (randomArmors.Any() && randomWeaponsGold.Any())
        {
            // Either Weapons or Armors, not both
            return CraftingResult.IncorrectMixItems;
        }

        if (randomArmors.Any() && randomArmorsGold.Any())
        {
            // Either Weapons or Armors, not both
            return CraftingResult.IncorrectMixItems;
        }

        if (randomWeapons.Any() && randomWeaponsGold.Any())
        {
            // Either Weapons or Armors, not both
            return CraftingResult.IncorrectMixItems;
        }

        if (randomWeapons.Any() && randomArmorsGold.Any())
        {
            // Either Weapons or Armors, not both
            return CraftingResult.IncorrectMixItems;
        }

        if (randomArmorsGold.Any() && randomWeaponsGold.Any())
        {
            // Either Weapons or Armors, not both
            return CraftingResult.IncorrectMixItems;
        }

        if (!(randomArmors.Any() || randomWeapons.Any() || randomArmorsGold.Any() || randomWeaponsGold.Any()))
        {
            return CraftingResult.LackingMixItems;
        }

        var hornOfFenrir = inputItems.FirstOrDefault(item => item.Definition?.Name.ValueInNeutralLanguage == "Horn of Fenrir");
        var chaos = inputItems.FirstOrDefault(item => item.Definition?.Name.ValueInNeutralLanguage == "Jewel of Chaos");
        var jewelsOfLife = inputItems.Where(item => item.Definition?.Name.ValueInNeutralLanguage == "Jewel of Life").ToList();
        var lifePieceCount = jewelsOfLife.Sum(CraftingRequiredItemLink.GetAllPieces);

        if (hornOfFenrir is null
            || chaos is null
            || lifePieceCount < 5)
        {
            return CraftingResult.LackingMixItems;
        }

        if (lifePieceCount > 5)
        {
            return CraftingResult.TooManyItems;
        }

        inputItems.Remove(hornOfFenrir);
        inputItems.Remove(chaos);
        jewelsOfLife.ForEach(item => inputItems.Remove(item));
        randomWeapons.ForEach(item => inputItems.Remove(item));
        randomArmors.ForEach(item => inputItems.Remove(item));
        randomWeaponsGold.ForEach(item => inputItems.Remove(item));
        randomArmorsGold.ForEach(item => inputItems.Remove(item));

        if (inputItems.Any())
        {
            return CraftingResult.TooManyItems;
        }

        items.Add(new CraftingRequiredItemLink(hornOfFenrir.GetAsEnumerable(), new TransientItemCraftingRequiredItem { PossibleItems = { hornOfFenrir.Definition! }, MinimumAmount = 1, MaximumAmount = 1, Reference = 1, SuccessResult = MixResult.StaysAsIs }));
        var chaosPieces = new Dictionary<Item, int>(ReferenceEqualityComparer.Instance) { [chaos] = 1 };
        items.Add(new CraftingRequiredItemLink(chaos.GetAsEnumerable(), new TransientItemCraftingRequiredItem { PossibleItems = { chaos.Definition! }, MinimumAmount = 1, MaximumAmount = 1 }, chaosPieces));
        items.Add(new CraftingRequiredItemLink(jewelsOfLife, new TransientItemCraftingRequiredItem { PossibleItems = { jewelsOfLife.First().Definition! }, MinimumAmount = 5, MaximumAmount = 5 }));
        var priceCalculator = new ItemPriceCalculator(player.GameContext.Configuration);
        List<Item> fodder;
        byte reference;
        if (randomWeapons.Any())
        {
            fodder = randomWeapons;
            reference = 2;
        }
        else if (randomArmors.Any())
        {
            fodder = randomArmors;
            reference = 3;
        }
        else if (randomWeaponsGold.Any())
        {
            fodder = randomWeaponsGold;
            reference = 4;
        }
        else
        {
            fodder = randomArmorsGold;
            reference = 4;
        }

        items.Add(new CraftingRequiredItemLink(fodder, new TransientItemCraftingRequiredItem { MinimumAmount = 1, MaximumAmount = 1, Reference = reference }));
        var totalSellingPrice = fodder.Sum(priceCalculator.CalculateSellingPrice);
        var uncappedRate = totalSellingPrice * 100 / 1_000_000;
        var cappedRate = Math.Min(MaximumSuccessRateCap, uncappedRate);
        UpsertFactor(itemFactors, CraftingRateFactorKind.ItemValueContribution, uncappedRate, (uint)Math.Clamp(totalSellingPrice, 0L, uint.MaxValue));
        if (uncappedRate > MaximumSuccessRateCap)
        {
            UpsertFactor(itemFactors, CraftingRateFactorKind.RecipeMaxCapClamp, MaximumSuccessRateCap - uncappedRate, MaximumSuccessRateCap);
        }

        successRateByItems = (byte)cappedRate;

        return null;
    }

    /// <inheritdoc />
    protected override byte GetMaximumRecipeSuccessRate(IList<CraftingRequiredItemLink> requiredItems) => MaximumSuccessRateCap;

    /// <inheritdoc />
    protected override int GetPrice(byte successRate, IList<CraftingRequiredItemLink> requiredItems)
    {
        return 10_000_000;
    }

    /// <inheritdoc/>
    protected override async ValueTask<List<Item>> CreateOrModifyResultItemsAsync(IList<CraftingRequiredItemLink> requiredItems, Player player, byte socketSlot, byte successRate)
    {
        var fenrir = requiredItems.First(i => i.ItemRequirement.Reference == 1).Items.First();
        fenrir.Durability = 255;

        IEnumerable<IncreasableItemOption> fenrirOptions;
        if (requiredItems.Any(i => i.ItemRequirement.Reference == 2))
        {
            fenrirOptions = fenrir.Definition!.PossibleItemOptions.SelectMany(opt =>
                opt.PossibleOptions.Where(o => o.OptionType == ItemOptionTypes.BlackFenrir));
        }
        else if (requiredItems.Any(i => i.ItemRequirement.Reference == 3))
        {
            fenrirOptions = fenrir.Definition!.PossibleItemOptions.SelectMany(opt =>
                opt.PossibleOptions.Where(o => o.OptionType == ItemOptionTypes.BlueFenrir));
        }
        else
        {
            fenrirOptions = fenrir.Definition!.PossibleItemOptions.SelectMany(opt =>
                opt.PossibleOptions.Where(o => o.OptionType == ItemOptionTypes.GoldFenrir));
        }

        foreach (var option in fenrirOptions)
        {
            var optionLink = player.PersistenceContext.CreateNew<ItemOptionLink>();
            optionLink.ItemOption = option;
            fenrir.ItemOptions.Add(optionLink);
        }

        return new List<Item> { fenrir };
    }
}