// <copyright file="ConsumableBuffProductDeliveryTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.CashShop;
using MUnique.OpenMU.GameLogic.ForkSupport;
using MUnique.OpenMU.GameLogic.PlayerActions.CashShop;
using MUnique.OpenMU.GameLogic.Views.CashShop;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.InMemory;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests for <see cref="ConsumableBuffProductDelivery"/> delivering 7-day and 30-day consumable buffs
/// straight from cash shop storage as persistent active effects.
/// </summary>
[TestFixture]
public class ConsumableBuffProductDeliveryTests
{
    private const int ScrollSevenDaySeq = 9001;
    private const int ScrollThirtyDaySeq = 9002;
    private const int SealAscensionSeq = 9003;
    private const int SealWealthSeq = 9004;

    private readonly CashShopActions _actions = new();

    /// <summary>
    /// Verifies that <see cref="CashShopProductExtensions.CanBeDelivered"/> allows time-limited consumable buffs
    /// while still rejecting non-equippable, non-buff time-limited items.
    /// </summary>
    [Test]
    public async Task CanBeDeliveredAllowsTimeLimitedConsumableBuffsAsync()
    {
        var config = await CreateSeason6ConfigAsync().ConfigureAwait(false);
        var scroll = config.Items.Single(i => i is { Group: 14, Number: 72 });
        var potion = config.Items.Single(i => i is { Group: 14, Number: 70 });

        var buffProduct = new BasicModel.CashShopProduct
        {
            ItemDefinition = scroll,
            Duration = TimeSpan.FromDays(30),
            Quantity = 1,
        };
        var zeroDurationBuff = new BasicModel.CashShopProduct
        {
            ItemDefinition = scroll,
            Duration = TimeSpan.Zero,
            Quantity = 1,
        };
        var invalidTimeLimitedPotion = new BasicModel.CashShopProduct
        {
            ItemDefinition = potion,
            Duration = TimeSpan.FromDays(30),
            Quantity = 1,
        };

        Assert.That(buffProduct.CanBeDelivered(), Is.True);
        Assert.That(ConsumableBuffProductDelivery.CanHandle(buffProduct), Is.True);
        Assert.That(ConsumableBuffProductDelivery.CanHandle(zeroDurationBuff), Is.False);
        Assert.That(invalidTimeLimitedPotion.CanBeDelivered(), Is.False);
        Assert.That(ConsumableBuffProductDelivery.CanHandle(invalidTimeLimitedPotion), Is.False);
    }

    /// <summary>
    /// Verifies that consuming a 30-day scroll from cash shop storage applies the exact 30-day buff without
    /// occupying inventory, persists exactly one row, and restores cleanly after clearing effects.
    /// </summary>
    [Test]
    public async Task ThirtyDayBuffDeliversPersistsAndRestoresAsync()
    {
        var (player, characterId, scroll, _, _) = await this.CreateSetupAsync().ConfigureAwait(false);
        var attackSpeedBefore = player.Attributes![Stats.AttackSpeedAny];

        await AddStorageItemAsync(player, ScrollThirtyDaySeq).ConfigureAwait(false);
        await this._actions.UseStorageItemAsync(player, 0, ScrollThirtyDaySeq).ConfigureAwait(false);

        Assert.That(player.Inventory!.Items, Is.Empty);
        Assert.That(await player.PersistenceContext.GetCashShopStorageItemsAsync(player.Account!.GetId()).ConfigureAwait(false), Is.Empty);
        Assert.That(player.Attributes[Stats.AttackSpeedAny], Is.EqualTo(attackSpeedBefore + 15));
        Assert.That(player.MagicEffectList.TryGetEffect(scroll.ConsumeEffect!.Number, out var effect), Is.True);
        Assert.That(effect!.TimeLeft, Is.GreaterThan(TimeSpan.FromDays(29)).And.LessThanOrEqualTo(TimeSpan.FromDays(30)));
        GetView(player).Verify(v => v.ShowUseResultAsync(CashShopUseResult.Success), Times.Once);

        var saved = await player.PersistenceContext.GetCharacterActiveEffectsAsync(characterId).ConfigureAwait(false);
        Assert.That(saved, Has.Count.EqualTo(1));
        Assert.That(saved[0].MagicEffectNumber, Is.EqualTo(scroll.ConsumeEffect.Number));
        Assert.That(saved[0].ExpiresAt - DateTime.UtcNow, Is.GreaterThan(TimeSpan.FromDays(29)));

        await player.MagicEffectList.ClearAllEffectsAsync().ConfigureAwait(false);
        Assert.That(player.Attributes[Stats.AttackSpeedAny], Is.EqualTo(attackSpeedBefore));

        await ActiveEffectPersistence.RestoreAsync(player).ConfigureAwait(false);
        Assert.That(player.MagicEffectList.TryGetEffect(scroll.ConsumeEffect.Number, out var restored), Is.True);
        Assert.That(restored!.TimeLeft, Is.GreaterThan(TimeSpan.FromDays(29)));
        Assert.That(player.Attributes[Stats.AttackSpeedAny], Is.EqualTo(attackSpeedBefore + 15));
    }

