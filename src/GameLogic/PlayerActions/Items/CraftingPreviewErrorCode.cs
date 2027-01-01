// <copyright file="CraftingPreviewErrorCode.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

/// <summary>
/// Identifies why a crafting preview or auto-mix request cannot proceed.
/// </summary>
/// <remarks>
/// These numeric values are part of the frozen client-server wire protocol (<c>F3 73</c>) and must not be renumbered.
/// </remarks>
public enum CraftingPreviewErrorCode : byte
{
    /// <summary>
    /// No error; the recipe can be crafted.
    /// </summary>
    Ok = 0,

    /// <summary>
    /// A required primary or referenced item is missing.
    /// </summary>
    MissingPrimary = 1,

    /// <summary>
    /// One or more required materials, jewels, or talismans are missing.
    /// </summary>
    MissingMaterials = 2,

    /// <summary>
    /// The character does not have enough zen for the crafting cost including tax.
    /// </summary>
    InsufficientZen = 3,

    /// <summary>
    /// The player is not interacting with an NPC which owns the requested recipe.
    /// </summary>
    WrongNpc = 4,

    /// <summary>
    /// The selected slots, talisman counts, or item combination are invalid.
    /// </summary>
    InvalidSelection = 5,

    /// <summary>
    /// There is not enough inventory or crafting storage space for the result items.
    /// </summary>
    InventoryFull = 6,
}
