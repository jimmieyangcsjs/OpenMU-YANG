// <copyright file="CraftingRateBreakdown.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

/// <summary>
/// Describes the authoritative server-side success rate formula breakdown, pricing, taxes,
/// failure consequence, and readiness flags for a crafting recipe.
/// </summary>
/// <param name="MixNumber">The crafting recipe number.</param>
/// <param name="FinalSuccessRate">The final success rate in percent (0 to 100).</param>
/// <param name="MaxRecipeSuccessRate">The maximum success rate cap of the recipe in percent (0 to 100).</param>
/// <param name="BaseSuccessRate">The base success rate of the recipe before modifiers and bonuses in percent (0 to 100).</param>
/// <param name="TaxPercent">The applicable Castle Siege Chaos Machine tax percentage (0 to 3).</param>
/// <param name="CanCraft">Whether all requirements are met and the player can execute the mix.</param>
/// <param name="ProtectedByAssemblyTalisman">Whether a Talisman of Chaos Assembly protects the primary item on failure.</param>
/// <param name="IsTaxExempt">Whether the player is exempt from Castle Siege tax.</param>
/// <param name="IsNpcMatched">Whether the currently opened NPC owns the recipe.</param>
/// <param name="BasePriceZen">The untaxed crafting cost in zen.</param>
/// <param name="TotalPriceWithTaxZen">The total crafting cost including Castle Siege tax in zen.</param>
/// <param name="RunCount">The number of crafting runs covered by the breakdown.</param>
/// <param name="FailConsequence">The consequence for the primary item if the mix fails.</param>
/// <param name="ErrorCode">The error code describing why the mix cannot proceed, or <see cref="CraftingPreviewErrorCode.Ok"/>.</param>
/// <param name="Factors">The ordered list of contributing rate factors (at most 16 on the wire).</param>
public sealed record CraftingRateBreakdown(
    ushort MixNumber,
    byte FinalSuccessRate,
    byte MaxRecipeSuccessRate,
    byte BaseSuccessRate,
    byte TaxPercent,
    bool CanCraft,
    bool ProtectedByAssemblyTalisman,
    bool IsTaxExempt,
    bool IsNpcMatched,
    uint BasePriceZen,
    uint TotalPriceWithTaxZen,
    byte RunCount,
    CraftingFailConsequence FailConsequence,
    CraftingPreviewErrorCode ErrorCode,
    IReadOnlyList<CraftingRateFactor> Factors)
{
    /// <summary>
    /// The maximum number of factor entries encoded in the <c>F3 73</c> packet.
    /// </summary>
    public const int MaximumFactorCount = 16;

    /// <summary>
    /// Creates an empty breakdown representing a missing, unmatched, or invalid crafting state.
    /// </summary>
    /// <param name="mixNumber">The crafting recipe number.</param>
    /// <param name="isNpcMatched">Whether the currently opened NPC owns the recipe.</param>
    /// <param name="errorCode">The error code.</param>
    /// <param name="taxPercent">The applicable tax percent.</param>
    /// <param name="isTaxExempt">Whether the player is exempt from Castle Siege tax.</param>
    /// <returns>The empty breakdown.</returns>
    public static CraftingRateBreakdown Empty(
        ushort mixNumber,
        bool isNpcMatched,
        CraftingPreviewErrorCode errorCode,
        byte taxPercent = 0,
        bool isTaxExempt = false)
    {
        return new CraftingRateBreakdown(
            mixNumber,
            FinalSuccessRate: 0,
            MaxRecipeSuccessRate: 100,
            BaseSuccessRate: 0,
            taxPercent,
            CanCraft: false,
            ProtectedByAssemblyTalisman: false,
            isTaxExempt,
            isNpcMatched,
            BasePriceZen: 0,
            TotalPriceWithTaxZen: 0,
            RunCount: 0,
            CraftingFailConsequence.DisappearAll,
            errorCode,
            []);
    }
}