    /// <summary>
    /// Verifies that consuming the same buff extends its remaining duration instead of resetting it.
    /// </summary>
    [Test]
    public async Task SameBuffExtendsDurationWithoutDuplicateRowsAsync()
    {
        var (player, characterId, scroll, _, _) = await this.CreateSetupAsync().ConfigureAwait(false);

        await AddStorageItemAsync(player, ScrollThirtyDaySeq).ConfigureAwait(false);
        await AddStorageItemAsync(player, ScrollSevenDaySeq).ConfigureAwait(false);

        await this._actions.UseStorageItemAsync(player, 0, ScrollThirtyDaySeq).ConfigureAwait(false);
        await this._actions.UseStorageItemAsync(player, 0, ScrollSevenDaySeq).ConfigureAwait(false);

        Assert.That(player.MagicEffectList.TryGetEffect(scroll.ConsumeEffect!.Number, out var effect), Is.True);
        Assert.That(effect!.TimeLeft, Is.GreaterThan(TimeSpan.FromDays(36)).And.LessThanOrEqualTo(TimeSpan.FromDays(37)));

        var saved = await player.PersistenceContext.GetCharacterActiveEffectsAsync(characterId).ConfigureAwait(false);
        Assert.That(saved, Has.Count.EqualTo(1));
        Assert.That(saved[0].ExpiresAt - DateTime.UtcNow, Is.GreaterThan(TimeSpan.FromDays(36)));
    }

    /// <summary>
    /// OpenMU-YANG: Verifies that two normal experience seals stack independently with their own durations
    /// for a non-master character.
    /// </summary>
    [Test]
    public async Task NormalExperienceSealsStackIndependentlyAsync()
    {
        var (player, characterId, _, sealAscension, sealWealth) = await this.CreateSetupAsync().ConfigureAwait(false);

        await AddStorageItemAsync(player, SealAscensionSeq).ConfigureAwait(false);
        await AddStorageItemAsync(player, SealWealthSeq).ConfigureAwait(false);

        await this._actions.UseStorageItemAsync(player, 0, SealAscensionSeq).ConfigureAwait(false);
        await this._actions.UseStorageItemAsync(player, 0, SealWealthSeq).ConfigureAwait(false);

        Assert.That(player.MagicEffectList.TryGetEffect(sealAscension.ConsumeEffect!.Number, out var asc), Is.True);
        Assert.That(asc!.TimeLeft, Is.GreaterThan(TimeSpan.FromDays(29)).And.LessThanOrEqualTo(TimeSpan.FromDays(30)));
        Assert.That(player.MagicEffectList.TryGetEffect(sealWealth.ConsumeEffect!.Number, out var wealth), Is.True);
        Assert.That(wealth!.TimeLeft, Is.GreaterThan(TimeSpan.FromDays(6)).And.LessThanOrEqualTo(TimeSpan.FromDays(7)));

        var saved = await player.PersistenceContext.GetCharacterActiveEffectsAsync(characterId).ConfigureAwait(false);
        Assert.That(saved.Select(s => s.MagicEffectNumber), Is.EquivalentTo(new[] { sealAscension.ConsumeEffect.Number, sealWealth.ConsumeEffect.Number }));
    }

