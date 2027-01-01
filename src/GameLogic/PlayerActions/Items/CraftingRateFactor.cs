// <copyright file="CraftingRateFactor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

/// <summary>
/// Represents a single factor entry in a <see cref="CraftingRateBreakdown"/>.
/// </summary>
/// <param name="Kind">The kind of factor.</param>
/// <param name="DeltaBasisPoints">The signed contribution in basis points (100 basis points = 1 percent).</param>
/// <param name="Param">An optional contextual parameter (e.g. item count, zen value, or cap percentage).</param>
public readonly record struct CraftingRateFactor(CraftingRateFactorKind Kind, short DeltaBasisPoints, uint Param = 0)
{
    /// <summary>
    /// Converts a percentage-point delta into basis points, clamped to <see cref="short"/> bounds.
    /// </summary>
    /// <param name="percentDelta">The delta in whole percentage points.</param>
    /// <returns>The delta in basis points.</returns>
    public static short PercentToBasisPoints(long percentDelta)
    {
        return (short)Math.Clamp(percentDelta * 100L, short.MinValue, short.MaxValue);
    }
}
