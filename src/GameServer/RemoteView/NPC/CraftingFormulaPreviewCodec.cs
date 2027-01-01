// <copyright file="CraftingFormulaPreviewCodec.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView.NPC;

using System.Buffers.Binary;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;

/// <summary>
/// Binary codec for the frozen <c>F3 72</c>, <c>F3 73</c>, and <c>F3 74</c> Mix Workbench packets.
/// </summary>
internal static class CraftingFormulaPreviewCodec
{
    /// <summary>
    /// The packet header type (<c>C1</c>).
    /// </summary>
    public const byte PacketTypeC1 = 0xC1;

    /// <summary>
    /// The packet group code (<c>0xF3</c>).
    /// </summary>
    public const byte PacketCode = 0xF3;

    /// <summary>
    /// Sub-code for <c>AutoMixExecuteRequest</c> (C→S, <c>11 + slotCount</c> bytes).
    /// </summary>
    public const byte AutoMixExecuteSubCode = 0x72;

    /// <summary>
    /// Sub-code for <c>CraftingFormulaPreview</c> (S→C, <c>24 + factorCount * 8</c> bytes).
    /// </summary>
    public const byte FormulaPreviewSubCode = 0x73;

    /// <summary>
    /// Sub-code for <c>CraftingFormulaPreviewRequest</c> (C→S, <c>10 + slotCount</c> bytes).
    /// </summary>
    public const byte FormulaPreviewRequestSubCode = 0x74;

    /// <summary>
    /// Frozen wire schema version.
    /// </summary>
    public const byte ProtocolVersion = 1;

    /// <summary>
    /// Fixed header size of <c>F3 73</c> before factor entries.
    /// </summary>
    public const int FormulaPreviewHeaderLength = 24;

    /// <summary>
    /// Fixed byte size of each factor entry in <c>F3 73</c>.
    /// </summary>
    public const int FactorEntryLength = 8;

    /// <summary>
    /// Minimum byte length of <c>F3 74</c> (<c>slotCount = 0</c>).
    /// </summary>
    public const int PreviewRequestHeaderLength = 10;

    /// <summary>
    /// Minimum byte length of <c>F3 72</c> (<c>slotCount = 0</c>).
    /// </summary>
    public const int AutoMixRequestHeaderLength = 11;

    /// <summary>
    /// Computes the exact wire byte length of an <c>F3 73</c> packet for the given breakdown.
    /// </summary>
    /// <param name="breakdown">The formula breakdown.</param>
    /// <returns>The wire length in bytes.</returns>
    public static int GetFormulaPreviewLength(CraftingRateBreakdown breakdown)
    {
        var factorCount = Math.Min(breakdown.Factors.Count, CraftingRateBreakdown.MaximumFactorCount);
        return FormulaPreviewHeaderLength + (factorCount * FactorEntryLength);
    }

    /// <summary>
    /// Writes a <see cref="CraftingRateBreakdown"/> into the exact <c>F3 73</c> wire layout.
    /// </summary>
    /// <param name="span">The destination buffer of size <see cref="GetFormulaPreviewLength"/>.</param>
    /// <param name="breakdown">The breakdown to encode.</param>
    /// <returns>The number of bytes written.</returns>
    public static int WriteFormulaPreview(Span<byte> span, CraftingRateBreakdown breakdown)
    {
        var factorCount = Math.Min(breakdown.Factors.Count, CraftingRateBreakdown.MaximumFactorCount);
        var length = FormulaPreviewHeaderLength + (factorCount * FactorEntryLength);
        var target = span[..length];
        target.Clear();

        byte flags = 0;
        if (breakdown.CanCraft)
        {
            flags |= 0x01;
        }

        if (breakdown.ProtectedByAssemblyTalisman)
        {
            flags |= 0x02;
        }

        if (breakdown.IsTaxExempt)
        {
            flags |= 0x04;
        }

        if (breakdown.IsNpcMatched)
        {
            flags |= 0x08;
        }

        target[0] = PacketTypeC1;
        target[1] = (byte)length;
        target[2] = PacketCode;
        target[3] = FormulaPreviewSubCode;
        target[4] = ProtocolVersion;
        BinaryPrimitives.WriteUInt16LittleEndian(target[5..7], breakdown.MixNumber);
        target[7] = Math.Min(breakdown.FinalSuccessRate, (byte)100);
        target[8] = Math.Min(breakdown.MaxRecipeSuccessRate, (byte)100);
        target[9] = Math.Min(breakdown.BaseSuccessRate, (byte)100);
        target[10] = Math.Min(breakdown.TaxPercent, (byte)3);
        target[11] = flags;
        BinaryPrimitives.WriteUInt32LittleEndian(target[12..16], breakdown.BasePriceZen);
        BinaryPrimitives.WriteUInt32LittleEndian(target[16..20], breakdown.TotalPriceWithTaxZen);
        target[20] = breakdown.RunCount;
        target[21] = (byte)breakdown.FailConsequence;
        target[22] = (byte)breakdown.ErrorCode;
        target[23] = (byte)factorCount;

        for (var i = 0; i < factorCount; i++)
        {
            var factor = breakdown.Factors[i];
            var offset = FormulaPreviewHeaderLength + (i * FactorEntryLength);
            target[offset] = (byte)factor.Kind;
            target[offset + 1] = 0;
            BinaryPrimitives.WriteInt16LittleEndian(target[(offset + 2)..(offset + 4)], factor.DeltaBasisPoints);
            BinaryPrimitives.WriteUInt32LittleEndian(target[(offset + 4)..(offset + 8)], factor.Param);
        }

        return length;
    }

