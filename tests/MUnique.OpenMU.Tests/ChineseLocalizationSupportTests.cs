// <copyright file="ChineseLocalizationSupportTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.ForkSupport;
using MUnique.OpenMU.GameLogic.Properties;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests Simplified Chinese character/guild name validation, culture resolution, and update plug-in behavior.
/// </summary>
[TestFixture]
public class ChineseLocalizationSupportTests
{
    /// <summary>
    /// Verifies default Simplified Chinese and mixed character name rules enforce both regex and 10-byte UTF-8 packet limits.
    /// </summary>
    /// <param name="name">The candidate character name.</param>
    /// <param name="expected">Whether the name should be accepted.</param>
    [TestCase("Hero", true)]
    [TestCase("Player1234", true)]
    [TestCase("Player12345", false)]
    [TestCase("ab", false)]
    [TestCase("Hero!", false)]
    [TestCase("剑", false)]
    [TestCase("剑圣", true)]
    [TestCase("大法师", true)]
    [TestCase("龙A", true)]
    [TestCase("法神1234", true)]
    [TestCase("法神12345", false)]
    [TestCase("天下无敌", false)]
    [TestCase("天下第\uFFFD", false)]
    [TestCase("@剑圣", false)]
    [TestCase("剑圣 ", false)]
    public void CharacterNameSupportsSimplifiedChineseWithinUtf8ByteLimit(string name, bool expected)
    {
        Assert.That(
            CharacterInitialization.IsValidCharacterName(name, ChineseLocalizationSupport.DefaultCharacterNameRegex),
            Is.EqualTo(expected),
            name);
    }

    /// <summary>
    /// Verifies guild names reject empty, control, truncated, and &gt;8-byte UTF-8 names.
    /// </summary>
    /// <param name="name">The candidate guild name.</param>
    /// <param name="expected">Whether the guild name should be accepted.</param>
    [TestCase("战盟", true)]
    [TestCase("龙A1", true)]
    [TestCase("MyGuild1", true)]
    [TestCase("战神殿", false)]
    [TestCase("战神\uFFFD", false)]
    [TestCase("", false)]
    [TestCase("   ", false)]
    [TestCase("战盟\n", false)]
    public void GuildNameEnforcesUtf8ByteLimit(string name, bool expected)
    {
        Assert.That(ChineseLocalizationSupport.IsValidGuildName(name), Is.EqualTo(expected), name);
    }

    /// <summary>
    /// Verifies neutral <c>"zh"</c> and explicit <c>"zh-CN"</c> both resolve to the concrete <c>zh-CN</c> resource culture.
    /// </summary>
    /// <param name="code">The stored account language code.</param>
    /// <param name="expectedCulture">The expected culture name.</param>
    [TestCase("zh", "zh-CN")]
    [TestCase("zh-CN", "zh-CN")]
    [TestCase("de", "de")]
    [TestCase("en", "en")]
    public void ResolvePlayerCultureMapsZhToConcreteZhCn(string code, string expectedCulture)
    {
        var culture = ChineseLocalizationSupport.ResolvePlayerCulture(code);
        Assert.That(culture.Name, Is.EqualTo(expectedCulture));
    }

    /// <summary>
    /// Verifies <see cref="PlayerMessage"/> resolves Chinese announcements for accounts storing <c>"zh"</c>.
    /// </summary>
    [Test]
    public void PlayerMessageResolvesChineseAnnouncementForZhAccountCode()
    {
        var culture = ChineseLocalizationSupport.ResolvePlayerCulture("zh");
        var text = PlayerMessage.ResourceManager.GetString(nameof(PlayerMessage.PlayerEnteredGameMessage), culture);
        Assert.That(text, Is.Not.Null);
        Assert.That(text, Does.Contain("进入"));
    }

    /// <summary>
    /// Verifies the update plug-in upgrades only the legacy default regex and leaves custom admin regexes unchanged.
    /// </summary>
    [Test]
    public async Task EnableChineseCharacterNamesUpdatePlugInRespectsCustomRegexAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new Persistence.Initialization.VersionSeasonSix.DataInitialization(provider, new NullLoggerFactory());
        await dataInitialization.CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = provider.CreateNewContext();
        var config = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();

        Assert.That(config.CharacterNameRegex, Is.EqualTo(ChineseLocalizationSupport.DefaultCharacterNameRegex));

        // Legacy default should upgrade cleanly and idempotently.
        config.CharacterNameRegex = "^[a-zA-Z0-9]{3,10}$";
        var update = new EnableChineseCharacterNamesUpdatePlugIn();
        await update.ApplyUpdateAsync(context, config).ConfigureAwait(false);
        await update.ApplyUpdateAsync(context, config).ConfigureAwait(false);
        Assert.That(config.CharacterNameRegex, Is.EqualTo(ChineseLocalizationSupport.DefaultCharacterNameRegex));

        // Custom admin regex must not be overwritten.
        config.CharacterNameRegex = "^[A-Z]{4,8}$";
        await update.ApplyUpdateAsync(context, config).ConfigureAwait(false);
        Assert.That(config.CharacterNameRegex, Is.EqualTo("^[A-Z]{4,8}$"));
    }
}
