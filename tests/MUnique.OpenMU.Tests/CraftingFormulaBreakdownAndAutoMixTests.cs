// <copyright file="CraftingFormulaBreakdownAndAutoMixTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Buffers.Binary;
using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.CastleSiege;
using MUnique.OpenMU.GameLogic.Crywolf;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions;
using MUnique.OpenMU.GameLogic.PlayerActions.Craftings;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.GameLogic.Views.NPC;
using MUnique.OpenMU.GameServer.RemoteView.NPC;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Tests for the authoritative Chaos Mix formula breakdown engine, Crywolf peace crafting bonus,
/// Castle Siege tax reporting, <c>F3 72/73/74</c> wire codec, <c>0xFE</c> inspection, and atomic auto-mix
/// against stacked jewels and talismans.
/// </summary>
[TestFixture]
public class CraftingFormulaBreakdownAndAutoMixTests
{
    private GameConfiguration _gameConfiguration = null!;

    private IGameContext _gameContext = null!;

    private InMemoryPersistenceContextProvider _persistenceContextProvider = null!;

    /// <summary>
    /// Initializes a Season 6 configuration and game context for all tests in this fixture.
    /// </summary>
    [OneTimeSetUp]
    public async ValueTask SetupAsync()
    {
        this._persistenceContextProvider = new InMemoryPersistenceContextProvider();
        await new DataInitialization(this._persistenceContextProvider, new NullLoggerFactory()).CreateInitialDataAsync(0, false).ConfigureAwait(false);
        this._gameConfiguration = (await this._persistenceContextProvider.CreateNewConfigurationContext().GetAsync<GameConfiguration>().ConfigureAwait(false)).First();

        var mapInitializer = new MapInitializer(this._gameConfiguration, new NullLogger<MapInitializer>(), NullDropGenerator.Instance, null);
        var gameContext = new GameContext(this._gameConfiguration, this._persistenceContextProvider, mapInitializer, new NullLoggerFactory(), new PlugInManager(null, new NullLoggerFactory(), null, null), NullDropGenerator.Instance, new ConfigurationChangeMediator());
        mapInitializer.PlugInManager = gameContext.PlugInManager;
        mapInitializer.PathFinderPool = gameContext.PathFinderPool;
        this._gameContext = gameContext;
    }

    /// <summary>
    /// Tests <c>+10..+15</c> base rates, modifiers, talisman of luck, and assembly protection breakdown.
    /// </summary>
    /// <param name="mixNumber">The recipe number.</param>
    /// <param name="sourceLevel">The item level before upgrading.</param>
    /// <param name="expectedBaseRate">The expected recipe base rate.</param>
    [TestCase((ushort)3, (byte)9, (byte)60)]
    [TestCase((ushort)4, (byte)10, (byte)60)]
    [TestCase((ushort)22, (byte)11, (byte)55)]
    [TestCase((ushort)23, (byte)12, (byte)55)]
    [TestCase((ushort)49, (byte)13, (byte)50)]
    [TestCase((ushort)50, (byte)14, (byte)50)]
    public async ValueTask Plus10To15BreakdownIncludesModifiersAndTalismansAsync(ushort mixNumber, byte sourceLevel, byte expectedBaseRate)
    {
        var player = await this.CreatePlayerAtNpcAsync(NpcWindow.ChaosMachine, zen: 100_000_000).ConfigureAwait(false);
        var sword = await this.AddInventoryItemAsync(player, this.FindItem(0, 0), sourceLevel, 20).ConfigureAwait(false);
        AddOption(player, sword, ItemOptionTypes.Luck);
        AddOption(player, sword, ItemOptionTypes.Excellent);
        await this.AddStackedInInventoryAsync(player, 12, 15, 255).ConfigureAwait(false);
        await this.AddStackedInInventoryAsync(player, 14, 13, 255).ConfigureAwait(false);
        await this.AddStackedInInventoryAsync(player, 14, 14, 255).ConfigureAwait(false);
        await this.AddStackedInInventoryAsync(player, 14, 53, 255).ConfigureAwait(false);
        await this.AddStackedInInventoryAsync(player, 14, 96, 255).ConfigureAwait(false);

        var breakdown = await new AutoMixAction().PreviewFormulaAsync(
            player,
            mixNumber,
            talismanOfLuckCount: 3,
            useChaosAssemblyTalisman: true,
            new byte[] { sword.ItemSlot }).ConfigureAwait(false);

        Assert.That(breakdown.ErrorCode, Is.EqualTo(CraftingPreviewErrorCode.Ok));
        Assert.That(breakdown.CanCraft, Is.True);
        Assert.That(breakdown.IsNpcMatched, Is.True);
        Assert.That(breakdown.ProtectedByAssemblyTalisman, Is.True);
        Assert.That(breakdown.FailConsequence, Is.EqualTo(CraftingFailConsequence.OnlyMaterialsLost));
        Assert.That(breakdown.BaseSuccessRate, Is.EqualTo(expectedBaseRate));
        Assert.That(breakdown.FinalSuccessRate, Is.EqualTo(expectedBaseRate + 25 - 10 + 3));
        AssertFactor(breakdown, CraftingRateFactorKind.RecipeBaseRate, expectedBaseRate * 100);
        AssertFactor(breakdown, CraftingRateFactorKind.LuckOptionBonus, 2500);
        AssertFactor(breakdown, CraftingRateFactorKind.ExcellentItemModifier, -1000);
        AssertFactor(breakdown, CraftingRateFactorKind.TalismanOfLuckBonus, 300);
        AssertFactorSumMatchesFinalRate(breakdown);
    }

