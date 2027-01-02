// <copyright file="BuffGoldenFenrirUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Attributes;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.Items;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Updates Golden Fenrir options to the v1.0.20 balance profile (9 stats including +15% damage, -15% damage received,
/// +5% ignore defense, +10 attack/magic speed, +1.5*TotalLevel HP/MP, and +TotalLevel/5 Phys/Wiz/Curse base damage)
/// and ensures custom <see cref="InventoryItemUseFeaturePlugIn"/> configurations include Golden Fenrir.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.BuffGoldenFenrirUpdatePlugIn_Name), Description = nameof(PlugInResources.BuffGoldenFenrirUpdatePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("B9F648FA-BAAC-471D-82F8-91BF8202F6D6")]
public class BuffGoldenFenrirUpdatePlugIn : UpdatePlugInBase
{
    private const int GoldFenrirOptionNumber = 4;
    private const byte GoldFenrirExclusiveGroup = 4;

    private static readonly GoldFenrirOptionSpec[] TargetOptions =
    [
        new(Stats.AttackDamageIncrease, AggregateType.Multiplicate, 1.15f, null, SubNumber: 4),
        new(Stats.DamageReceiveDecrement, AggregateType.Multiplicate, 0.85f, null, SubNumber: 4),
        new(Stats.DefenseIgnoreChance, AggregateType.AddRaw, 0.05f, null, SubNumber: 4),
        new(Stats.AttackSpeedAny, AggregateType.AddRaw, 10f, null, SubNumber: 4),
        new(Stats.MaximumHealth, AggregateType.AddFinal, 0f, 1.5f, SubNumber: 0),
        new(Stats.MaximumMana, AggregateType.AddFinal, 0f, 1.5f, SubNumber: 0),
        new(Stats.PhysicalBaseDmg, AggregateType.AddFinal, 0f, 1f / 5f, SubNumber: 0),
        new(Stats.WizardryBaseDmg, AggregateType.AddRaw, 0f, 1f / 5f, SubNumber: 0),
        new(Stats.CurseBaseDmg, AggregateType.AddRaw, 0f, 1f / 5f, SubNumber: 4),
    ];

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInResources.BuffGoldenFenrirUpdatePlugIn_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.BuffGoldenFenrirUpdatePlugIn_Description;

