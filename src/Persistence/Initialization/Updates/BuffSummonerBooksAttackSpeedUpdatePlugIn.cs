// <copyright file="BuffSummonerBooksAttackSpeedUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Increases the base <see cref="Stats.AttackSpeedByWeapon"/> of the three Summoner offhand books
/// (Book of Sahamutt <c>5:21</c>, Book of Neil <c>5:22</c>, Book of Lagle <c>5:23</c>) from 25 to 53,
/// granting +14 net dual-wield attack and magic speed.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.BuffSummonerBooksAttackSpeedUpdatePlugIn_Name), Description = nameof(PlugInResources.BuffSummonerBooksAttackSpeedUpdatePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("64B36503-E83C-4407-99BB-E1869579E68D")]
public class BuffSummonerBooksAttackSpeedUpdatePlugIn : UpdatePlugInBase
{
    /// <summary>
    /// The item group of staffs and Summoner books.
    /// </summary>
    internal const byte StaffAndBookGroup = 5;

    /// <summary>
    /// The updated base weapon attack speed of Summoner offhand books (was 25; +28 base = +14 net when dual-wielding).
    /// </summary>
    internal const float TargetAttackSpeed = 53f;

    private static readonly short[] SummonerBookNumbers = [21, 22, 23];

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInResources.BuffSummonerBooksAttackSpeedUpdatePlugIn_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.BuffSummonerBooksAttackSpeedUpdatePlugIn_Description;

    /// <inheritdoc />
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2027, 1, 2, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        var attackSpeedAttr = Stats.AttackSpeedByWeapon.GetPersistent(gameConfiguration);
        foreach (var bookNumber in SummonerBookNumbers)
        {
            var book = gameConfiguration.Items.FirstOrDefault(i => i.Group == StaffAndBookGroup && i.Number == bookNumber);
            if (book is null)
            {
                continue;
            }

            if (book.BasePowerUpAttributes.FirstOrDefault(pu => pu.TargetAttribute == attackSpeedAttr) is { } speedPowerUp)
            {
                if (speedPowerUp.BaseValue != TargetAttackSpeed)
                {
                    speedPowerUp.BaseValue = TargetAttackSpeed;
                }
            }
            else
            {
                var powerUp = context.CreateNew<ItemBasePowerUpDefinition>();
                powerUp.TargetAttribute = attackSpeedAttr;
                powerUp.BaseValue = TargetAttackSpeed;
                powerUp.AggregateType = AggregateType.AddRaw;
                book.BasePowerUpAttributes.Add(powerUp);
            }
        }

        return ValueTask.CompletedTask;
    }
}