    /// <summary>
    /// Tests Ancient, Guardian 380, and Socket modifiers on a <c>+10</c> upgrade breakdown.
    /// </summary>
    [Test]
    public async ValueTask Plus10BreakdownReportsAncientGuardianAndSocketModifiersAsync()
    {
        var player = await this.CreatePlayerAtNpcAsync(NpcWindow.ChaosMachine, zen: 50_000_000).ConfigureAwait(false);
        var armorDef = this._gameConfiguration.Items.First(i =>
            i.Group == 8
            && i.MaximumSockets > 0);
        var guardianOptionDef = new Persistence.BasicModel.ItemOptionDefinition();
        guardianOptionDef.PossibleOptions.Add(new Persistence.BasicModel.IncreasableItemOption { OptionType = ItemOptionTypes.GuardianOption });
        armorDef.PossibleItemOptions.Add(guardianOptionDef);
        var armor = await this.AddInventoryItemAsync(player, armorDef, level: 9, durability: 50).ConfigureAwait(false);
        armor.SocketCount = 3;
        armor.ItemSetGroups.Add(new Persistence.BasicModel.ItemOfItemSet { AncientSetDiscriminator = 1 });
        await this.AddStackedInInventoryAsync(player, 12, 15, 255).ConfigureAwait(false);
        await this.AddStackedInInventoryAsync(player, 14, 13, 255).ConfigureAwait(false);
        await this.AddStackedInInventoryAsync(player, 14, 14, 255).ConfigureAwait(false);

        CraftingRateBreakdown breakdown;
        try
        {
            breakdown = await new AutoMixAction().PreviewFormulaAsync(player, 3, 0, false, new byte[] { armor.ItemSlot }).ConfigureAwait(false);
        }
        finally
        {
            armorDef.PossibleItemOptions.Remove(guardianOptionDef);
        }

        Assert.That(breakdown.ErrorCode, Is.EqualTo(CraftingPreviewErrorCode.Ok));
        Assert.That(breakdown.ProtectedByAssemblyTalisman, Is.False);
        Assert.That(breakdown.FailConsequence, Is.EqualTo(CraftingFailConsequence.DisappearAll));
        Assert.That(breakdown.FinalSuccessRate, Is.EqualTo(60 - 10 - 10 - 20));
        AssertFactor(breakdown, CraftingRateFactorKind.AncientItemModifier, -1000);
        AssertFactor(breakdown, CraftingRateFactorKind.Guardian380Modifier, -1000);
        AssertFactor(breakdown, CraftingRateFactorKind.SocketItemModifier, -2000);
        AssertFactorSumMatchesFinalRate(breakdown);
    }

    /// <summary>
    /// Tests Level 380 Guardian Option (<c>#36</c>) rate tiers and failure consequence.
    /// </summary>
    /// <param name="itemLevel">The item level.</param>
    /// <param name="expectedRate">The expected success rate.</param>
    [TestCase((byte)4, (byte)50)]
    [TestCase((byte)7, (byte)60)]
    [TestCase((byte)10, (byte)70)]
    public async ValueTask Guardian380BreakdownMatchesLevelTierAsync(byte itemLevel, byte expectedRate)
    {
        var player = await this.CreatePlayerAtNpcAsync(NpcWindow.ChaosMachine, zen: 50_000_000).ConfigureAwait(false);
        var guardianItemDef = this._gameConfiguration.Items.First(i =>
            i.PossibleItemOptions.Any(o => o.PossibleOptions.Any(p => p.OptionType == ItemOptionTypes.GuardianOption)));
        var item = await this.AddInventoryItemAsync(player, guardianItemDef, itemLevel, durability: 50).ConfigureAwait(false);
        AddOption(player, item, ItemOptionTypes.Option);
        await this.AddStackedInInventoryAsync(player, 14, 42, 255).ConfigureAwait(false); // Jewel of Harmony
        await this.AddStackedInInventoryAsync(player, 14, 31, 255).ConfigureAwait(false); // Jewel of Guardian

        var breakdown = await new AutoMixAction().PreviewFormulaAsync(player, 36, 0, false, new byte[] { item.ItemSlot }).ConfigureAwait(false);

        Assert.That(breakdown.ErrorCode, Is.EqualTo(CraftingPreviewErrorCode.Ok));
        Assert.That(breakdown.BaseSuccessRate, Is.EqualTo(expectedRate));
        Assert.That(breakdown.FinalSuccessRate, Is.EqualTo(expectedRate));
        Assert.That(breakdown.BasePriceZen, Is.EqualTo(10_000_000u));
        Assert.That(breakdown.FailConsequence, Is.EqualTo(CraftingFailConsequence.OnlyMaterialsLost));
        AssertFactorSumMatchesFinalRate(breakdown);
    }

