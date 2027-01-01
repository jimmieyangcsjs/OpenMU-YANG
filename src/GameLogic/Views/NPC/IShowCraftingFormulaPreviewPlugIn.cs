// <copyright file="IShowCraftingFormulaPreviewPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Views.NPC;

using MUnique.OpenMU.GameLogic.PlayerActions.Items;

/// <summary>
/// Interface of a view whose implementation sends the authoritative crafting formula breakdown (<c>F3 73</c>)
/// to clients which support the extended mix workbench protocol.
/// </summary>
public interface IShowCraftingFormulaPreviewPlugIn : IViewPlugIn
{
    /// <summary>
    /// Sends the crafting formula preview breakdown to the player's client.
    /// </summary>
    /// <param name="breakdown">The authoritative rate and pricing breakdown.</param>
    ValueTask ShowCraftingFormulaPreviewAsync(CraftingRateBreakdown breakdown);
}
