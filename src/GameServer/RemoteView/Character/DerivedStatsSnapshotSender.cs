// <copyright file="DerivedStatsSnapshotSender.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView.Character;

using System.Buffers.Binary;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Network;

/// <summary>
/// Sends an extended derived character stats snapshot (C1 70 F3 70, v1, 112 bytes) so the game client
/// displays authoritative server-side totals, buffs, wing options, combat rates, and farming multipliers
/// instead of recomputing them locally.
/// </summary>
internal static class DerivedStatsSnapshotSender
{
    /// <summary>
    /// Fixed wire size of the C1 70 F3 70 v1 packet.
    /// </summary>
    public const int PacketLength = 112;

    /// <summary>
    /// Payload schema version.
    /// </summary>
    public const byte ProtocolVersion = 1;

    private const byte PacketTypeC1 = 0xC1;
    private const byte PacketCode = 0xF3;
    private const byte PacketSubCode = 0x70;

    /// <summary>
    /// Sends the current server-calculated stats snapshot to the player's connection.
    /// </summary>
    /// <param name="player">The remote player.</param>
    /// <returns>A <see cref="ValueTask"/> representing the asynchronous send operation.</returns>
    public static async ValueTask SendAsync(RemotePlayer player)
    {
        var connection = player.Connection;
        var attributes = player.Attributes;
        if (connection is null || !connection.Connected || attributes is null || player.SelectedCharacter is null)
        {
            return;
        }

        int WritePacket()
        {
            var span = connection.Output.GetSpan(PacketLength)[..PacketLength];
            span.Clear();
            WriteSnapshot(span, attributes);
            return PacketLength;
        }

        await connection.SendAsync(WritePacket).ConfigureAwait(false);
    }

