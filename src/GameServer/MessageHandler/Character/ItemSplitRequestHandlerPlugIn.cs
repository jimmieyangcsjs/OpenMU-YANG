// <copyright file="ItemSplitRequestHandlerPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.MessageHandler.Character;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Packet handler for the extended stack split request packet (<c>C1 08 F3 71</c>).
/// </summary>
/// <remarks>
/// Wire layout (8 bytes, Little-Endian):
/// <c>[0]=0xC1, [1]=0x08, [2]=0xF3, [3]=0x71, [4]=storage (0=Inventory), [5]=sourceSlot, [6]=targetSlot (or 0xFF auto-pick), [7]=splitCount</c>.
/// </remarks>
[PlugIn]
[Display(Name = nameof(PlugInResources.ItemSplitRequestHandlerPlugIn_Name), Description = nameof(PlugInResources.ItemSplitRequestHandlerPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("83EED92D-4C47-4689-A6D0-46C351A10113")]
[MinimumClient(106, 3, ClientLanguage.Invariant)]
[BelongsToGroup(CharacterGroupHandlerPlugIn.GroupKey)]
internal class ItemSplitRequestHandlerPlugIn : ISubPacketHandlerPlugIn
{
    /// <summary>
    /// The packet sub-code under <see cref="CharacterGroupHandlerPlugIn.GroupKey"/> (<c>0xF3</c>).
    /// </summary>
    internal const byte SubCode = 0x71;

    /// <summary>
    /// The exact wire length of the request packet.
    /// </summary>
    internal const int PacketLength = 8;

    private const byte HeaderType = 0xC1;

    private readonly ItemSplitAction _itemSplitAction = new();

    /// <inheritdoc />
    public bool IsEncryptionExpected => false;

    /// <inheritdoc />
    public byte Key => SubCode;

    /// <inheritdoc />
    public async ValueTask HandlePacketAsync(Player player, Memory<byte> packet)
    {
        if (packet.Length != PacketLength)
        {
            return;
        }

        var span = packet.Span;
        if (span[0] != HeaderType
            || span[1] != PacketLength
            || span[2] != CharacterGroupHandlerPlugIn.GroupKey
            || span[3] != SubCode)
        {
            return;
        }

        var storage = span[4];
        var sourceSlot = span[5];
        var targetSlot = span[6];
        var splitCount = span[7];
        await this._itemSplitAction.SplitItemAsync(player, storage, sourceSlot, targetSlot, splitCount).ConfigureAwait(false);
    }
}
