// <copyright file="GoldenFenrirAndSummonerBalanceTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlayerActions.ItemConsumeActions;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Runtime tests for v1.0.20 Golden Fenrir Option A (+5% Ignore Defense, in-inventory toggle, mutual exclusion,
/// durability immunity) and Summoner offhand books (+14 net dual-wield attack/magic speed).
/// </summary>
[TestFixture]
public class GoldenFenrirAndSummonerBalanceTests
{
    private const byte InUse = 254;
    private const byte NotInUse = 255;

    private GameConfiguration _gameConfiguration = null!;

    /// <summary>
    /// Initializes a Season 6 game configuration once for all tests in this fixture.
    /// </summary>
    [OneTimeSetUp]
    public async Task OneTimeSetUpAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.DataInitialization(contextProvider, NullLoggerFactory.Instance);
        await dataInitialization.CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        this._gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
    }

    /// <summary>
    /// Verifies that activating Golden Fenrir in inventory applies all 9 buffed stats (including +5% ignore defense and
    /// curse base damage) without granting mount riding speed or flight, and deactivating removes all 9 stats.
    /// </summary>
    [Test]
    public async Task GoldenFenrirInInventoryAppliesAllNineStatsWithoutRidingSpeedAsync()
    {
        var player = await this.CreateSeason6PlayerAsync(CharacterClassNumber.DimensionMaster, level: 400, masterLevel: 200).ConfigureAwait(false);
        const float expectedTotalLevel = 600f;
        Assert.That(player.Attributes![Stats.TotalLevel], Is.EqualTo(expectedTotalLevel));

        var baseDmgInc = player.Attributes[Stats.AttackDamageIncrease];
        var baseDmgRecv = player.Attributes[Stats.DamageReceiveDecrement];
        var baseIgnore = player.Attributes[Stats.DefenseIgnoreChance];
        var baseAtkSpeed = player.Attributes[Stats.AttackSpeed];
        var baseMagSpeed = player.Attributes[Stats.MagicSpeed];
        var baseMaxHp = player.Attributes[Stats.MaximumHealth];
        var baseMaxMp = player.Attributes[Stats.MaximumMana];
        var basePhys = player.Attributes[Stats.PhysicalBaseDmg];
        var baseWiz = player.Attributes[Stats.WizardryBaseDmg];
        var baseCurse = player.Attributes[Stats.CurseBaseDmg];
        var baseMoveSpeed = player.Attributes[Stats.MovementSpeed];
        var baseCanFly = player.Attributes[Stats.CanFly];

        var goldFenrir = this.CreateFenrirItem(player, ItemOptionTypes.GoldFenrir);
        Assert.That(await player.Inventory!.AddItemAsync(12, goldFenrir).ConfigureAwait(false), Is.True);
        Assert.That(goldFenrir.Durability, Is.EqualTo(NotInUse));

        var useAction = new UseInventoryItemAction();
        await useAction.SetItemInUseAsync(player, 12, InUse).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(goldFenrir.Durability, Is.EqualTo(InUse));
            Assert.That(player.Attributes[Stats.AttackDamageIncrease], Is.EqualTo(baseDmgInc * 1.15f).Within(0.001f));
            Assert.That(player.Attributes[Stats.DamageReceiveDecrement], Is.EqualTo(baseDmgRecv * 0.85f).Within(0.001f));
            Assert.That(player.Attributes[Stats.DefenseIgnoreChance], Is.EqualTo(baseIgnore + 0.05f).Within(0.0001f));
            Assert.That(player.Attributes[Stats.AttackSpeed], Is.EqualTo(baseAtkSpeed + 10f).Within(0.001f));
            Assert.That(player.Attributes[Stats.MagicSpeed], Is.EqualTo(baseMagSpeed + 10f).Within(0.001f));
            Assert.That(player.Attributes[Stats.MaximumHealth], Is.EqualTo(baseMaxHp + (expectedTotalLevel * 1.5f)).Within(0.1f));
            Assert.That(player.Attributes[Stats.MaximumMana], Is.EqualTo(baseMaxMp + (expectedTotalLevel * 1.5f)).Within(0.1f));
            Assert.That(player.Attributes[Stats.PhysicalBaseDmg], Is.EqualTo(basePhys + (expectedTotalLevel / 5f)).Within(0.1f));
            Assert.That(player.Attributes[Stats.WizardryBaseDmg], Is.EqualTo(baseWiz + (expectedTotalLevel / 5f)).Within(0.1f));
            Assert.That(player.Attributes[Stats.CurseBaseDmg], Is.EqualTo(baseCurse + (expectedTotalLevel / 5f)).Within(0.1f));
            Assert.That(player.Attributes[Stats.MovementSpeed], Is.EqualTo(baseMoveSpeed), "Riding speed must not apply while in inventory.");
            Assert.That(player.Attributes[Stats.CanFly], Is.EqualTo(baseCanFly), "Flight must not apply while in inventory.");
        });

        await useAction.SetItemInUseAsync(player, 12, NotInUse).ConfigureAwait(false);
        Assert.Multiple(() =>
        {
            Assert.That(goldFenrir.Durability, Is.EqualTo(NotInUse));
            Assert.That(player.Attributes[Stats.DefenseIgnoreChance], Is.EqualTo(baseIgnore).Within(0.0001f));
            Assert.That(player.Attributes[Stats.AttackSpeed], Is.EqualTo(baseAtkSpeed).Within(0.001f));
            Assert.That(player.Attributes[Stats.CurseBaseDmg], Is.EqualTo(baseCurse).Within(0.1f));
        });
    }

    /// <summary>
    /// Verifies that a legacy Golden Fenrir item persisted with only a subset of GoldFenrir option links still receives
    /// all 9 configured GoldFenrir stats without duplicating them.
    /// </summary>
    [Test]
    public async Task LegacyGoldenFenrirWithPartialOptionLinksGetsAllNineStatsAsync()
    {
        var player = await this.CreateSeason6PlayerAsync(CharacterClassNumber.DimensionMaster, level: 400, masterLevel: 0).ConfigureAwait(false);
        var baseIgnore = player.Attributes![Stats.DefenseIgnoreChance];
        var baseCurse = player.Attributes[Stats.CurseBaseDmg];

        var goldFenrir = this.CreateFenrirItem(player, ItemOptionTypes.GoldFenrir, legacySingleLinkOnly: true);
        Assert.That(await player.Inventory!.AddItemAsync(12, goldFenrir).ConfigureAwait(false), Is.True);

        await new UseInventoryItemAction().SetItemInUseAsync(player, 12, InUse).ConfigureAwait(false);

        Assert.That(player.Attributes[Stats.DefenseIgnoreChance], Is.EqualTo(baseIgnore + 0.05f).Within(0.0001f));
        Assert.That(player.Attributes[Stats.CurseBaseDmg], Is.EqualTo(baseCurse + (400f / 5f)).Within(0.1f));
    }

    /// <summary>
    /// Verifies that Red, Black, and Blue Fenrirs cannot be activated inside the inventory.
    /// </summary>
    [Test]
    public async Task RedBlackAndBlueFenrirsCannotBeActivatedInInventoryAsync()
    {
        var player = await this.CreateSeason6PlayerAsync(CharacterClassNumber.BladeMaster, level: 400, masterLevel: 0).ConfigureAwait(false);
        var baseDmgInc = player.Attributes![Stats.AttackDamageIncrease];
        var baseDmgRecv = player.Attributes[Stats.DamageReceiveDecrement];

        var red = this.CreateFenrirItem(player, color: null);
        var black = this.CreateFenrirItem(player, ItemOptionTypes.BlackFenrir);
        var blue = this.CreateFenrirItem(player, ItemOptionTypes.BlueFenrir);
        await player.Inventory!.AddItemAsync(12, red).ConfigureAwait(false);
        await player.Inventory.AddItemAsync(14, black).ConfigureAwait(false);
        await player.Inventory.AddItemAsync(16, blue).ConfigureAwait(false);

        var useAction = new UseInventoryItemAction();
        await useAction.SetItemInUseAsync(player, 12, InUse).ConfigureAwait(false);
        await useAction.SetItemInUseAsync(player, 14, InUse).ConfigureAwait(false);
        await useAction.SetItemInUseAsync(player, 16, InUse).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(red.Durability, Is.EqualTo(NotInUse));
            Assert.That(black.Durability, Is.EqualTo(NotInUse));
            Assert.That(blue.Durability, Is.EqualTo(NotInUse));
            Assert.That(player.Attributes[Stats.AttackDamageIncrease], Is.EqualTo(baseDmgInc).Within(0.0001f));
            Assert.That(player.Attributes[Stats.DamageReceiveDecrement], Is.EqualTo(baseDmgRecv).Within(0.0001f));
        });
    }

    /// <summary>
    /// Verifies mutual exclusion between Slot 8 equipped Golden Fenrir and in-inventory Golden Fenrir in both directions,
    /// while allowing coexistence with another pet like Panda in Slot 8.
    /// </summary>
    [Test]
    public async Task GoldenFenrirMutualExclusionWithPetSlotAndCoexistenceWithPandaAsync()
    {
        var player = await this.CreateSeason6PlayerAsync(CharacterClassNumber.BladeMaster, level: 400, masterLevel: 0).ConfigureAwait(false);
        var baseIgnore = player.Attributes![Stats.DefenseIgnoreChance];
        var baseAtkSpeed = player.Attributes[Stats.AttackSpeed];

        var firstGold = this.CreateFenrirItem(player, ItemOptionTypes.GoldFenrir);
        var secondGold = this.CreateFenrirItem(player, ItemOptionTypes.GoldFenrir);

        // Direction 1: equip firstGold in Slot 8, then try activating secondGold in inventory -> must be refused.
        Assert.That(await player.Inventory!.AddItemAsync(InventoryConstants.PetSlot, firstGold).ConfigureAwait(false), Is.True);
        Assert.That(await player.Inventory.AddItemAsync(12, secondGold).ConfigureAwait(false), Is.True);
        Assert.That(player.Attributes[Stats.CanFly], Is.EqualTo(1f), "Mounted Golden Fenrir in Slot 8 grants flight.");

        var useAction = new UseInventoryItemAction();
        var showMessageView = Mock.Get(player.ViewPlugIns.GetPlugIn<IShowMessagePlugIn>()!);
        var useChangedView = Mock.Get(player.ViewPlugIns.GetPlugIn<IInventoryItemUseChangedPlugIn>()!);

        await useAction.SetItemInUseAsync(player, 12, InUse).ConfigureAwait(false);
        Assert.That(secondGold.Durability, Is.EqualTo(NotInUse));
        Assert.That(player.Attributes[Stats.DefenseIgnoreChance], Is.EqualTo(baseIgnore + 0.05f).Within(0.0001f));
        showMessageView.Verify(v => v.ShowMessageAsync(It.IsAny<string>(), MessageType.BlueNormal), Times.Once);
        useChangedView.Verify(v => v.InventoryItemUseChangedAsync(secondGold), Times.Once);

        // Direction 2: unequip firstGold, activate secondGold in inventory, then equip firstGold into Slot 8 ->
        // secondGold must be deactivated automatically and notified to the client so stats never double-stack.
        await player.Inventory.RemoveItemAsync(firstGold).ConfigureAwait(false);
        await useAction.SetItemInUseAsync(player, 12, InUse).ConfigureAwait(false);
        Assert.That(secondGold.Durability, Is.EqualTo(InUse));
        Assert.That(player.Attributes[Stats.DefenseIgnoreChance], Is.EqualTo(baseIgnore + 0.05f).Within(0.0001f));

        useChangedView.Invocations.Clear();
        Assert.That(await player.Inventory.AddItemAsync(InventoryConstants.PetSlot, firstGold).ConfigureAwait(false), Is.True);
        Assert.That(secondGold.Durability, Is.EqualTo(NotInUse));
        Assert.That(player.Attributes[Stats.DefenseIgnoreChance], Is.EqualTo(baseIgnore + 0.05f).Within(0.0001f));
        Assert.That(player.Attributes[Stats.AttackSpeed], Is.EqualTo(baseAtkSpeed + 10f).Within(0.001f));
        useChangedView.Verify(v => v.InventoryItemUseChangedAsync(secondGold), Times.Once);

        // Coexistence: replace Slot 8 with Panda while secondGold is active in inventory -> both apply!
        await player.Inventory.RemoveItemAsync(firstGold).ConfigureAwait(false);
        var pandaDef = this._gameConfiguration.Items.Single(i => i.Group == 13 && i.Number == 80);
        var panda = player.PersistenceContext.CreateNew<Item>();
        panda.Definition = pandaDef;
        panda.Durability = 255;
        var baseExpBonus = player.Attributes[Stats.BonusExperienceRate];
        Assert.That(await player.Inventory.AddItemAsync(InventoryConstants.PetSlot, panda).ConfigureAwait(false), Is.True);
        await useAction.SetItemInUseAsync(player, 12, InUse).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(secondGold.Durability, Is.EqualTo(InUse));
            Assert.That(player.Attributes[Stats.DefenseIgnoreChance], Is.EqualTo(baseIgnore + 0.05f).Within(0.0001f));
            Assert.That(player.Attributes[Stats.BonusExperienceRate], Is.EqualTo(baseExpBonus + 0.5f).Within(0.001f));
        });
    }

    /// <summary>
    /// Verifies that Golden Fenrir is immune to combat durability decay and Jewel of Bless repair while Red Fenrir decays normally.
    /// </summary>
    [Test]
    public async Task GoldenFenrirIsImmuneToDurabilityDecayAndBlessRepairAsync()
    {
        var player = await this.CreateSeason6PlayerAsync(CharacterClassNumber.BladeMaster, level: 400, masterLevel: 0).ConfigureAwait(false);
        var gold = this.CreateFenrirItem(player, ItemOptionTypes.GoldFenrir);
        Assert.That(await player.Inventory!.AddItemAsync(InventoryConstants.PetSlot, gold).ConfigureAwait(false), Is.True);

        var petDurabilityPlugIn = new PetDurabilityPlugIn();
        var hit = new HitInfo(1000, 0, DamageAttributes.Undefined);
        await petDurabilityPlugIn.AttackableGotHitAsync(player, Mock.Of<IAttacker>(), hit).ConfigureAwait(false);
        await player.DecreaseItemDurabilityAsync(gold, 50).ConfigureAwait(false);
        Assert.That(gold.Durability, Is.EqualTo(255));

        // Active Golden Fenrir at durability 254 in inventory must NOT be "repaired" to 255 by Jewel of Bless.
        await player.Inventory.RemoveItemAsync(gold).ConfigureAwait(false);
        Assert.That(await player.Inventory.AddItemAsync(12, gold).ConfigureAwait(false), Is.True);
        await new UseInventoryItemAction().SetItemInUseAsync(player, 12, InUse).ConfigureAwait(false);
        Assert.That(gold.Durability, Is.EqualTo(InUse));

        var blessDef = this._gameConfiguration.Items.Single(i => i.Group == 14 && i.Number == 13);
        var bless = player.PersistenceContext.CreateNew<Item>();
        bless.Definition = blessDef;
        bless.Durability = 5;
        await player.Inventory.AddItemAsync(16, bless).ConfigureAwait(false);

        var blessHandler = new BlessJewelConsumeHandlerPlugIn();
        blessHandler.Configuration = (BlessJewelConsumeHandlerPlugInConfiguration)blessHandler.CreateDefaultConfiguration(this._gameConfiguration);
        var consumed = await blessHandler.ConsumeItemAsync(player, bless, gold, FruitUsage.Undefined).ConfigureAwait(false);
        Assert.That(consumed, Is.False);
        Assert.That(gold.Durability, Is.EqualTo(InUse));
        Assert.That(bless.Durability, Is.EqualTo(5));

        // Meanwhile a normal Red Fenrir in Slot 8 DOES decay on hit.
        var red = this.CreateFenrirItem(player, color: null);
        Assert.That(await player.Inventory.AddItemAsync(InventoryConstants.PetSlot, red).ConfigureAwait(false), Is.True);
        await petDurabilityPlugIn.AttackableGotHitAsync(player, Mock.Of<IAttacker>(), hit).ConfigureAwait(false);
        Assert.That(red.Durability, Is.LessThan(255));
    }

    /// <summary>
    /// Verifies that logging in with both an equipped Golden Fenrir (Slot 8) and an active in-inventory Golden Fenrir (254),
    /// or two active in-inventory Golden Fenrirs, automatically deactivates the conflicting inventory instance(s) on load.
    /// </summary>
    [Test]
    public async Task GoldenFenrirLoginDeactivatesConflictingInInventoryInstancesAsync()
    {
        var playerWithEquipped = await this.CreateSeason6PlayerAsync(
            CharacterClassNumber.BladeMaster,
            level: 400,
            masterLevel: 0,
            configureInventory: (player, inventory) =>
            {
                var equipped = this.CreateFenrirItem(player, ItemOptionTypes.GoldFenrir);
                equipped.ItemSlot = InventoryConstants.PetSlot;
                equipped.Durability = NotInUse;
                inventory.Items.Add(equipped);

                var inBag = this.CreateFenrirItem(player, ItemOptionTypes.GoldFenrir);
                inBag.ItemSlot = 12;
                inBag.Durability = InUse;
                inventory.Items.Add(inBag);
            }).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(playerWithEquipped.Inventory!.GetItem(InventoryConstants.PetSlot)!.Durability, Is.EqualTo(NotInUse));
            Assert.That(playerWithEquipped.Inventory.GetItem(12)!.Durability, Is.EqualTo(NotInUse));
            Assert.That(playerWithEquipped.Attributes![Stats.DefenseIgnoreChance], Is.EqualTo(0.05f).Within(0.0001f));
        });

        var playerWithTwoInBag = await this.CreateSeason6PlayerAsync(
            CharacterClassNumber.BladeMaster,
            level: 400,
            masterLevel: 0,
            configureInventory: (player, inventory) =>
            {
                var first = this.CreateFenrirItem(player, ItemOptionTypes.GoldFenrir);
                first.ItemSlot = 12;
                first.Durability = InUse;
                inventory.Items.Add(first);

                var second = this.CreateFenrirItem(player, ItemOptionTypes.GoldFenrir);
                second.ItemSlot = 16;
                second.Durability = InUse;
                inventory.Items.Add(second);
            }).ConfigureAwait(false);

        var activeCount = new[] { playerWithTwoInBag.Inventory!.GetItem(12)!, playerWithTwoInBag.Inventory.GetItem(16)! }
            .Count(item => (int)item.Durability == InUse);
        Assert.Multiple(() =>
        {
            Assert.That(activeCount, Is.EqualTo(1));
            Assert.That(playerWithTwoInBag.Attributes![Stats.DefenseIgnoreChance], Is.EqualTo(0.05f).Within(0.0001f));
        });
    }

    /// <summary>
    /// Verifies dragging an active in-inventory Golden Fenrir into Slot 8 and back via <see cref="MoveItemAction"/>
    /// transitions cleanly between in-inventory and mounted states without double-stacking or sticking at 254.
    /// </summary>
    [Test]
    public async Task MovingActiveGoldenFenrirToPetSlotAndBackMaintainsSingleStackAsync()
    {
        var player = await this.CreateSeason6PlayerAsync(CharacterClassNumber.BladeMaster, level: 400, masterLevel: 0).ConfigureAwait(false);
        var baseIgnore = player.Attributes![Stats.DefenseIgnoreChance];
        var baseCanFly = player.Attributes[Stats.CanFly];

        var gold = this.CreateFenrirItem(player, ItemOptionTypes.GoldFenrir);
        Assert.That(await player.Inventory!.AddItemAsync(12, gold).ConfigureAwait(false), Is.True);
        await new UseInventoryItemAction().SetItemInUseAsync(player, 12, InUse).ConfigureAwait(false);
        Assert.That(gold.Durability, Is.EqualTo(InUse));

        var moveAction = new MoveItemAction();
        await moveAction.MoveItemAsync(player, 12, Storages.Inventory, InventoryConstants.PetSlot, Storages.Inventory).ConfigureAwait(false);
        Assert.Multiple(() =>
        {
            Assert.That(gold.ItemSlot, Is.EqualTo(InventoryConstants.PetSlot));
            Assert.That(gold.Durability, Is.EqualTo(NotInUse));
            Assert.That(player.Attributes[Stats.CanFly], Is.EqualTo(1f));
            Assert.That(player.Attributes[Stats.DefenseIgnoreChance], Is.EqualTo(baseIgnore + 0.05f).Within(0.0001f));
        });

        await moveAction.MoveItemAsync(player, InventoryConstants.PetSlot, Storages.Inventory, 12, Storages.Inventory).ConfigureAwait(false);
        Assert.Multiple(() =>
        {
            Assert.That(gold.ItemSlot, Is.EqualTo(12));
            Assert.That(gold.Durability, Is.EqualTo(NotInUse));
            Assert.That(player.Attributes[Stats.CanFly], Is.EqualTo(baseCanFly));
            Assert.That(player.Attributes[Stats.DefenseIgnoreChance], Is.EqualTo(baseIgnore).Within(0.0001f));
        });
    }

    /// <summary>
    /// Verifies that dual-wielding a staff with each of the 3 Summoner offhand books grants +14 net AttackSpeed and MagicSpeed
    /// compared to the old base speed of 25 (25 + 53 = 78 -> halved to 39, vs 25 + 25 = 50 -> halved to 25).
    /// </summary>
    /// <param name="bookNumber">The Summoner book item number (21, 22, or 23).</param>
    [TestCase((short)21)]
    [TestCase((short)22)]
    [TestCase((short)23)]
    public async Task SummonerOffhandBookGrantsPlus14NetDualWieldSpeedAsync(short bookNumber)
    {
        var player = await this.CreateSeason6PlayerAsync(CharacterClassNumber.DimensionMaster, level: 400, masterLevel: 0).ConfigureAwait(false);

        var staffDef = this._gameConfiguration.Items.Single(i => i.Group == 5 && i.Number == 14); // Mystery Stick, AttackSpeed = 25
        var bookDef = this._gameConfiguration.Items.Single(i => i.Group == 5 && i.Number == bookNumber);

        var staff = player.PersistenceContext.CreateNew<Item>();
        staff.Definition = staffDef;
        staff.Durability = staffDef.Durability;
        Assert.That(await player.Inventory!.AddItemAsync(InventoryConstants.LeftHandSlot, staff).ConfigureAwait(false), Is.True);

        var speedWithStaffOnly = player.Attributes![Stats.AttackSpeed];
        var magicSpeedWithStaffOnly = player.Attributes[Stats.MagicSpeed];
        Assert.That(player.Attributes[Stats.AttackSpeedByWeapon], Is.EqualTo(25f).Within(0.01f));

        var book = player.PersistenceContext.CreateNew<Item>();
        book.Definition = bookDef;
        book.Durability = bookDef.Durability;
        Assert.That(await player.Inventory.AddItemAsync(InventoryConstants.RightHandSlot, book).ConfigureAwait(false), Is.True);

        Assert.Multiple(() =>
        {
            Assert.That(player.Attributes[Stats.AttackSpeedByWeapon], Is.EqualTo(39f).Within(0.01f));
            Assert.That(player.Attributes[Stats.AttackSpeed], Is.EqualTo(speedWithStaffOnly + 14f).Within(0.01f));
            Assert.That(player.Attributes[Stats.MagicSpeed], Is.EqualTo(magicSpeedWithStaffOnly + 14f).Within(0.01f));
        });
    }

    private Item CreateFenrirItem(Player player, ItemOptionType? color, bool legacySingleLinkOnly = false)
    {
        var fenrirDef = this._gameConfiguration.Items.Single(i => i.Group == 13 && i.Number == 37);
        var fenrir = player.PersistenceContext.CreateNew<Item>();
        fenrir.Definition = fenrirDef;
        fenrir.Durability = 255;

        if (color is not null)
        {
            var matchingOptions = fenrirDef.PossibleItemOptions
                .SelectMany(o => o.PossibleOptions)
                .Where(p => p.OptionType == color);
            if (legacySingleLinkOnly)
            {
                matchingOptions = matchingOptions.Take(1);
            }

            foreach (var option in matchingOptions)
            {
                var link = player.PersistenceContext.CreateNew<ItemOptionLink>();
                link.ItemOption = option;
                fenrir.ItemOptions.Add(link);
            }
        }

        return fenrir;
    }

    private async ValueTask<Player> CreateSeason6PlayerAsync(
        CharacterClassNumber classNumber,
        int level,
        int masterLevel,
        Action<Player, ItemStorage>? configureInventory = null)
    {
        var mapInitializer = new MapInitializer(this._gameConfiguration, new NullLogger<MapInitializer>(), NullDropGenerator.Instance, null);
        var plugInManager = new PlugInManager(null, new NullLoggerFactory(), null, null);
        var gameContext = new GameContext(
            this._gameConfiguration,
            new InMemoryPersistenceContextProvider(),
            mapInitializer,
            new NullLoggerFactory(),
            plugInManager,
            NullDropGenerator.Instance,
            new ConfigurationChangeMediator());
        mapInitializer.PlugInManager = gameContext.PlugInManager;
        mapInitializer.PathFinderPool = gameContext.PathFinderPool;
        gameContext.FeaturePlugIns.AddPlugIn(new InventoryItemUseFeaturePlugIn(), true);

        var player = new TestSeason6Player(gameContext);
        var characterClass = this._gameConfiguration.CharacterClasses.Single(c => c.Number == (byte)classNumber);
        var character = player.PersistenceContext.CreateNew<Character>();
        character.Name = "BalanceTest";
        character.CharacterClass = characterClass;
        var lorencia = this._gameConfiguration.Maps.First(m => m.Number == 0);
        character.CurrentMap = lorencia;
        if (lorencia.ExitGates.FirstOrDefault(g => g.IsSpawnGate) is { } spawnGate)
        {
            character.PositionX = spawnGate.X1;
            character.PositionY = spawnGate.Y1;
        }
        else
        {
            character.PositionX = 125;
            character.PositionY = 125;
        }

        character.Inventory = player.PersistenceContext.CreateNew<ItemStorage>();
        configureInventory?.Invoke(player, character.Inventory);

        foreach (var statDef in characterClass.StatAttributes)
        {
            var value = statDef.BaseValue;
            if (statDef.Attribute == Stats.Level)
            {
                value = level;
            }
            else if (statDef.Attribute == Stats.MasterLevel)
            {
                value = masterLevel;
            }
            else if (statDef.Attribute == Stats.BaseStrength
                     || statDef.Attribute == Stats.BaseAgility
                     || statDef.Attribute == Stats.BaseVitality
                     || statDef.Attribute == Stats.BaseEnergy)
            {
                value = 500;
            }

            character.Attributes.Add(player.PersistenceContext.CreateNew<StatAttribute>(statDef.Attribute, value));
        }

        await PlayerTestHelper.EnterWorldAsync(player, character).ConfigureAwait(false);
        Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.EnteredWorld));
        return player;
    }

    private sealed class TestSeason6Player : Player
    {
        public TestSeason6Player(IGameContext gameContext)
            : base(gameContext)
        {
        }

        protected override ICustomPlugInContainer<MUnique.OpenMU.GameLogic.Views.IViewPlugIn> CreateViewPlugInContainer()
        {
            return new MockViewPlugInContainer();
        }
    }
}