    /// <summary>
    /// Tests Wings 1 (<c>#11</c>), Wings 2 (<c>#7</c>), Wings 3 Stage 1 (<c>#38</c>), and Wings 3 Stage 2 (<c>#39</c>) breakdowns.
    /// </summary>
    [Test]
    public async ValueTask Wings1And2And3BreakdownsReportCapsAndConsequencesAsync()
    {
        // First Wings (#11)
        {
            var player = await this.CreatePlayerAtNpcAsync(NpcWindow.ChaosMachine, zen: 50_000_000).ConfigureAwait(false);
            var chaosAxe = await this.AddInventoryItemAsync(player, this.FindItem(2, 6), level: 9, durability: 50).ConfigureAwait(false);
            AddOption(player, chaosAxe, ItemOptionTypes.Option);
            await this.AddStackedInInventoryAsync(player, 12, 15, 255).ConfigureAwait(false);

            var breakdown = await new AutoMixAction().PreviewFormulaAsync(player, 11, 0, false, new byte[] { chaosAxe.ItemSlot }).ConfigureAwait(false);
            Assert.That(breakdown.ErrorCode, Is.EqualTo(CraftingPreviewErrorCode.Ok));
            Assert.That(breakdown.FailConsequence, Is.EqualTo(CraftingFailConsequence.Downgrade));
            Assert.That(breakdown.Factors.Any(f => f.Kind == CraftingRateFactorKind.ItemValueContribution), Is.True);
            AssertFactorSumMatchesFinalRate(breakdown);
        }

        // Second Wings (#7)
        {
            var player = await this.CreatePlayerAtNpcAsync(NpcWindow.ChaosMachine, zen: 50_000_000).ConfigureAwait(false);
            var firstWing = await this.AddInventoryItemAsync(player, this.FindItem(12, 0), level: 9, durability: 200).ConfigureAwait(false);
            await this.AddInventoryItemAsync(player, this.FindItem(13, 14), level: 0, durability: 1).ConfigureAwait(false); // Loch's Feather
            await this.AddStackedInInventoryAsync(player, 12, 15, 255).ConfigureAwait(false);

            var breakdown = await new AutoMixAction().PreviewFormulaAsync(player, 7, 0, false, new byte[] { firstWing.ItemSlot }).ConfigureAwait(false);
            Assert.That(breakdown.ErrorCode, Is.EqualTo(CraftingPreviewErrorCode.Ok));
            Assert.That(breakdown.MaxRecipeSuccessRate, Is.EqualTo(90));
            Assert.That(breakdown.FailConsequence, Is.EqualTo(CraftingFailConsequence.DisappearAll));
            AssertFactorSumMatchesFinalRate(breakdown);
        }

        // Third Wings Stage 1 (#38)
        {
            var player = await this.CreatePlayerAtNpcAsync(NpcWindow.ChaosMachine, zen: 50_000_000).ConfigureAwait(false);
            var secondWing = await this.AddInventoryItemAsync(player, this.FindItem(12, 5), level: 9, durability: 200).ConfigureAwait(false);
            AddOption(player, secondWing, ItemOptionTypes.Option);
            var ancItem = await this.AddInventoryItemAsync(player, this.FindItem(0, 14), level: 9, durability: 50).ConfigureAwait(false);
            AddOption(player, ancItem, ItemOptionTypes.AncientBonus);
            AddOption(player, ancItem, ItemOptionTypes.Option);
            await this.AddStackedInInventoryAsync(player, 12, 15, 255).ConfigureAwait(false);
            await this.AddStackedInInventoryAsync(player, 14, 22, 255).ConfigureAwait(false);
            await this.AddInventoryItemAsync(player, this.FindItem(12, 31), level: 0, durability: 1).ConfigureAwait(false); // Packed Soul

            var breakdown = await new AutoMixAction().PreviewFormulaAsync(player, 38, 0, false, new byte[] { secondWing.ItemSlot, ancItem.ItemSlot }).ConfigureAwait(false);
            Assert.That(breakdown.ErrorCode, Is.EqualTo(CraftingPreviewErrorCode.Ok));
            Assert.That(breakdown.MaxRecipeSuccessRate, Is.EqualTo(60));
            Assert.That(breakdown.FailConsequence, Is.EqualTo(CraftingFailConsequence.Downgrade));
            AssertFactorSumMatchesFinalRate(breakdown);
        }

        // Third Wings Stage 2 (#39)
        {
            var player = await this.CreatePlayerAtNpcAsync(NpcWindow.ChaosMachine, zen: 50_000_000).ConfigureAwait(false);
            var excItem = await this.AddInventoryItemAsync(player, this.FindItem(0, 14), level: 9, durability: 50).ConfigureAwait(false);
            AddOption(player, excItem, ItemOptionTypes.Excellent);
            AddOption(player, excItem, ItemOptionTypes.Option);
            await this.AddStackedInInventoryAsync(player, 12, 15, 255).ConfigureAwait(false);
            await this.AddStackedInInventoryAsync(player, 14, 22, 255).ConfigureAwait(false);
            await this.AddInventoryItemAsync(player, this.FindItem(12, 30), level: 0, durability: 1).ConfigureAwait(false); // Packed Bless
            await this.AddInventoryItemAsync(player, this.FindItem(12, 31), level: 0, durability: 1).ConfigureAwait(false); // Packed Soul
            await this.AddInventoryItemAsync(player, this.FindItem(13, 53), level: 0, durability: 1).ConfigureAwait(false); // Feather of Condor
            await this.AddInventoryItemAsync(player, this.FindItem(13, 52), level: 0, durability: 1).ConfigureAwait(false); // Flame of Condor

            var breakdown = await new AutoMixAction().PreviewFormulaAsync(player, 39, 0, false, new byte[] { excItem.ItemSlot }).ConfigureAwait(false);
            Assert.That(breakdown.ErrorCode, Is.EqualTo(CraftingPreviewErrorCode.Ok));
            Assert.That(breakdown.MaxRecipeSuccessRate, Is.EqualTo(40));
            Assert.That(breakdown.FailConsequence, Is.EqualTo(CraftingFailConsequence.Downgrade));
            AssertFactorSumMatchesFinalRate(breakdown);
        }
    }

