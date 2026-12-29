// <copyright file="UpdateStatsExtendedPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView.Character;

using System.Collections.Frozen;
using System.Runtime.InteropServices;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Views.Character;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The extended implementation of the <see cref="IUpdateStatsPlugIn"/> which is forwarding everything to the game client with specific data packets.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.UpdateStatsExtendedPlugIn_Name), Description = nameof(PlugInResources.UpdateStatsExtendedPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("E9A1CCBE-416F-41BA-8E74-74CBEB7042DD")]
[MinimumClient(106, 3, ClientLanguage.Invariant)]
public class UpdateStatsExtendedPlugIn : UpdateStatsBasePlugIn
{
    private static readonly FrozenDictionary<AttributeDefinition, Func<RemotePlayer, ValueTask>> AttributeChangeActions = new Dictionary<AttributeDefinition, Func<RemotePlayer, ValueTask>>
    {
        { Stats.MaximumHealth, OnMaximumStatsChangedAsync },
        { Stats.MaximumShield, OnMaximumStatsChangedAsync },
        { Stats.MaximumMana, OnMaximumStatsChangedAsync },
        { Stats.MaximumAbility, OnMaximumStatsChangedAsync },
        { Stats.CurrentHealth, OnCurrentStatsChangedAsync },
        { Stats.CurrentShield, OnCurrentStatsChangedAsync },
        { Stats.CurrentMana, OnCurrentStatsChangedAsync },
        { Stats.CurrentAbility, OnCurrentStatsChangedAsync },
        { Stats.AttackSpeed, OnCurrentStatsChangedAsync },
        { Stats.MagicSpeed, OnCurrentStatsChangedAsync },
        { Stats.TotalStrength, OnDerivedStatsChangedAsync },
        { Stats.TotalAgility, OnDerivedStatsChangedAsync },
        { Stats.TotalVitality, OnDerivedStatsChangedAsync },
        { Stats.TotalEnergy, OnDerivedStatsChangedAsync },
        { Stats.TotalLeadership, OnDerivedStatsChangedAsync },
        { Stats.MinimumPhysBaseDmg, OnDerivedStatsChangedAsync },
        { Stats.MaximumPhysBaseDmg, OnDerivedStatsChangedAsync },
        { Stats.BerserkerMinPhysDmgBonus, OnDerivedStatsChangedAsync },
        { Stats.BerserkerMaxPhysDmgBonus, OnDerivedStatsChangedAsync },
        { Stats.MinimumWizBaseDmg, OnDerivedStatsChangedAsync },
        { Stats.MaximumWizBaseDmg, OnDerivedStatsChangedAsync },
        { Stats.BerserkerMinWizDmgBonus, OnDerivedStatsChangedAsync },
        { Stats.BerserkerMaxWizDmgBonus, OnDerivedStatsChangedAsync },
        { Stats.WizardryAttackDamageIncrease, OnDerivedStatsChangedAsync },
        { Stats.MinimumCurseBaseDmg, OnDerivedStatsChangedAsync },
        { Stats.MaximumCurseBaseDmg, OnDerivedStatsChangedAsync },
        { Stats.BerserkerMinCurseDmgBonus, OnDerivedStatsChangedAsync },
        { Stats.BerserkerMaxCurseDmgBonus, OnDerivedStatsChangedAsync },
        { Stats.CurseAttackDamageIncrease, OnDerivedStatsChangedAsync },
        { Stats.DefensePvm, OnDerivedStatsChangedAsync },
        { Stats.GreaterDefenseBonus, OnDerivedStatsChangedAsync },
        { Stats.DefenseDecrement, OnDerivedStatsChangedAsync },
        { Stats.AttackRatePvm, OnDerivedStatsChangedAsync },
        { Stats.AttackRatePvp, OnDerivedStatsChangedAsync },
        { Stats.DefenseRatePvm, OnDerivedStatsChangedAsync },
        { Stats.IncreaseBlockBonus, OnDerivedStatsChangedAsync },
        { Stats.DefenseRatePvp, OnDerivedStatsChangedAsync },
        { Stats.CriticalDamageChance, OnDerivedStatsChangedAsync },
        { Stats.ExcellentDamageChance, OnDerivedStatsChangedAsync },
        { Stats.DoubleDamageChance, OnDerivedStatsChangedAsync },
        { Stats.DefenseIgnoreChance, OnDerivedStatsChangedAsync },
        { Stats.DamageReceiveDecrement, OnDerivedStatsChangedAsync },
        { Stats.SoulBarrierReceiveDecrement, OnDerivedStatsChangedAsync },
        { Stats.DamageReflection, OnDerivedStatsChangedAsync },
        { Stats.FullyReflectDamageAfterHitChance, OnDerivedStatsChangedAsync },
        { Stats.FullyRecoverHealthAfterHitChance, OnDerivedStatsChangedAsync },
        { Stats.FullyRecoverManaAfterHitChance, OnDerivedStatsChangedAsync },
        { Stats.AttackDamageIncrease, OnDerivedStatsChangedAsync },
        { Stats.CriticalDamageBonus, OnDerivedStatsChangedAsync },
        { Stats.ExcellentDamageBonus, OnDerivedStatsChangedAsync },
        { Stats.GreaterDamageBonus, OnDerivedStatsChangedAsync },
        { Stats.FinalDamageBonus, OnDerivedStatsChangedAsync },
        { Stats.SkillDamageBonus, OnDerivedStatsChangedAsync },
        { Stats.ExperienceRate, OnDerivedStatsChangedAsync },
        { Stats.BonusExperienceRate, OnDerivedStatsChangedAsync },
        { Stats.MasterExperienceRate, OnDerivedStatsChangedAsync },
        { Stats.MoneyAmountRate, OnDerivedStatsChangedAsync },
        { Stats.BonusItemDropRate, OnDerivedStatsChangedAsync },
    }.ToFrozenDictionary();

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateStatsExtendedPlugIn"/> class.
    /// </summary>
    /// <param name="player">The player.</param>
    public UpdateStatsExtendedPlugIn(RemotePlayer player)
        : base(player, AttributeChangeActions)
    {
    }

    private static async ValueTask OnMaximumStatsChangedAsync(RemotePlayer player)
    {
        await player.Connection.SendMaximumStatsExtendedAsync(
            (uint)player.Attributes![Stats.MaximumHealth],
            (uint)player.Attributes[Stats.MaximumShield],
            (uint)player.Attributes[Stats.MaximumMana],
            (uint)player.Attributes[Stats.MaximumAbility]).ConfigureAwait(false);
    }

    private static async ValueTask OnCurrentStatsChangedAsync(RemotePlayer player)
    {
        await player.Connection.SendCurrentStatsExtendedAsync(
            (uint)player.Attributes![Stats.CurrentHealth],
            (uint)player.Attributes[Stats.CurrentShield],
            (uint)player.Attributes[Stats.CurrentMana],
            (uint)player.Attributes[Stats.CurrentAbility],
            (ushort)player.Attributes[Stats.AttackSpeed],
            (ushort)player.Attributes[Stats.MagicSpeed]).ConfigureAwait(false);
    }

    private static ValueTask OnDerivedStatsChangedAsync(RemotePlayer player)
        => DerivedStatsSnapshotSender.SendAsync(player);
}