    /// <summary>
    /// Attempts to decode an <c>F3 74</c> <c>CraftingFormulaPreviewRequest</c> packet.
    /// </summary>
    /// <param name="packet">The raw packet buffer.</param>
    /// <param name="request">The decoded request fields.</param>
    /// <returns><c>true</c>, if valid; otherwise, <c>false</c>.</returns>
    public static bool TryReadPreviewRequest(ReadOnlyMemory<byte> packet, out PreviewRequest request)
    {
        request = default;
        var span = packet.Span;
        if (span.Length < PreviewRequestHeaderLength
            || span[0] != PacketTypeC1
            || span[2] != PacketCode
            || span[3] != FormulaPreviewRequestSubCode
            || span[4] != ProtocolVersion)
        {
            return false;
        }

        var slotCount = span[9];
        if (slotCount > AutoMixAction.MaximumSelectedSlots || span.Length < PreviewRequestHeaderLength + slotCount)
        {
            return false;
        }

        request = new PreviewRequest(
            BinaryPrimitives.ReadUInt16LittleEndian(span[5..7]),
            span[7],
            span[8],
            packet.Slice(PreviewRequestHeaderLength, slotCount));
        return true;
    }

    /// <summary>
    /// Attempts to decode an <c>F3 72</c> <c>AutoMixExecuteRequest</c> packet.
    /// </summary>
    /// <param name="packet">The raw packet buffer.</param>
    /// <param name="request">The decoded request fields.</param>
    /// <returns><c>true</c>, if valid; otherwise, <c>false</c>.</returns>
    public static bool TryReadAutoMixRequest(ReadOnlyMemory<byte> packet, out AutoMixRequest request)
    {
        request = default;
        var span = packet.Span;
        if (span.Length < AutoMixRequestHeaderLength
            || span[0] != PacketTypeC1
            || span[2] != PacketCode
            || span[3] != AutoMixExecuteSubCode
            || span[4] != ProtocolVersion)
        {
            return false;
        }

        var slotCount = span[10];
        if (slotCount > AutoMixAction.MaximumSelectedSlots || span.Length < AutoMixRequestHeaderLength + slotCount)
        {
            return false;
        }

        request = new AutoMixRequest(
            BinaryPrimitives.ReadUInt16LittleEndian(span[5..7]),
            span[7],
            span[8],
            span[9],
            packet.Slice(AutoMixRequestHeaderLength, slotCount));
        return true;
    }

    /// <summary>
    /// Decoded <c>F3 74</c> request payload.
    /// </summary>
    /// <param name="MixNumber">The mix number.</param>
    /// <param name="TalismanOfLuckCount">The Talisman of Luck count (0..10).</param>
    /// <param name="UseChaosAssemblyTalisman">The Chaos Assembly Talisman flag (0 or 1).</param>
    /// <param name="SelectedSlots">The selected slot bytes.</param>
    internal readonly record struct PreviewRequest(
        ushort MixNumber,
        byte TalismanOfLuckCount,
        byte UseChaosAssemblyTalisman,
        ReadOnlyMemory<byte> SelectedSlots);

    /// <summary>
    /// Decoded <c>F3 72</c> request payload.
    /// </summary>
    /// <param name="MixNumber">The mix number.</param>
    /// <param name="SocketSlot">The target socket slot.</param>
    /// <param name="TalismanOfLuckCount">The Talisman of Luck count (0..10).</param>
    /// <param name="UseChaosAssemblyTalisman">The Chaos Assembly Talisman flag (0 or 1).</param>
    /// <param name="SelectedSlots">The selected slot bytes.</param>
    internal readonly record struct AutoMixRequest(
        ushort MixNumber,
        byte SocketSlot,
        byte TalismanOfLuckCount,
        byte UseChaosAssemblyTalisman,
        ReadOnlyMemory<byte> SelectedSlots);
}