    /// <summary>
    /// Tests Fenrir Upgrade (<c>#28</c>) with stacked Jewel of Life and Jewel of Chaos.
    /// </summary>
    [Test]
    public async ValueTask FenrirUpgradeSupportsStackedJewelsAndReports79CapAsync()
    {
        var player = await this.CreatePlayerAtNpcAsync(NpcWindow.ChaosMachine, zen: 50_000_000).ConfigureAwait(false);
        var fenrir = await this.AddInventoryItemAsync(player, this.FindItem(13, 37), level: 0, durability: 255).ConfigureAwait(false);
        var weaponDef = this._gameConfiguration.Items.First(i => i.Group == 0 && i.BasePowerUpAttributes.Any(a => a.TargetAttribute == Stats.AttackSpeedByWeapon));
        var weapon = await this.AddInventoryItemAsync(player, weaponDef, level: 9, durability: 50).ConfigureAwait(false);
        AddOption(player, weapon, ItemOptionTypes.Option);
        var chaosStack = await this.AddStackedInInventoryAsync(player, 12, 15, 255).ConfigureAwait(false);
        var lifeStack = await this.AddStackedInInventoryAsync(player, 14, 16, 255).ConfigureAwait(false);

        var breakdown = await new AutoMixAction().PreviewFormulaAsync(player, 28, 0, false, new byte[] { fenrir.ItemSlot, weapon.ItemSlot }).ConfigureAwait(false);

        Assert.That(breakdown.ErrorCode, Is.EqualTo(CraftingPreviewErrorCode.Ok));
        Assert.That(breakdown.MaxRecipeSuccessRate, Is.EqualTo(79));
        Assert.That(breakdown.BasePriceZen, Is.EqualTo(10_000_000u));
        Assert.That(breakdown.Factors.Any(f => f.Kind == CraftingRateFactorKind.ItemValueContribution), Is.True);
        AssertFactorSumMatchesFinalRate(breakdown);

        var (result, _) = await new AutoMixAction().ExecuteAutoMixAsync(player, 28, 0, 0, false, new byte[] { fenrir.ItemSlot, weapon.ItemSlot }).ConfigureAwait(false);

        Assert.That(result, Is.AnyOf(CraftingResult.Success, CraftingResult.Failed));
        Assert.That(chaosStack.Durability, Is.EqualTo(254));
        Assert.That(lifeStack.Durability, Is.EqualTo(250));
    }

    /// <summary>
    /// Tests that <see cref="CrywolfPlugIn"/> wires peace benefit into <see cref="Stats.CraftingBonusPercentage"/>,
    /// does not double-count on event tickets, and decomposes cleanly alongside buff/seal and attribute bonuses.
    /// </summary>
    [Test]
    public async ValueTask CrywolfPeaceBenefitAndBuffFactorsMatchActualRollWithoutDoubleCountingAsync()
    {
        var gameContext = (GameContext)GameContextTestHelper.CreateGameContext();
        // Copy Season 6 items and mini game definitions for ticket matching.
        foreach (var item in this._gameConfiguration.Items)
        {
            if (gameContext.Configuration.Items.All(i => i.Group != item.Group || i.Number != item.Number))
            {
                gameContext.Configuration.Items.Add(item);
            }
        }

        foreach (var miniGame in this._gameConfiguration.MiniGameDefinitions)
        {
            gameContext.Configuration.MiniGameDefinitions.Add(miniGame);
        }

        var chaosNpc = this._gameConfiguration.Monsters.First(m => m.NpcWindow == NpcWindow.ChaosMachine);
        using (var persistence = gameContext.PersistenceContextProvider.CreateNewTypedContext(typeof(CrywolfData), false, gameContext.Configuration))
        {
            var data = persistence.CreateNew<CrywolfData>();
            data.IsOccupied = false;
            data.LastBattleEnd = DateTime.UtcNow;
            await persistence.SaveChangesAsync().ConfigureAwait(false);
        }

        var plugIn = gameContext.FeaturePlugIns.GetPlugIn<CrywolfPlugIn>() ?? new CrywolfPlugIn();
        plugIn.Configuration = new CrywolfEventDefinition { MapNumber = 999, IsBenefitActive = true, ChaosRateBenefit = 5 };
        if (gameContext.FeaturePlugIns.GetPlugIn<CrywolfPlugIn>() is null)
        {
            gameContext.FeaturePlugIns.AddPlugIn(plugIn, true);
        }

        Assert.That(gameContext.FeaturePlugIns.GetPlugIn<CrywolfPlugIn>(), Is.SameAs(plugIn));
        var player = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        await gameContext.AddPlayerAsync(player).ConfigureAwait(false);
        await plugIn.ExecuteTaskAsync(gameContext).ConfigureAwait(false);

        Assert.That(player.Attributes![Stats.CraftingBonusPercentage], Is.EqualTo(5f));

        // Add a MagicEffect buff (+3) and a raw attribute element (+2).
        var buffElement = new SimpleElement(3f, AggregateType.AddRaw);
        var magicEffect = new MagicEffect(TimeSpan.FromMinutes(5), new MagicEffectDefinition { Number = 200 }, new MagicEffect.ElementWithTarget(buffElement, Stats.CraftingBonusPercentage));
        await player.MagicEffectList.AddEffectAsync(magicEffect).ConfigureAwait(false);
        player.Attributes.AddElement(new SimpleElement(2f, AggregateType.AddRaw), Stats.CraftingBonusPercentage);

        player.OpenedNpc = new NonPlayerCharacter(null!, chaosNpc, null!);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.NpcDialogOpened).ConfigureAwait(false);
        player.TryAddMoney(50_000_000);

        var scroll = await this.AddInventoryItemAsync(player, this.FindItemByName("Scroll of Archangel"), level: 1, durability: 1).ConfigureAwait(false);
        var bone = await this.AddInventoryItemAsync(player, this.FindItemByName("Blood Bone"), level: 1, durability: 1).ConfigureAwait(false);
        var chaosStack = await this.AddStackedInInventoryAsync(player, 12, 15, 255).ConfigureAwait(false);