    /// <inheritdoc />
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2027, 1, 2, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    public override IEnumerable<UpdateDependency> DependsOn =>
    [
        typeof(FixHorseFenrirOptionsSoulBarrierPlugIn).GUID,
        typeof(AddWornHorseshoeUpdatePlugIn).GUID,
    ];

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        UpdateGoldFenrirOptions(context, gameConfiguration);
        EnsureInventoryItemUseConfiguration(gameConfiguration);
        return ValueTask.CompletedTask;
    }

    private static void UpdateGoldFenrirOptions(IContext context, GameConfiguration gameConfiguration)
    {
        var fenrirItem = gameConfiguration.Items.FirstOrDefault(i => i.Group == ItemConstants.Fenrir.Group && i.Number == ItemConstants.Fenrir.Number);
        var fenrirOptionDef = fenrirItem?.PossibleItemOptions.FirstOrDefault(o => o.PossibleOptions.Any(p => p.OptionType == ItemOptionTypes.GoldFenrir))
            ?? gameConfiguration.ItemOptions.FirstOrDefault(o => o.PossibleOptions.Any(p => p.OptionType == ItemOptionTypes.GoldFenrir));
        if (fenrirOptionDef is null)
        {
            return;
        }

        var goldOptionType = gameConfiguration.ItemOptionTypes.FirstOrDefault(t => t == ItemOptionTypes.GoldFenrir);
        if (goldOptionType is null)
        {
            return;
        }

        var totalLevelAttr = Stats.TotalLevel.GetPersistent(gameConfiguration);
        var desiredTargetIds = TargetOptions.Select(o => o.TargetAttribute.Id).ToHashSet();

        // Remove any obsolete GoldFenrir options outside the 9-option profile.
        var obsoleteOptions = fenrirOptionDef.PossibleOptions
            .Where(o => o.OptionType == ItemOptionTypes.GoldFenrir
                        && (o.PowerUpDefinition?.TargetAttribute is null || !desiredTargetIds.Contains(o.PowerUpDefinition.TargetAttribute.Id)))
            .ToList();
        foreach (var obsolete in obsoleteOptions)
        {
            fenrirOptionDef.PossibleOptions.Remove(obsolete);
        }

        foreach (var spec in TargetOptions)
        {
            var persistentTarget = spec.TargetAttribute.GetPersistent(gameConfiguration);
            var existing = fenrirOptionDef.PossibleOptions.FirstOrDefault(o =>
                o.OptionType == ItemOptionTypes.GoldFenrir
                && o.PowerUpDefinition?.TargetAttribute == persistentTarget);

            if (existing is null)
            {
                existing = context.CreateNew<IncreasableItemOption>();
                if (spec.SubNumber == 0)
                {
                    existing.SetGuid(ItemOptionDefinitionNumbers.Fenrir, spec.TargetAttribute.Id.ExtractFirstTwoBytes());
                }
                else
                {
                    existing.SetGuid(ItemOptionDefinitionNumbers.Fenrir, spec.TargetAttribute.Id.ExtractFirstTwoBytes(), spec.SubNumber);
                }

                existing.OptionType = goldOptionType;
                existing.Number = GoldFenrirOptionNumber;
                existing.PowerUpDefinition = context.CreateNew<PowerUpDefinition>();
                existing.PowerUpDefinition.TargetAttribute = persistentTarget;
                existing.PowerUpDefinition.Boost = context.CreateNew<PowerUpDefinitionValue>();
                fenrirOptionDef.PossibleOptions.Add(existing);
            }
            else if (existing.Number != GoldFenrirOptionNumber)
            {
                existing.Number = GoldFenrirOptionNumber;
            }

            existing.PowerUpDefinition ??= context.CreateNew<PowerUpDefinition>();
            if (existing.PowerUpDefinition.TargetAttribute != persistentTarget)
            {
                existing.PowerUpDefinition.TargetAttribute = persistentTarget;
            }

            existing.PowerUpDefinition.Boost ??= context.CreateNew<PowerUpDefinitionValue>();
            var boost = existing.PowerUpDefinition.Boost;
            if (boost.ConstantValue.Value != spec.ConstantValue)
            {
                boost.ConstantValue.Value = spec.ConstantValue;
            }

            if (boost.ConstantValue.AggregateType != spec.AggregateType)
            {
                boost.ConstantValue.AggregateType = spec.AggregateType;
            }

            if (spec.TotalLevelMultiplier is { } multiplier)
            {
                var relationship = boost.RelatedValues.FirstOrDefault(r => r.InputAttribute == totalLevelAttr);
                var extraRelationships = boost.RelatedValues.Where(r => r != relationship).ToList();
                foreach (var extra in extraRelationships)
                {
                    boost.RelatedValues.Remove(extra);
                }

                if (relationship is null)
                {
                    relationship = context.CreateNew<AttributeRelationship>();
                    relationship.SetGuid(ItemOptionDefinitionNumbers.Fenrir, spec.TargetAttribute.Id.ExtractFirstTwoBytes(), 0);
                    relationship.InputAttribute = totalLevelAttr;
                    relationship.InputOperator = InputOperator.Multiply;
                    relationship.InputOperand = multiplier;
                    boost.RelatedValues.Add(relationship);
                }
                else
                {
                    if (relationship.InputOperator != InputOperator.Multiply)
                    {
                        relationship.InputOperator = InputOperator.Multiply;
                    }

                    if (relationship.InputOperand != multiplier)
                    {
                        relationship.InputOperand = multiplier;
                    }
                }
            }
            else if (boost.RelatedValues.Count > 0)
            {
                boost.RelatedValues.Clear();
            }
        }
    }

    private static void EnsureInventoryItemUseConfiguration(GameConfiguration gameConfiguration)
    {
        var plugInConfig = gameConfiguration.PlugInConfigurations
            .FirstOrDefault(c => c.TypeId == typeof(InventoryItemUseFeaturePlugIn).GUID);
        if (plugInConfig is null || string.IsNullOrWhiteSpace(plugInConfig.CustomConfiguration))
        {
            // Without a stored custom configuration, InventoryItemUseFeaturePlugIn uses its default which already includes Golden Fenrir.
            return;
        }

        var referenceHandler = new ConfigureNpcTalkPlugInsPlugInBase.IdReferenceHandler();
        var configuration = plugInConfig.GetConfiguration<InventoryItemUseConfiguration>(referenceHandler);
        if (configuration is null)
        {
            return;
        }

        var alreadyPresent = configuration.Items.Any(item =>
            item.Group == ItemConstants.Fenrir.Group
            && item.Number == ItemConstants.Fenrir.Number
            && item.RequiredOptionTypeId == ItemOptionTypes.GoldFenrir.Id);
        if (alreadyPresent)
        {
            return;
        }

        configuration.Items.Add(new InventoryUsedItemIdentifier
        {
            Group = ItemConstants.Fenrir.Group,
            Number = ItemConstants.Fenrir.Number ?? 37,
            ExclusiveGroup = GoldFenrirExclusiveGroup,
            RequiredOptionTypeId = ItemOptionTypes.GoldFenrir.Id,
        });
        plugInConfig.SetConfiguration(configuration, referenceHandler);
    }

    private sealed record GoldFenrirOptionSpec(
        AttributeDefinition TargetAttribute,
        AggregateType AggregateType,
        float ConstantValue,
        float? TotalLevelMultiplier,
        byte SubNumber);
}
