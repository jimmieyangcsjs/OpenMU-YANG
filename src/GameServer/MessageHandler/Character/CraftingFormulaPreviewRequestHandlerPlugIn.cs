// <copyright file="CraftingFormulaPreviewRequestHandlerPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.MessageHandler.Character;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.Views.NPC;
using MUnique.OpenMU.GameServer.RemoteView.NPC;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Packet handler for <c>F3 74</c> (<c>CraftingFormulaPreviewRequest</c>).
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.CraftingFormulaPreviewRequestHandlerPlugIn_Name), Description = nameof(PlugInResources.CraftingFormulaPreviewRequestHandlerPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("F0B20AC8-B1C0-47FC-B50B-CB5A81C2D02E")]
[BelongsToGroup(CharacterGroupHandlerPlugIn.GroupKey)]
[MinimumClient(106, 3, ClientLanguage.Invariant)]
internal class CraftingFormulaPreviewRequestHandlerPlugIn : ISubPacketHandlerPlugIn
{
    private readonly AutoMixAction _autoMixAction = new();

    /// <inheritdoc />
    public bool IsEncryptionExpected => false;

    /// <inheritdoc />
    public byte Key => CraftingFormulaPreviewCodec.FormulaPreviewRequestSubCode;

    /// <inheritdoc />
    public async ValueTask HandlePacketAsync(Player player, Memory<byte> packet)
    {
        if (!CraftingFormulaPreviewCodec.TryReadPreviewRequest(packet, out var request)
            || request.UseChaosAssemblyTalisman > 1
            || request.TalismanOfLuckCount > AutoMixAction.MaximumTalismanOfLuckCount)
        {
            var mixNumber = request.MixNumber;
            await player.InvokeViewPlugInAsync<IShowCraftingFormulaPreviewPlugIn>(
                p => p.ShowCraftingFormulaPreviewAsync(
                    CraftingRateBreakdown.Empty(mixNumber, isNpcMatched: false, CraftingPreviewErrorCode.InvalidSelection))).ConfigureAwait(false);
            return;
        }

        await this._autoMixAction.PreviewFormulaAsync(
            player,
            request.MixNumber,
            request.TalismanOfLuckCount,
            request.UseChaosAssemblyTalisman == 1,
            request.SelectedSlots).ConfigureAwait(false);
    }
}