        var breakdown = await new AutoMixAction().PreviewFormulaAsync(player, 8, 0, false, new byte[] { scroll.ItemSlot, bone.ItemSlot }).ConfigureAwait(false);

        // BC base 80 + Crywolf 5 + Buff 3 + Attr/VIP 2 = 90 (NO double-counted Crywolf!)
        Assert.That(breakdown.ErrorCode, Is.EqualTo(CraftingPreviewErrorCode.Ok));
        Assert.That(breakdown.BaseSuccessRate, Is.EqualTo(80));
        Assert.That(breakdown.FinalSuccessRate, Is.EqualTo(90));
        AssertFactor(breakdown, CraftingRateFactorKind.RecipeBaseRate, 8000);
        AssertFactor(breakdown, CraftingRateFactorKind.CrywolfPeaceBenefit, 500);
        AssertFactor(breakdown, CraftingRateFactorKind.CharacterBuffOrSealBonus, 300);
        AssertFactor(breakdown, CraftingRateFactorKind.CharacterVipOrAttributeBonus, 200);
        AssertFactorSumMatchesFinalRate(breakdown);

        // Verify actual roll executes cleanly and only deducts 1 Chaos from the 255-stack.
        var (result, _) = await new AutoMixAction().ExecuteAutoMixAsync(player, 8, 0, 0, false, new byte[] { scroll.ItemSlot, bone.ItemSlot }).ConfigureAwait(false);
        Assert.That(result, Is.AnyOf(CraftingResult.Success, CraftingResult.Failed));
        Assert.That(chaosStack.Durability, Is.EqualTo(254));