    private static void WriteSnapshot(Span<byte> span, IAttributeSystem attributes)
    {
        span[0] = PacketTypeC1;
        span[1] = PacketLength;
        span[2] = PacketCode;
        span[3] = PacketSubCode;
        span[4] = ProtocolVersion;
        span[5] = 0;

        var wizMult = MultOrOne(attributes[Stats.WizardryAttackDamageIncrease]);
        var curseMult = MultOrOne(attributes[Stats.CurseAttackDamageIncrease]);
        var defMult = MultOrOne(attributes[Stats.DefenseDecrement]);
        var dmgRecvMult = MultOrOne(attributes[Stats.DamageReceiveDecrement]);
        var dmgIncMult = MultOrOne(attributes[Stats.AttackDamageIncrease]);
        var soulBarrier = Math.Clamp(attributes[Stats.SoulBarrierReceiveDecrement], 0f, 0.9f);

        BinaryPrimitives.WriteUInt16LittleEndian(span[6..8], ClampU16(attributes[Stats.SkillDamageBonus]));

        BinaryPrimitives.WriteUInt32LittleEndian(span[8..12], ClampU32(attributes[Stats.TotalStrength]));
        BinaryPrimitives.WriteUInt32LittleEndian(span[12..16], ClampU32(attributes[Stats.TotalAgility]));
        BinaryPrimitives.WriteUInt32LittleEndian(span[16..20], ClampU32(attributes[Stats.TotalVitality]));
        BinaryPrimitives.WriteUInt32LittleEndian(span[20..24], ClampU32(attributes[Stats.TotalEnergy]));
        BinaryPrimitives.WriteUInt32LittleEndian(span[24..28], ClampU32(attributes[Stats.TotalLeadership]));

        BinaryPrimitives.WriteUInt32LittleEndian(span[28..32], ClampU32(attributes[Stats.MinimumPhysBaseDmg] + attributes[Stats.BerserkerMinPhysDmgBonus]));
        BinaryPrimitives.WriteUInt32LittleEndian(span[32..36], ClampU32(attributes[Stats.MaximumPhysBaseDmg] + attributes[Stats.BerserkerMaxPhysDmgBonus]));
        BinaryPrimitives.WriteUInt32LittleEndian(span[36..40], ClampU32((attributes[Stats.MinimumWizBaseDmg] + attributes[Stats.BerserkerMinWizDmgBonus]) * wizMult));
        BinaryPrimitives.WriteUInt32LittleEndian(span[40..44], ClampU32((attributes[Stats.MaximumWizBaseDmg] + attributes[Stats.BerserkerMaxWizDmgBonus]) * wizMult));
        BinaryPrimitives.WriteUInt32LittleEndian(span[44..48], ClampU32((attributes[Stats.MinimumCurseBaseDmg] + attributes[Stats.BerserkerMinCurseDmgBonus]) * curseMult));
        BinaryPrimitives.WriteUInt32LittleEndian(span[48..52], ClampU32((attributes[Stats.MaximumCurseBaseDmg] + attributes[Stats.BerserkerMaxCurseDmgBonus]) * curseMult));

        BinaryPrimitives.WriteUInt32LittleEndian(span[52..56], ClampU32((attributes[Stats.DefensePvm] + attributes[Stats.GreaterDefenseBonus]) * defMult));
        BinaryPrimitives.WriteUInt32LittleEndian(span[56..60], ClampU32(attributes[Stats.AttackRatePvm]));
        BinaryPrimitives.WriteUInt32LittleEndian(span[60..64], ClampU32(attributes[Stats.AttackRatePvp]));
        BinaryPrimitives.WriteUInt32LittleEndian(span[64..68], ClampU32(attributes[Stats.DefenseRatePvm] + attributes[Stats.IncreaseBlockBonus]));
        BinaryPrimitives.WriteUInt32LittleEndian(span[68..72], ClampU32(attributes[Stats.DefenseRatePvp]));

        BinaryPrimitives.WriteUInt16LittleEndian(span[72..74], ClampBasisPoints(attributes[Stats.CriticalDamageChance]));
        BinaryPrimitives.WriteUInt16LittleEndian(span[74..76], ClampBasisPoints(attributes[Stats.ExcellentDamageChance]));
        BinaryPrimitives.WriteUInt16LittleEndian(span[76..78], ClampBasisPoints(attributes[Stats.DoubleDamageChance]));
        BinaryPrimitives.WriteUInt16LittleEndian(span[78..80], ClampBasisPoints(attributes[Stats.DefenseIgnoreChance]));
        BinaryPrimitives.WriteUInt16LittleEndian(span[80..82], ClampBasisPoints(1f - dmgRecvMult));
        BinaryPrimitives.WriteUInt16LittleEndian(span[82..84], ClampBasisPoints(soulBarrier));
        BinaryPrimitives.WriteUInt16LittleEndian(span[84..86], ClampBasisPoints(attributes[Stats.DamageReflection]));
        BinaryPrimitives.WriteUInt16LittleEndian(span[86..88], ClampBasisPoints(attributes[Stats.FullyReflectDamageAfterHitChance]));
        BinaryPrimitives.WriteUInt16LittleEndian(span[88..90], ClampBasisPoints(attributes[Stats.FullyRecoverHealthAfterHitChance]));
        BinaryPrimitives.WriteUInt16LittleEndian(span[90..92], ClampBasisPoints(attributes[Stats.FullyRecoverManaAfterHitChance]));
        BinaryPrimitives.WriteUInt16LittleEndian(span[92..94], ClampU16(MathF.Round(dmgIncMult * 100f)));
        BinaryPrimitives.WriteUInt16LittleEndian(span[94..96], ClampU16(attributes[Stats.CriticalDamageBonus]));
        BinaryPrimitives.WriteUInt16LittleEndian(span[96..98], ClampU16(attributes[Stats.ExcellentDamageBonus]));
        BinaryPrimitives.WriteUInt16LittleEndian(span[98..100], ClampU16(attributes[Stats.GreaterDamageBonus]));
        BinaryPrimitives.WriteUInt16LittleEndian(span[100..102], ClampU16(attributes[Stats.FinalDamageBonus]));
        BinaryPrimitives.WriteUInt16LittleEndian(span[102..104], ClampBasisPoints(attributes[Stats.BonusExperienceRate]));
        BinaryPrimitives.WriteUInt16LittleEndian(span[104..106], ClampU16(MathF.Round(attributes[Stats.MasterExperienceRate] * 100f)));
        BinaryPrimitives.WriteUInt16LittleEndian(span[106..108], ClampU16(MathF.Round(MultOrOne(attributes[Stats.MoneyAmountRate]) * 100f)));
        BinaryPrimitives.WriteUInt16LittleEndian(span[108..110], ClampBasisPoints(attributes[Stats.BonusItemDropRate]));
        BinaryPrimitives.WriteUInt16LittleEndian(span[110..112], ClampU16(MathF.Round(attributes[Stats.ExperienceRate] * 100f)));
    }

    private static float MultOrOne(float value) => float.IsFinite(value) && value > 0f ? value : 1f;

    private static uint ClampU32(float value) => !float.IsFinite(value) || value <= 0f ? 0u : (uint)Math.Clamp(value, 0f, uint.MaxValue);

    private static ushort ClampU16(float value) => !float.IsFinite(value) || value <= 0f ? (ushort)0 : (ushort)Math.Clamp(value, 0f, ushort.MaxValue);

    private static ushort ClampBasisPoints(float fraction) => !float.IsFinite(fraction) || fraction <= 0f ? (ushort)0 : (ushort)Math.Clamp(MathF.Round(fraction * 10000f), 0f, ushort.MaxValue);
}
