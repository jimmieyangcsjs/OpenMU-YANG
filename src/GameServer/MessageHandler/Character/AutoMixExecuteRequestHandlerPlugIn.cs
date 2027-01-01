// <copyright file="AutoMixExecuteRequestHandlerPlugIn.cs" company="MUnique">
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
/// Packet handler for <c>F3 72</c> (<c>AutoMixExecuteRequest</c>).
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.AutoMixExecuteRequestHandlerPlugIn_Name), Description = nameof(PlugInResources.AutoMixExecuteRequestHandlerPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("E08FBAE7-5633-4774-BDEF-88FB8FA0FD52")]
[BelongsToGroup(CharacterGroupHandlerPlugIn.GroupKey)]
[MinimumClient(106, 3, ClientLanguage.Invariant)]
internal class AutoMixExecuteRequestHandlerPlugIn : ISubPacketHandlerPlugIn
{
    private readonly AutoMixAction _autoMixAction = new();

    /// <inheritdoc />
    public bool IsEncryptionExpected => false;

    /// <inheritdoc />
    public byte Key => CraftingFormulaPreviewCodec.AutoMixExecuteSubCode;

    /// <inheritdoc />
    public async ValueTask HandlePacketAsync(Player player, Memory<byte> packet)
    {
        if (!CraftingFormulaPreviewCodec.TryReadAutoMixRequest(packet, out var request)
            || request.UseChaosAssemblyTalisman > 1
            || request.TalismanOfLuckCount > AutoMixAction.MaximumTalismanOfLuckCount)
        {
            await player.InvokeViewPlugInAsync<IShowItemCraftingResultPlugIn>(p => p.ShowResultAsync(CraftingResult.IncorrectMixItems, null)).ConfigureAwait(false);
            await player.InvokeViewPlugInAsync<IShowCraftingFormulaPreviewPlugIn>(
                p => p.ShowCraftingFormulaPreviewAsync(
                    CraftingRateBreakdown.Empty(request.MixNumber, isNpcMatched: false, CraftingPreviewErrorCode.InvalidSelection))).ConfigureAwait(false);
            return;
        }

        await this._autoMixAction.ExecuteAutoMixAsync(
            player,
            request.MixNumber,
            request.SocketSlot,
            request.TalismanOfLuckCount,
            request.UseChaosAssemblyTalisman == 1,
            request.SelectedSlots).ConfigureAwait(false);
    }
}