        // Deactivating CrywolfPlugIn removes the +5% benefit.
        gameContext.PlugInManager.RegisterPlugIn<IPeriodicTaskPlugIn, CrywolfPlugIn>();
        gameContext.PlugInManager.DeactivatePlugIn<CrywolfPlugIn>();
        Assert.That(player.Attributes[Stats.CraftingBonusPercentage], Is.EqualTo(5f)); // 3 buff + 2 attr
    }

    /// <summary>
    /// Tests Castle Siege Chaos tax percent and tax-exempt reporting in <see cref="CraftingRateBreakdown"/>.
    /// </summary>
    /// <param name="isOwnerAlliance">Whether the player belongs to the castle-owning alliance.</param>
    /// <param name="expectedTaxPercent">The expected tax percentage.</param>
    /// <param name="expectedTotalZen">The expected total price including tax.</param>
    [TestCase(false, (byte)3, 2_060_000u)]
    [TestCase(true, (byte)0, 2_000_000u)]
    public async ValueTask BreakdownReportsCastleSiegeTaxAndExemptionAsync(bool isOwnerAlliance, byte expectedTaxPercent, uint expectedTotalZen)
    {
        var ownerGuildId = Guid.NewGuid();
        var playerAllianceId = isOwnerAlliance ? ownerGuildId : Guid.NewGuid();
        var guildServerMock = new Mock<IGuildServer>();
        guildServerMock.Setup(g => g.GetPersistentAllianceMasterGuildIdAsync(It.IsAny<uint>())).ReturnsAsync(playerAllianceId);

        var gameContextMock = new Mock<IGameServerContext>();
        gameContextMock.Setup(g => g.Configuration).Returns(this._gameConfiguration);
        gameContextMock.Setup(g => g.PersistenceContextProvider).Returns(this._persistenceContextProvider);
        gameContextMock.Setup(g => g.LoggerFactory).Returns(new NullLoggerFactory());
        gameContextMock.Setup(g => g.GuildServer).Returns(guildServerMock.Object);
        gameContextMock.Setup(g => g.MiniGames).Returns(Mock.Of<MUnique.OpenMU.GameLogic.MiniGames.IMiniGameManager>());
        gameContextMock.Setup(g => g.ItemPowerUpFactory).Returns(new ItemPowerUpFactory(new NullLogger<ItemPowerUpFactory>(), this._gameConfiguration));
        gameContextMock.Setup(g => g.ServerTimeZone).Returns(TimeZoneInfo.Utc);
        gameContextMock.Setup(g => g.GetMapAsync(It.IsAny<ushort>(), It.IsAny<bool>())).Returns<ushort, bool>((num, create) => this._gameContext.GetMapAsync(num, create));
        var plugInManager = new PlugInManager(null, new NullLoggerFactory(), null, null);
        plugInManager.RegisterPlugIn<IPeriodicTaskPlugIn, CastleSiegePlugIn>();
        gameContextMock.Setup(g => g.PlugInManager).Returns(plugInManager);
        gameContextMock.Setup(g => g.FeaturePlugIns).Returns(new FeaturePlugInContainer(plugInManager));

        var siegePlugIn = plugInManager.GetActivePlugInsOf<IPeriodicTaskPlugIn>().OfType<CastleSiegePlugIn>().Single();
        var siegeConfig = new Persistence.BasicModel.CastleSiegeConfiguration { Enabled = true };
        siegeConfig.StateSchedule.Add(new Persistence.BasicModel.CastleSiegeStateScheduleEntry { State = CastleSiegeState.Ready, DayOfWeek = DayOfWeek.Monday });
        siegeConfig.StateSchedule.Add(new Persistence.BasicModel.CastleSiegeStateScheduleEntry { State = CastleSiegeState.Start, DayOfWeek = DayOfWeek.Tuesday });
        var siegeContext = new CastleSiegeContext(
            new GameContext(this._gameConfiguration, this._persistenceContextProvider, new MapInitializer(this._gameConfiguration, new NullLogger<MapInitializer>(), NullDropGenerator.Instance, null), new NullLoggerFactory(), plugInManager, NullDropGenerator.Instance, new ConfigurationChangeMediator()),
            siegeConfig);
        typeof(CastleSiegeContext).GetProperty(nameof(CastleSiegeContext.SiegeData))!.SetValue(
            siegeContext,
            new Persistence.BasicModel.CastleSiegeData
            {
                IsOccupied = true,
                OwnerGuildId = ownerGuildId,
                TaxChaos = 3,
            });

        var contextsField = typeof(CastleSiegePlugIn).GetField("_contexts", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var contextsTable = (System.Runtime.CompilerServices.ConditionalWeakTable<IGameContext, CastleSiegeContext>)contextsField.GetValue(siegePlugIn)!;
        contextsTable.AddOrUpdate(gameContextMock.Object, siegeContext);

        var player = await PlayerTestHelper.CreatePlayerAsync(gameContextMock.Object).ConfigureAwait(false);
        player.GuildStatus = new GuildMemberStatus(1, GuildPosition.NormalMember);
        var chaosNpc = this._gameConfiguration.Monsters.First(m => m.NpcWindow == NpcWindow.ChaosMachine);
        player.OpenedNpc = new NonPlayerCharacter(null!, chaosNpc, null!);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.NpcDialogOpened).ConfigureAwait(false);
        player.TryAddMoney(10_000_000);

        var sword = await this.AddInventoryItemAsync(player, this.FindItem(0, 0), level: 9, durability: 20).ConfigureAwait(false);
        await this.AddStackedInInventoryAsync(player, 12, 15, 255).ConfigureAwait(false);
        await this.AddStackedInInventoryAsync(player, 14, 13, 255).ConfigureAwait(false);
        await this.AddStackedInInventoryAsync(player, 14, 14, 255).ConfigureAwait(false);

        var breakdown = await new AutoMixAction().PreviewFormulaAsync(player, 3, 0, false, new byte[] { sword.ItemSlot }).ConfigureAwait(false);

        Assert.That(breakdown.TaxPercent, Is.EqualTo(expectedTaxPercent));
        Assert.That(breakdown.IsTaxExempt, Is.EqualTo(isOwnerAlliance));
        Assert.That(breakdown.BasePriceZen, Is.EqualTo(2_000_000u));
        Assert.That(breakdown.TotalPriceWithTaxZen, Is.EqualTo(expectedTotalZen));
    }

    /// <summary>
    /// Tests auto-mix deducting exact jewel counts from 255-stacks across main and extended inventory
    /// and emitting durability updates rather than failing with <c>TooManyItems</c>.
    /// </summary>
    [Test]
    public async ValueTask AutoMixDeductsExactCountsFrom255StacksAcrossExtendedInventoryAsync()
    {
        var player = await this.CreatePlayerAtNpcAsync(NpcWindow.ChaosMachine, zen: 50_000_000, inventoryExtensions: 2).ConfigureAwait(false);
        var sword = await this.AddInventoryItemAsync(player, this.FindItem(0, 0), level: 9, durability: 20).ConfigureAwait(false);
        var chaosStack = await this.AddStackedInInventoryAsync(player, 12, 15, 255, slot: InventoryConstants.FirstExtensionItemSlotIndex).ConfigureAwait(false);
        var blessStack = await this.AddStackedInInventoryAsync(player, 14, 13, 255, slot: (byte)(InventoryConstants.FirstExtensionItemSlotIndex + 1)).ConfigureAwait(false);
        var soulStack = await this.AddStackedInInventoryAsync(player, 14, 14, 255, slot: (byte)(InventoryConstants.FirstExtensionItemSlotIndex + 2)).ConfigureAwait(false);
        var luckStack = await this.AddStackedInInventoryAsync(player, 14, 53, 255, slot: (byte)(InventoryConstants.FirstExtensionItemSlotIndex + 3)).ConfigureAwait(false);
        var assemblyStack = await this.AddStackedInInventoryAsync(player, 14, 96, 255, slot: (byte)(InventoryConstants.FirstExtensionItemSlotIndex + 4)).ConfigureAwait(false);

        var (result, _) = await new AutoMixAction().ExecuteAutoMixAsync(
            player,
            mixNumber: 3,
            socketSlot: 0,
            talismanOfLuckCount: 4,
            useChaosAssemblyTalisman: true,
            new byte[] { sword.ItemSlot }).ConfigureAwait(false);

        Assert.That(result, Is.AnyOf(CraftingResult.Success, CraftingResult.Failed));
        Assert.That(chaosStack.Durability, Is.EqualTo(254));
        Assert.That(blessStack.Durability, Is.EqualTo(254));
        Assert.That(soulStack.Durability, Is.EqualTo(254));
        Assert.That(luckStack.Durability, Is.EqualTo(251));
        Assert.That(assemblyStack.Durability, Is.EqualTo(254));
        Mock.Get(player.ViewPlugIns.GetPlugIn<IItemDurabilityChangedPlugIn>()!)
            .Verify(p => p.ItemDurabilityChangedAsync(blessStack, false), Times.Once);
    }

    /// <summary>
    /// Tests atomic rollback when auto-mix fails before rolling (e.g. insufficient zen).
    /// </summary>
    [Test]
    public async ValueTask AutoMixRollsBackAtomicallyOnInsufficientZenAsync()
    {
        var player = await this.CreatePlayerAtNpcAsync(NpcWindow.ChaosMachine, zen: 100).ConfigureAwait(false);
        var sword = await this.AddInventoryItemAsync(player, this.FindItem(0, 0), level: 9, durability: 20).ConfigureAwait(false);
        var originalSlot = sword.ItemSlot;
        var chaosStack = await this.AddStackedInInventoryAsync(player, 12, 15, 255).ConfigureAwait(false);
        var blessStack = await this.AddStackedInInventoryAsync(player, 14, 13, 255).ConfigureAwait(false);
        var soulStack = await this.AddStackedInInventoryAsync(player, 14, 14, 255).ConfigureAwait(false);

        var (result, _) = await new AutoMixAction().ExecuteAutoMixAsync(player, 3, 0, 0, false, new byte[] { sword.ItemSlot }).ConfigureAwait(false);

        Assert.That(result, Is.EqualTo(CraftingResult.NotEnoughMoney));
        Assert.That(player.Inventory!.GetItem(originalSlot), Is.SameAs(sword));
        Assert.That(player.TemporaryStorage!.Items, Is.Empty);
        Assert.That(chaosStack.Durability, Is.EqualTo(255));
        Assert.That(blessStack.Durability, Is.EqualTo(255));
        Assert.That(soulStack.Durability, Is.EqualTo(255));
        Assert.That(player.Money, Is.EqualTo(100));
    }

    /// <summary>
    /// Tests that sentinel slot <c>0xFE</c> inspects the current Chaos Machine temporary storage directly.
    /// </summary>
    [Test]
    public async ValueTask Sentinel0xFeInspectsTemporaryStorageDirectlyAsync()
    {
        var player = await this.CreatePlayerAtNpcAsync(NpcWindow.ChaosMachine, zen: 50_000_000).ConfigureAwait(false);
        var sword = this.CreateItem(player, this.FindItem(0, 0), level: 9, durability: 20);
        await player.TemporaryStorage!.AddItemAsync(sword).ConfigureAwait(false);
        await player.TemporaryStorage.AddItemAsync(this.CreateItem(player, this.FindItem(12, 15), 0, 1)).ConfigureAwait(false);
        await player.TemporaryStorage.AddItemAsync(this.CreateItem(player, this.FindItem(14, 13), 0, 1)).ConfigureAwait(false);
        await player.TemporaryStorage.AddItemAsync(this.CreateItem(player, this.FindItem(14, 14), 0, 1)).ConfigureAwait(false);

        var breakdown = await new AutoMixAction().PreviewFormulaAsync(
            player,
            mixNumber: 0,
            talismanOfLuckCount: 0,
            useChaosAssemblyTalisman: false,
            new byte[] { AutoMixAction.TemporaryStorageSentinelSlot }).ConfigureAwait(false);

        Assert.That(breakdown.ErrorCode, Is.EqualTo(CraftingPreviewErrorCode.Ok));
        Assert.That(breakdown.MixNumber, Is.EqualTo(3));
        Assert.That(breakdown.FinalSuccessRate, Is.EqualTo(60));
        AssertFactorSumMatchesFinalRate(breakdown);
    }

    /// <summary>
    /// Tests exact byte-for-byte encoding and decoding of the frozen <c>F3 72</c>, <c>F3 73</c>, and <c>F3 74</c> packets.
    /// </summary>
    [Test]
    public void WireCodecMatchesFrozenLayoutByteForByte()
    {
        // F3 74
        var previewReq = new byte[] { 0xC1, 12, 0xF3, 0x74, 1, 0x03, 0x00, 4, 1, 2, 12, 0x4C };
        Assert.That(CraftingFormulaPreviewCodec.TryReadPreviewRequest(previewReq, out var decodedPreview), Is.True);
        Assert.That(decodedPreview.MixNumber, Is.EqualTo(3));
        Assert.That(decodedPreview.TalismanOfLuckCount, Is.EqualTo(4));
        Assert.That(decodedPreview.UseChaosAssemblyTalisman, Is.EqualTo(1));
        Assert.That(decodedPreview.SelectedSlots.ToArray(), Is.EqualTo(new byte[] { 12, 0x4C }));

        // F3 72
        var autoMixReq = new byte[] { 0xC1, 12, 0xF3, 0x72, 1, 0x2C, 0x00, 2, 0, 0, 1, 15 };
        Assert.That(CraftingFormulaPreviewCodec.TryReadAutoMixRequest(autoMixReq, out var decodedMix), Is.True);
        Assert.That(decodedMix.MixNumber, Is.EqualTo(44));
        Assert.That(decodedMix.SocketSlot, Is.EqualTo(2));
        Assert.That(decodedMix.TalismanOfLuckCount, Is.EqualTo(0));
        Assert.That(decodedMix.UseChaosAssemblyTalisman, Is.EqualTo(0));
        Assert.That(decodedMix.SelectedSlots.ToArray(), Is.EqualTo(new byte[] { 15 }));

        // F3 73
        var breakdown = new CraftingRateBreakdown(
            MixNumber: 3,
            FinalSuccessRate: 78,
            MaxRecipeSuccessRate: 100,
            BaseSuccessRate: 60,
            TaxPercent: 3,
            CanCraft: true,
            ProtectedByAssemblyTalisman: true,
            IsTaxExempt: false,
            IsNpcMatched: true,
            BasePriceZen: 2_000_000,
            TotalPriceWithTaxZen: 2_060_000,
            RunCount: 1,
            FailConsequence: CraftingFailConsequence.OnlyMaterialsLost,
            ErrorCode: CraftingPreviewErrorCode.Ok,
            Factors:
            [
                new CraftingRateFactor(CraftingRateFactorKind.RecipeBaseRate, 6000, 0),
                new CraftingRateFactor(CraftingRateFactorKind.ExcellentItemModifier, -1000, 1),
            ]);

        var buffer = new byte[CraftingFormulaPreviewCodec.GetFormulaPreviewLength(breakdown)];
        var written = CraftingFormulaPreviewCodec.WriteFormulaPreview(buffer, breakdown);

        Assert.That(written, Is.EqualTo(40));
        Assert.That(buffer[0], Is.EqualTo(0xC1));
        Assert.That(buffer[1], Is.EqualTo(40));
        Assert.That(buffer[2], Is.EqualTo(0xF3));
        Assert.That(buffer[3], Is.EqualTo(0x73));
        Assert.That(buffer[4], Is.EqualTo(1));
        Assert.That(BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(5, 2)), Is.EqualTo(3));
        Assert.That(buffer[7], Is.EqualTo(78));
        Assert.That(buffer[8], Is.EqualTo(100));
        Assert.That(buffer[9], Is.EqualTo(60));
        Assert.That(buffer[10], Is.EqualTo(3));
        Assert.That(buffer[11], Is.EqualTo(0x0B)); // bit0 | bit1 | bit3
        Assert.That(BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(12, 4)), Is.EqualTo(2_000_000u));
        Assert.That(BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(16, 4)), Is.EqualTo(2_060_000u));
        Assert.That(buffer[20], Is.EqualTo(1));
        Assert.That(buffer[21], Is.EqualTo((byte)CraftingFailConsequence.OnlyMaterialsLost));
        Assert.That(buffer[22], Is.EqualTo((byte)CraftingPreviewErrorCode.Ok));
        Assert.That(buffer[23], Is.EqualTo(2));
        Assert.That(buffer[24], Is.EqualTo((byte)CraftingRateFactorKind.RecipeBaseRate));
        Assert.That(buffer[25], Is.EqualTo(0));
        Assert.That(BinaryPrimitives.ReadInt16LittleEndian(buffer.AsSpan(26, 2)), Is.EqualTo(6000));
        Assert.That(buffer[32], Is.EqualTo((byte)CraftingRateFactorKind.ExcellentItemModifier));
        Assert.That(BinaryPrimitives.ReadInt16LittleEndian(buffer.AsSpan(34, 2)), Is.EqualTo(-1000));
        Assert.That(BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(36, 4)), Is.EqualTo(1u));
    }

    private static void AddOption(Player player, Item item, ItemOptionType optionType)
    {
        var link = player.PersistenceContext.CreateNew<ItemOptionLink>();
        link.ItemOption = new Persistence.BasicModel.IncreasableItemOption { OptionType = optionType };
        link.Level = 1;
        item.ItemOptions.Add(link);
    }

    private static void AssertFactor(CraftingRateBreakdown breakdown, CraftingRateFactorKind kind, int expectedDeltaBasisPoints)
    {
        var factor = breakdown.Factors.FirstOrDefault(f => f.Kind == kind);
        Assert.That(factor.Kind, Is.EqualTo(kind), $"Expected factor {kind} to be present.");
        Assert.That(factor.DeltaBasisPoints, Is.EqualTo(expectedDeltaBasisPoints));
    }

    private static void AssertFactorSumMatchesFinalRate(CraftingRateBreakdown breakdown)
    {
        var sumBp = breakdown.Factors.Sum(f => (int)f.DeltaBasisPoints);
        Assert.That(sumBp, Is.EqualTo(breakdown.FinalSuccessRate * 100));
    }

    private ItemDefinition FindItem(byte group, short number) => this._gameConfiguration.Items.Single(i => i.Group == group && i.Number == number);

    private ItemDefinition FindItemByName(string name) => this._gameConfiguration.Items.Single(i => i.Name.ValueInNeutralLanguage == name);

    private Item CreateItem(Player player, ItemDefinition definition, byte level, double durability)
    {
        var item = player.PersistenceContext.CreateNew<Item>();
        item.Definition = definition;
        item.Level = level;
        item.Durability = durability;
        return item;
    }

    private async ValueTask<Item> AddInventoryItemAsync(Player player, ItemDefinition definition, byte level, double durability, byte? slot = null)
    {
        var item = this.CreateItem(player, definition, level, durability);
        var added = slot is { } targetSlot
            ? await player.Inventory!.AddItemAsync(targetSlot, item).ConfigureAwait(false)
            : await player.Inventory!.AddItemAsync(item).ConfigureAwait(false);
        Assert.That(added, Is.True);
        return item;
    }

    private async ValueTask<Item> AddStackedInInventoryAsync(Player player, byte group, short number, byte durability, byte? slot = null)
    {
        var def = this.FindItem(group, number);
        if (def.Durability < 255)
        {
            // Simulate server-core's 255 jewel/talisman stacking rule inside this isolated worktree.
            def.Durability = 255;
        }

        return await this.AddInventoryItemAsync(player, def, level: 0, durability, slot).ConfigureAwait(false);
    }

    private async ValueTask<Player> CreatePlayerAtNpcAsync(NpcWindow window, int zen, byte inventoryExtensions = 0)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync(this._gameContext).ConfigureAwait(false);
        if (inventoryExtensions > 0)
        {
            var character = PlayerTestHelper.CreateCharacter(this._gameContext);
            character.InventoryExtensions = inventoryExtensions;
            await PlayerTestHelper.EnterWorldAsync(player, character).ConfigureAwait(false);
        }

        var npcDef = this._gameConfiguration.Monsters.First(m => m.NpcWindow == window);
        player.OpenedNpc = new NonPlayerCharacter(null!, npcDef, null!);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.NpcDialogOpened).ConfigureAwait(false);
        player.TryAddMoney(zen);
        return player;
    }
}
