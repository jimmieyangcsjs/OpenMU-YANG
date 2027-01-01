// <copyright file="StackableJewelsDataTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests stackable jewel and talisman configuration data and update plug-ins across game versions.
/// </summary>
[TestFixture]
internal class StackableJewelsDataTest
{
    private static readonly (byte Group, short Number)[] CoreJewels =
    [
        (14, 13), // Jewel of Bless
        (14, 14), // Jewel of Soul
        (14, 16), // Jewel of Life
        (14, 22), // Jewel of Creation
        (14, 31), // Jewel of Guardian
        (14, 41), // Gemstone
        (14, 42), // Jewel of Harmony
        (14, 43), // Lower Refine Stone
        (14, 44), // Higher Refine Stone
        (12, 15), // Jewel of Chaos
    ];

    private static readonly (byte Group, short Number)[] Talismans =
    [
        (14, 53), // Talisman of Luck
        (14, 96), // Talisman of Chaos Assembly
    ];

    /// <summary>
    /// Verifies that freshly initialized databases have stack size 255 and per-piece price scaling on all present jewels (and talismans in Season 6).
    /// </summary>
    /// <param name="version">The initialization version.</param>
    /// <param name="expectedJewelCount">The expected number of core jewels in that version.</param>
    /// <param name="expectTalismans">Whether crafting talismans exist in that version.</param>
    [TestCase("075", 3, false)]
    [TestCase("095d", 4, false)]
    [TestCase("097k", 5, false)]
    [TestCase("season6", 10, true)]
    public async Task NewDatabaseHasStackableJewelsAsync(string version, int expectedJewelCount, bool expectTalismans)
    {
        var (context, gameConfiguration) = await CreateConfigurationAsync(version).ConfigureAwait(false);
        using var _ = context;

        AssertStackableData(gameConfiguration, expectedJewelCount, expectTalismans);
    }

    /// <summary>
    /// Verifies that the update plug-in repairs an existing database whose jewels/talismans are not yet stackable or scaled per piece.
    /// </summary>
    /// <param name="version">The initialization version.</param>
    /// <param name="expectedJewelCount">The expected number of core jewels in that version.</param>
    /// <param name="expectTalismans">Whether crafting talismans exist in that version.</param>
    [TestCase("075", 3, false)]
    [TestCase("095d", 4, false)]
    [TestCase("season6", 10, true)]
    public async Task UpdateRepairsExistingDatabaseAsync(string version, int expectedJewelCount, bool expectTalismans)
    {
        var (context, gameConfiguration) = await CreateConfigurationAsync(version).ConfigureAwait(false);
        using var _ = context;
        foreach (var item in GetPresentItems(gameConfiguration, CoreJewels))
        {
            item.Durability = 1;
            if (item.PriceDefinition is { } priceDefinition)
            {
                priceDefinition.QuantityScaling = ItemPriceQuantityScaling.None;
            }
        }

        if (expectTalismans)
        {
            gameConfiguration.Items.Single(i => i.Group == 14 && i.Number == 53).Durability = 10;
            gameConfiguration.Items.Single(i => i.Group == 14 && i.Number == 96).Durability = 1;
        }

        var update = CreateUpdate(version);
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        AssertStackableData(gameConfiguration, expectedJewelCount, expectTalismans);
    }

    /// <summary>
    /// Verifies that re-running the update plug-in on an already updated database changes nothing.
    /// </summary>
    /// <param name="version">The initialization version.</param>
    /// <param name="expectedJewelCount">The expected number of core jewels in that version.</param>
    /// <param name="expectTalismans">Whether crafting talismans exist in that version.</param>
    [TestCase("075", 3, false)]
    [TestCase("095d", 4, false)]
    [TestCase("season6", 10, true)]
    public async Task UpdateIsIdempotentAsync(string version, int expectedJewelCount, bool expectTalismans)
    {
        var (context, gameConfiguration) = await CreateConfigurationAsync(version).ConfigureAwait(false);
        using var _ = context;
        var update = CreateUpdate(version);

        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        var snapshot = GetPresentItems(gameConfiguration, CoreJewels.Concat(expectTalismans ? Talismans : []))
            .Select(i => (i.Group, i.Number, i.Durability, i.PriceDefinition?.QuantityScaling))
            .ToList();

        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        var afterSecondRun = GetPresentItems(gameConfiguration, CoreJewels.Concat(expectTalismans ? Talismans : []))
            .Select(i => (i.Group, i.Number, i.Durability, i.PriceDefinition?.QuantityScaling))
            .ToList();

        Assert.That(afterSecondRun, Is.EqualTo(snapshot));
        AssertStackableData(gameConfiguration, expectedJewelCount, expectTalismans);
    }

    private static IConfigurationUpdatePlugIn CreateUpdate(string version)
    {
        return version switch
        {
            "075" => new StackableJewelsUpdatePlugIn075(),
            "095d" => new StackableJewelsUpdatePlugIn095d(),
            _ => new StackableJewelsUpdatePlugInSeason6(),
        };
    }

    private static IReadOnlyList<ItemDefinition> GetPresentItems(GameConfiguration gameConfiguration, IEnumerable<(byte Group, short Number)> keys)
    {
        return keys
            .Select(k => gameConfiguration.Items.FirstOrDefault(i => i.Group == k.Group && i.Number == k.Number))
            .OfType<ItemDefinition>()
            .ToList();
    }

    private static void AssertStackableData(GameConfiguration gameConfiguration, int expectedJewelCount, bool expectTalismans)
    {
        var jewels = GetPresentItems(gameConfiguration, CoreJewels);
        Assert.That(jewels, Has.Count.EqualTo(expectedJewelCount));
        foreach (var jewel in jewels)
        {
            Assert.That(jewel.Durability, Is.EqualTo(255), $"Jewel {jewel.Group}:{jewel.Number} durability");
            Assert.That(jewel.PriceDefinition, Is.Not.Null, $"Jewel {jewel.Group}:{jewel.Number} price definition");
            Assert.That(jewel.PriceDefinition!.QuantityScaling, Is.EqualTo(ItemPriceQuantityScaling.PerPiece), $"Jewel {jewel.Group}:{jewel.Number} quantity scaling");
        }

        if (expectTalismans)
        {
            var talismans = GetPresentItems(gameConfiguration, Talismans);
            Assert.That(talismans, Has.Count.EqualTo(2));
            Assert.That(talismans, Has.All.Matches<ItemDefinition>(t => t.Durability == 255));
        }
    }

    private static async Task<(IContext Context, GameConfiguration GameConfiguration)> CreateConfigurationAsync(string version)
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        DataInitializationBase initialization = version switch
        {
            "075" => new Version075.DataInitialization(contextProvider, new NullLoggerFactory()),
            "095d" => new Version095d.DataInitialization(contextProvider, new NullLoggerFactory()),
            "097k" => new Version097k.DataInitialization(contextProvider, new NullLoggerFactory()),
            _ => new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory()),
        };

        await initialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);
        var context = contextProvider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        return (context, gameConfiguration);
    }
}
