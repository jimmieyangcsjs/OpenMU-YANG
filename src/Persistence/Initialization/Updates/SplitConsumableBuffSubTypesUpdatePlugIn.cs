// <copyright file="SplitConsumableBuffSubTypesUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.Skills;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Splits shared <see cref="MagicEffectDefinition.SubType"/> values for experience seals, damage-rate scrolls,
/// Jack O'Lantern buffs, Cherry Blossom buffs, and Elixirs so that all consumable buffs stack independently.
/// Cross-tier normal/master experience seal exclusion is enforced by <c>ExperienceSealRules</c>.
/// </summary>
[PlugIn]
[Display(Name = PlugInName, Description = PlugInDescription)]
[Guid("08A5629D-5FC9-4216-ACDF-C5658E3BFF0E")]
public class SplitConsumableBuffSubTypesUpdatePlugIn : UpdatePlugInBase
{
    /// <summary>
    /// The plug-in name.
    /// </summary>
    internal const string PlugInName = "拆分消耗品 Buff SubType 以支持自由叠加";

    /// <summary>
    /// The plug-in description.
    /// </summary>
    internal const string PlugInDescription = "为经验印章、战斗/强化卷轴、南瓜灯、樱花道具与五种秘药分配独立 SubType（124~140）；普通/大师印章互斥与职业限制由服务端规则代码强制执行。";

    /// <summary>
    /// Target SubType mapping keyed by <see cref="MagicEffectDefinition.Number"/>.
    /// </summary>
    internal static readonly IReadOnlyDictionary<short, byte> TargetSubTypes = new Dictionary<short, byte>
    {
        // Normal experience seals (stack within tier; excluded against master seals).
        [(short)MagicEffectNumber.SealAscension] = 24,
        [(short)MagicEffectNumber.SealWealth] = 137,
        [(short)MagicEffectNumber.SealOfHealing] = 139,

        // Available to both normal and master classes; stacks freely.
        [(short)MagicEffectNumber.SealSustenance] = 138,

        // Master experience seals (stack within tier; excluded against normal seals).
        [(short)MagicEffectNumber.MasterSealOfAscension] = 124,
        [(short)MagicEffectNumber.MasterSealOfWealth] = 140,

        // Scrolls.
        [(short)MagicEffectNumber.ScrollOfBattle] = 14,
        [(short)MagicEffectNumber.ScrollOfStrength] = 125,

        // Jack O'Lantern buffs.
        [(short)MagicEffectNumber.JackOlanternBlessing] = 16,
        [(short)MagicEffectNumber.JackOlanternWrath] = 126,
        [(short)MagicEffectNumber.JackOlanternCry] = 127,
        [(short)MagicEffectNumber.JackOlanternFood] = 128,
        [(short)MagicEffectNumber.JackOlanternDrink] = 129,

        // Cherry Blossom buffs.
        [(short)MagicEffectNumber.CherryBlossomWine] = 130,
        [(short)MagicEffectNumber.CherryBlossomRiceCake] = 131,
        [(short)MagicEffectNumber.CherryBlossomFlowerPetal] = 132,

        // Elixirs.
        [(short)MagicEffectNumber.ElixirOfStrength] = 26,
        [(short)MagicEffectNumber.ElixirOfAgility] = 133,
        [(short)MagicEffectNumber.ElixirOfVitality] = 134,
        [(short)MagicEffectNumber.ElixirOfEnergy] = 135,
        [(short)MagicEffectNumber.ElixirOfLeadership] = 136,
    };

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInName;

    /// <inheritdoc />
    public override string Description => PlugInDescription;

    /// <inheritdoc />
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 28, 5, 30, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        foreach (var effect in gameConfiguration.MagicEffects)
        {
            if (TargetSubTypes.TryGetValue(effect.Number, out var subType))
            {
                effect.SubType = subType;
            }
        }

        return ValueTask.CompletedTask;
    }
}