    private static Mock<ICashShopViewPlugIn> GetView(Player player)
    {
        return Mock.Get(player.ViewPlugIns.GetPlugIn<ICashShopViewPlugIn>()!);
    }

    private static async Task<GameConfiguration> CreateSeason6ConfigAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new Persistence.Initialization.VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory());
        await dataInitialization.CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = provider.CreateNewContext();
        return (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
    }

    private static async ValueTask AddStorageItemAsync(Player player, int sequence)
    {
        var item = player.PersistenceContext.CreateNew<CashShopStorageItem>();
        item.AccountId = player.Account!.GetId();
        item.ProductSequence = sequence;
        item.PriceSequence = sequence;
        item.AddedAt = DateTime.UtcNow;
        await player.PersistenceContext.SaveChangesAsync().ConfigureAwait(false);
    }

    private static CashShopPackage CreatePackage(int sequence, ItemDefinition item, TimeSpan duration)
    {
        var package = new BasicModel.CashShopPackage
        {
            PackageSequence = sequence,
            CoinType = CashShopCoinType.GoblinPoints,
            IsForSale = true,
            IsGiftable = true,
        };
        package.Products.Add(new BasicModel.CashShopProduct
        {
            ProductSequence = sequence,
            PriceSequence = sequence,
            Price = 100,
            ItemDefinition = item,
            Quantity = 1,
            Duration = duration,
        });
        return package;
    }

    private async Task<(Player Player, Guid CharacterId, ItemDefinition Scroll, ItemDefinition SealAscension, ItemDefinition SealWealth)> CreateSetupAsync()
    {
        var season6 = await CreateSeason6ConfigAsync().ConfigureAwait(false);
        var scroll = season6.Items.Single(i => i is { Group: 14, Number: 72 });
        var sealAscension = season6.Items.Single(i => i is { Group: 13, Number: 43 });
        var sealWealth = season6.Items.Single(i => i is { Group: 13, Number: 44 });

        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var playerContext = player.PersistenceContext;
        var persistentChar = playerContext.CreateNew<Character>();
        persistentChar.Name = player.SelectedCharacter!.Name;
        var persistentAccount = playerContext.CreateNew<Account>();
        persistentAccount.Characters.Add(persistentChar);
        await playerContext.SaveChangesAsync().ConfigureAwait(false);

        var characterId = persistentChar.GetId();
        player.SelectedCharacter.Id = characterId;

        var effects = new List<MagicEffectDefinition>
        {
            scroll.ConsumeEffect!,
            sealAscension.ConsumeEffect!,
            sealWealth.ConsumeEffect!,
        };
        Moq.Mock.Get(player.GameContext.Configuration)
            .Setup(c => c.MagicEffects)
            .Returns(effects);

        player.GameContext.Configuration.Items.Add(scroll);
        player.GameContext.Configuration.Items.Add(sealAscension);
        player.GameContext.Configuration.Items.Add(sealWealth);

        var cashShop = new BasicModel.CashShopConfiguration();
        cashShop.Packages.Add(CreatePackage(ScrollSevenDaySeq, scroll, TimeSpan.FromDays(7)));
        cashShop.Packages.Add(CreatePackage(ScrollThirtyDaySeq, scroll, TimeSpan.FromDays(30)));
        cashShop.Packages.Add(CreatePackage(SealAscensionSeq, sealAscension, TimeSpan.FromDays(30)));
        cashShop.Packages.Add(CreatePackage(SealWealthSeq, sealWealth, TimeSpan.FromDays(7)));
        player.GameContext.Configuration.CashShopConfiguration = cashShop;
        player.GameContext.FeaturePlugIns.AddPlugIn(new CashShopFeaturePlugIn(), true);

        await player.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        player.CurrentMap!.Terrain.SafezoneMap[player.Position.X, player.Position.Y] = true;
        await this._actions.OpenAsync(player).ConfigureAwait(false);

        return (player, characterId, scroll, sealAscension, sealWealth);
    }
}
