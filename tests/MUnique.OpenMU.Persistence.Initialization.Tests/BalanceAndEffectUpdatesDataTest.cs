// <copyright file="BalanceAndEffectUpdatesDataTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.Skills;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// 3-path tests (fresh DB, existing DB repair, idempotency) for the v1.0.20 Season 6 update plug-ins:
/// <see cref="EnableInfinityArrowSendDurationUpdatePlugIn"/>, <see cref="BuffGoldenFenrirUpdatePlugIn"/>,
/// and <see cref="BuffSummonerBooksAttackSpeedUpdatePlugIn"/>.
/// </summary>
[TestFixture]
internal class BalanceAndEffectUpdatesDataTest
{
    /// <summary>
    /// Verifies that a fresh Season 6 DB has Infinite Arrow <see cref="MagicEffectDefinition.SendDuration"/> enabled.
    /// </summary>
    [Test]
    public async Task FreshDatabaseHasInfinityArrowSendDurationEnabledAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;

        var effect = gameConfiguration.MagicEffects.Single(e => e.Number == (short)MagicEffectNumber.InfiniteArrow);
        Assert.That(effect.SendDuration, Is.True);
    }

    /// <summary>
    /// Verifies that <see cref="EnableInfinityArrowSendDurationUpdatePlugIn"/> repairs an existing DB and is idempotent.
    /// </summary>
    [Test]
    public async Task EnableInfinityArrowUpdateRepairsAndIsIdempotentAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;

        var effect = gameConfiguration.MagicEffects.Single(e => e.Number == (short)MagicEffectNumber.InfiniteArrow);
        effect.SendDuration = false;

        var update = new EnableInfinityArrowSendDurationUpdatePlugIn();
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        Assert.That(effect.SendDuration, Is.True);

        var effectCount = gameConfiguration.MagicEffects.Count;
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        Assert.That(effect.SendDuration, Is.True);
        Assert.That(gameConfiguration.MagicEffects, Has.Count.EqualTo(effectCount));
    }

    /// <summary>
    /// Verifies that a fresh Season 6 DB contains all 9 Golden Fenrir options with unique GUIDs.
    /// </summary>
    [Test]
    public async Task FreshDatabaseHasBuffedGoldenFenrirOptionsAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;

        AssertBuffedGoldenFenrirOptions(gameConfiguration);

        // Fresh DB must already contain Golden Fenrir in InventoryItemUseFeaturePlugIn config and re-running must not change it.
        var plugInConfig = gameConfiguration.PlugInConfigurations
            .FirstOrDefault(c => c.TypeId == typeof(InventoryItemUseFeaturePlugIn).GUID);
        var jsonBefore = plugInConfig?.CustomConfiguration;
        await new BuffGoldenFenrirUpdatePlugIn().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        Assert.That(plugInConfig?.CustomConfiguration, Is.EqualTo(jsonBefore));
        AssertBuffedGoldenFenrirOptions(gameConfiguration);
    }

    /// <summary>
    /// Verifies that <see cref="BuffGoldenFenrirUpdatePlugIn"/> upgrades legacy 4-option Golden Fenrir data,
    /// preserves the 4 original option GUIDs, updates custom <see cref="InventoryItemUseConfiguration"/>,
    /// and is idempotent on re-run.
    /// </summary>
    [Test]
    public async Task BuffGoldenFenrirUpdateRepairsAndIsIdempotentAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;

        var fenrirOptionDef = GetFenrirOptionDefinition(gameConfiguration);
        var originalFourGuids = new Dictionary<Guid, Guid>();
        foreach (var opt in fenrirOptionDef.PossibleOptions.Where(o => o.OptionType == ItemOptionTypes.GoldFenrir).ToList())
        {
            var targetId = opt.PowerUpDefinition!.TargetAttribute!.Id;
            if (targetId == Stats.MaximumHealth.Id || targetId == Stats.MaximumMana.Id)
            {
                originalFourGuids[targetId] = opt.GetId();
                opt.PowerUpDefinition.Boost!.RelatedValues.Single().InputOperand = 0.5f;
            }
            else if (targetId == Stats.PhysicalBaseDmg.Id)
            {
                originalFourGuids[targetId] = opt.GetId();
                opt.PowerUpDefinition.Boost!.RelatedValues.Single().InputOperand = 1f / 12f;
            }
            else if (targetId == Stats.WizardryBaseDmg.Id)
            {
                originalFourGuids[targetId] = opt.GetId();
                opt.PowerUpDefinition.Boost!.RelatedValues.Single().InputOperand = 1f / 25f;
            }
            else
            {
                fenrirOptionDef.PossibleOptions.Remove(opt);
            }
        }

        Assert.That(fenrirOptionDef.PossibleOptions.Count(o => o.OptionType == ItemOptionTypes.GoldFenrir), Is.EqualTo(4));

        // Simulate an existing custom InventoryItemUseConfiguration persisted by DataInitializationBase (with IdReferenceHandler)
        // before Golden Fenrir was added.
        var referenceHandler = new ConfigureNpcTalkPlugInsPlugInBase.IdReferenceHandler();
        var plugInConfig = gameConfiguration.PlugInConfigurations
            .FirstOrDefault(c => c.TypeId == typeof(InventoryItemUseFeaturePlugIn).GUID);
        if (plugInConfig is null)
        {
            plugInConfig = context.CreateNew<PlugInConfiguration>();
            plugInConfig.TypeId = typeof(InventoryItemUseFeaturePlugIn).GUID;
            plugInConfig.IsActive = true;
            gameConfiguration.PlugInConfigurations.Add(plugInConfig);
        }

        var legacyUseConfig = new InventoryItemUseConfiguration();
        var goldEntry = legacyUseConfig.Items.Single(i => i.Group == 13 && i.Number == 37);
        legacyUseConfig.Items.Remove(goldEntry);
        plugInConfig.SetConfiguration(legacyUseConfig, referenceHandler);

        var update = new BuffGoldenFenrirUpdatePlugIn();
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        AssertBuffedGoldenFenrirOptions(gameConfiguration);

        // Verify the 4 pre-existing GoldFenrir option GUIDs were preserved in place.
        foreach (var (targetId, expectedGuid) in originalFourGuids)
        {
            var preserved = fenrirOptionDef.PossibleOptions.Single(o => o.OptionType == ItemOptionTypes.GoldFenrir && o.PowerUpDefinition!.TargetAttribute!.Id == targetId);
            Assert.That(preserved.GetId(), Is.EqualTo(expectedGuid));
        }

        var updatedUseConfig = plugInConfig.GetConfiguration<InventoryItemUseConfiguration>(referenceHandler)!;
        Assert.That(
            updatedUseConfig.Items.Count(i => i.Group == 13 && i.Number == 37 && i.RequiredOptionTypeId == ItemOptionTypes.GoldFenrir.Id),
            Is.EqualTo(1));

        // Re-running must be idempotent.
        var optionCountBefore = fenrirOptionDef.PossibleOptions.Count;
        var configJsonBefore = plugInConfig.CustomConfiguration;
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(fenrirOptionDef.PossibleOptions, Has.Count.EqualTo(optionCountBefore));
        Assert.That(plugInConfig.CustomConfiguration, Is.EqualTo(configJsonBefore));
        AssertBuffedGoldenFenrirOptions(gameConfiguration);

        // Also verify plain JSON (without $id/$values) is upgraded cleanly.
        plugInConfig.SetConfiguration(legacyUseConfig, referenceHandler: null);
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        var upgradedPlainConfig = plugInConfig.GetConfiguration<InventoryItemUseConfiguration>(referenceHandler)!;
        Assert.That(
            upgradedPlainConfig.Items.Count(i => i.Group == 13 && i.Number == 37 && i.RequiredOptionTypeId == ItemOptionTypes.GoldFenrir.Id),
            Is.EqualTo(1));
    }

    /// <summary>
    /// Verifies that a fresh Season 6 DB gives all 3 Summoner offhand books base weapon attack speed 53.
    /// </summary>
    [Test]
    public async Task FreshDatabaseHasBuffedSummonerBookAttackSpeedAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;

        AssertSummonerBookAttackSpeeds(gameConfiguration, 53f);
    }

    /// <summary>
    /// Verifies that <see cref="BuffSummonerBooksAttackSpeedUpdatePlugIn"/> repairs legacy 25 attack speed books and is idempotent.
    /// </summary>
    [Test]
    public async Task BuffSummonerBooksUpdateRepairsAndIsIdempotentAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;

        foreach (var number in new short[] { 21, 22, 23 })
        {
            var book = gameConfiguration.Items.Single(i => i.Group == 5 && i.Number == number);
            book.BasePowerUpAttributes.Single(pu => pu.TargetAttribute == Stats.AttackSpeedByWeapon).BaseValue = 25f;
        }

        AssertSummonerBookAttackSpeeds(gameConfiguration, 25f);

        var update = new BuffSummonerBooksAttackSpeedUpdatePlugIn();
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        AssertSummonerBookAttackSpeeds(gameConfiguration, 53f);

        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        AssertSummonerBookAttackSpeeds(gameConfiguration, 53f);
    }

    private static ItemOptionDefinition GetFenrirOptionDefinition(GameConfiguration gameConfiguration)
    {
        var fenrir = gameConfiguration.Items.Single(i => i.Group == 13 && i.Number == 37);
        return fenrir.PossibleItemOptions.Single();
    }

    private static void AssertBuffedGoldenFenrirOptions(GameConfiguration gameConfiguration)
    {
        var fenrirOptionDef = GetFenrirOptionDefinition(gameConfiguration);
        var allIds = fenrirOptionDef.PossibleOptions.Select(o => o.GetId()).ToList();
        Assert.That(allIds, Is.Unique, "All Fenrir PossibleOptions (Black/Blue/Gold) must have unique GUIDs.");

        var goldOptions = fenrirOptionDef.PossibleOptions.Where(o => o.OptionType == ItemOptionTypes.GoldFenrir).ToList();
        Assert.That(goldOptions, Has.Count.EqualTo(9));

        AssertConstantOption(goldOptions, Stats.AttackDamageIncrease, 1.15f, AggregateType.Multiplicate);
        AssertConstantOption(goldOptions, Stats.DamageReceiveDecrement, 0.85f, AggregateType.Multiplicate);
        AssertConstantOption(goldOptions, Stats.DefenseIgnoreChance, 0.05f, AggregateType.AddRaw);
        AssertConstantOption(goldOptions, Stats.AttackSpeedAny, 10f, AggregateType.AddRaw);

        AssertTotalLevelOption(goldOptions, Stats.MaximumHealth, 1.5f, AggregateType.AddFinal);
        AssertTotalLevelOption(goldOptions, Stats.MaximumMana, 1.5f, AggregateType.AddFinal);
        AssertTotalLevelOption(goldOptions, Stats.PhysicalBaseDmg, 1f / 5f, AggregateType.AddFinal);
        AssertTotalLevelOption(goldOptions, Stats.WizardryBaseDmg, 1f / 5f, AggregateType.AddRaw);
        AssertTotalLevelOption(goldOptions, Stats.CurseBaseDmg, 1f / 5f, AggregateType.AddRaw);
    }

    private static void AssertConstantOption(IReadOnlyList<IncreasableItemOption> goldOptions, AttributeDefinition target, float expectedValue, AggregateType expectedAggregate)
    {
        var option = goldOptions.Single(o => o.PowerUpDefinition?.TargetAttribute == target);
        Assert.That(option.Number, Is.EqualTo(4));
        Assert.That(option.PowerUpDefinition!.Boost!.ConstantValue.Value, Is.EqualTo(expectedValue).Within(0.0001f));
        Assert.That(option.PowerUpDefinition.Boost.ConstantValue.AggregateType, Is.EqualTo(expectedAggregate));
        Assert.That(option.PowerUpDefinition.Boost.RelatedValues, Is.Empty);
    }

    private static void AssertTotalLevelOption(IReadOnlyList<IncreasableItemOption> goldOptions, AttributeDefinition target, float expectedMultiplier, AggregateType expectedAggregate)
    {
        var option = goldOptions.Single(o => o.PowerUpDefinition?.TargetAttribute == target);
        Assert.That(option.Number, Is.EqualTo(4));
        Assert.That(option.PowerUpDefinition!.Boost!.ConstantValue.Value, Is.EqualTo(0f));
        Assert.That(option.PowerUpDefinition.Boost.ConstantValue.AggregateType, Is.EqualTo(expectedAggregate));
        var relationship = option.PowerUpDefinition.Boost.RelatedValues.Single();
        Assert.That(relationship.InputAttribute, Is.EqualTo(Stats.TotalLevel));
        Assert.That(relationship.InputOperator, Is.EqualTo(InputOperator.Multiply));
        Assert.That(relationship.InputOperand, Is.EqualTo(expectedMultiplier).Within(0.0001f));
    }

    private static void AssertSummonerBookAttackSpeeds(GameConfiguration gameConfiguration, float expectedSpeed)
    {
        foreach (var number in new short[] { 21, 22, 23 })
        {
            var book = gameConfiguration.Items.Single(i => i.Group == 5 && i.Number == number);
            var speedPowerUp = book.BasePowerUpAttributes.Single(pu => pu.TargetAttribute == Stats.AttackSpeedByWeapon);
            Assert.That(speedPowerUp.BaseValue, Is.EqualTo(expectedSpeed), $"Book 5:{number}");
        }
    }

    private static async Task<(IContext Context, GameConfiguration GameConfiguration)> CreateSeason6ConfigurationAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory());
        await dataInitialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);

        var context = contextProvider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        return (context, gameConfiguration);
    }
}
