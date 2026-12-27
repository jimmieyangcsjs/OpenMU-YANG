// <copyright file="DisableConsumableBuffStopByDeathUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.Skills;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Disables <see cref="MagicEffectDefinition.StopByDeath"/> for the 9 scrolls,
/// 3 cherry blossom buffs, and 5 Jack O'Lantern buffs so they persist after death.
/// </summary>
[PlugIn]
[Display(Name = PlugInName, Description = PlugInDescription)]
[Guid("3DCB24C9-B3CE-4E9E-812A-3278632F2D9F")]
public class DisableConsumableBuffStopByDeathUpdatePlugIn : UpdatePlugInBase
{
    /// <summary>
    /// The plug-in name.
    /// </summary>
    internal const string PlugInName = "保留死亡后的卷轴/樱花/南瓜灯 Buff";

    /// <summary>
    /// The plug-in description.
    /// </summary>
    internal const string PlugInDescription = "将 9 种卷轴、3 种樱花道具与 5 种南瓜灯效果的 StopByDeath 设为 false，使其在角色死亡后保留并支持持久化。";

    /// <summary>
    /// The effect numbers updated by this plug-in.
    /// </summary>
    internal static readonly IReadOnlySet<short> TargetEffectNumbers = new HashSet<short>
    {
        // 9 Scrolls (14/72..77, 97, 98, 140)
        (short)MagicEffectNumber.ScrollOfQuickness,
        (short)MagicEffectNumber.ScrollOfDefense,
        (short)MagicEffectNumber.ScrollOfWrath,
        (short)MagicEffectNumber.ScrollOfWizardry,
        (short)MagicEffectNumber.ScrollOfHealth,
        (short)MagicEffectNumber.ScrollOfMana,
        (short)MagicEffectNumber.ScrollOfBattle,
        (short)MagicEffectNumber.ScrollOfStrength,
        (short)MagicEffectNumber.ScrollOfHealing,

        // 3 Cherry Blossom items (14/85..87)
        (short)MagicEffectNumber.CherryBlossomWine,
        (short)MagicEffectNumber.CherryBlossomRiceCake,
        (short)MagicEffectNumber.CherryBlossomFlowerPetal,

        // 5 Jack O'Lantern items (14/46..50)
        (short)MagicEffectNumber.JackOlanternBlessing,
        (short)MagicEffectNumber.JackOlanternWrath,
        (short)MagicEffectNumber.JackOlanternCry,
        (short)MagicEffectNumber.JackOlanternFood,
        (short)MagicEffectNumber.JackOlanternDrink,
    };

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInName;

    /// <inheritdoc />
    public override string Description => PlugInDescription;

    /// <inheritdoc />
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 27, 4, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        foreach (var effect in gameConfiguration.MagicEffects)
        {
            if (TargetEffectNumbers.Contains(effect.Number))
            {
                effect.StopByDeath = false;
            }
        }

        return ValueTask.CompletedTask;
    }
}
