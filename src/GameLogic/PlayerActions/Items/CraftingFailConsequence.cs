// <copyright file="CraftingFailConsequence.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

/// <summary>
/// Describes what happens to the primary item if a crafting attempt fails.
/// </summary>
/// <remarks>
/// These numeric values are part of the frozen client-server wire protocol (<c>F3 73</c>) and must not be renumbered.
/// </remarks>
public enum CraftingFailConsequence : byte
{
    /// <summary>
    /// All input items disappear on failure.
    /// </summary>
    DisappearAll = 0,

    /// <summary>
    /// The primary item is kept, with its level lowered or reset.
    /// </summary>
    KeepResetLevel0 = 1,

    /// <summary>
    /// The primary item is kept, but downgraded by random levels or option loss.
    /// </summary>
    Downgrade = 2,

    /// <summary>
    /// The primary item stays intact and only the consumed materials are lost.
    /// </summary>
    OnlyMaterialsLost = 3,

    /// <summary>
    /// The crafting cannot fail (100 percent success or all items stay as is).
    /// </summary>
    NoFail100Pct = 4,
}
