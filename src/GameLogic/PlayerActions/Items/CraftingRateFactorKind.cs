// <copyright file="CraftingRateFactorKind.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

/// <summary>
/// Identifies a factor which contributes to the authoritative crafting success rate breakdown.
/// </summary>
/// <remarks>
/// These numeric values are part of the frozen client-server wire protocol (<c>F3 73</c>) and must not be renumbered.
/// </remarks>
public enum CraftingRateFactorKind : byte
{
    /// <summary>
    /// The base success rate configured by the recipe.
    /// </summary>
    RecipeBaseRate = 1,

    /// <summary>
    /// The success rate contribution derived from the NPC price value of the input items.
    /// </summary>
    ItemValueContribution = 2,

    /// <summary>
    /// The bonus or penalty from the luck option on an input item.
    /// </summary>
    LuckOptionBonus = 3,

    /// <summary>
    /// The modifier applied for an excellent input item.
    /// </summary>
    ExcellentItemModifier = 4,

    /// <summary>
    /// The modifier applied for an ancient input item.
    /// </summary>
    AncientItemModifier = 5,

    /// <summary>
    /// The modifier applied for a level 380 guardian input item.
    /// </summary>
    Guardian380Modifier = 6,

    /// <summary>
    /// The modifier applied for a socketed input item.
    /// </summary>
    SocketItemModifier = 7,

    /// <summary>
    /// The bonus added by Talisman of Luck pieces.
    /// </summary>
    TalismanOfLuckBonus = 8,

    /// <summary>
    /// The clamping adjustment caused by the recipe's maximum success rate cap.
    /// </summary>
    RecipeMaxCapClamp = 9,

    /// <summary>
    /// The bonus granted while the Crywolf fortress is in peace.
    /// </summary>
    CrywolfPeaceBenefit = 10,

    /// <summary>
    /// The global crafting success rate bonus configured on the server.
    /// </summary>
    ServerGlobalCraftingBonus = 11,

    /// <summary>
    /// The crafting success rate bonus from active character buffs or seals.
    /// </summary>
    CharacterBuffOrSealBonus = 12,

    /// <summary>
    /// The crafting success rate bonus from account VIP grants or other character/map attributes.
    /// </summary>
    CharacterVipOrAttributeBonus = 13,

    /// <summary>
    /// The final clamping adjustment keeping the non-zero rate within 1 to 100 percent.
    /// </summary>
    FinalClamp = 14,
}
