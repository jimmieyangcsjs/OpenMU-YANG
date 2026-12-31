// <copyright file="AdminZhCnOverlayTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Globalization;
using System.Text.Json;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.DataModel.ForkSupport;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Verifies the fork-isolated Simplified Chinese overlay for AdminPanel captions, descriptions,
/// attributes, pure-string configuration entities, plugins, and admin operation errors.
/// </summary>
[TestFixture]
public class AdminZhCnOverlayTests
{
    private static readonly CultureInfo ZhCn = CultureInfo.GetCultureInfo("zh-CN");
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en");

    /// <summary>
    /// Ensures all embedded overlay JSON keys resolve in Simplified Chinese and stay neutral in English.
    /// </summary>
    [Test]
    public void ModelDescriptionsResolveInZhCnAndStayEmptyInEnglish()
    {
        Assert.That(ModelResourceProvider.GetTypeDescription<GameConfiguration>(ZhCn), Is.Not.Empty);
        Assert.That(ModelResourceProvider.GetPropertyDescription<GameConfiguration>(nameof(GameConfiguration.ExperienceRate), ZhCn), Does.Contain("倍率"));
        Assert.That(ModelResourceProvider.GetPropertyDescription<AreaSkillSettings>(nameof(AreaSkillSettings.DelayBetweenHits), ZhCn), Is.Not.Empty);
        Assert.That(ModelResourceProvider.GetPropertyDescription<AreaSkillSettings>(nameof(AreaSkillSettings.DelayBetweenHits), En), Is.Empty);
        Assert.That(ModelResourceProvider.GetTypeDescription<MUnique.OpenMU.Interfaces.LetterHeader>(ZhCn), Is.Not.Empty);
        Assert.That(ModelResourceProvider.GetPropertyCaption<GameConfiguration>(nameof(GameConfiguration.CashShopConfiguration), ZhCn), Is.EqualTo("X 商店配置"));
    }

    /// <summary>
    /// Ensures every embedded modelResources entry in the JSON overlay is non-empty and loadable.
    /// </summary>
    [Test]
    public void EmbeddedAdminOverlayJsonIsValidAndLoaded()
    {
        using var stream = typeof(AdminZhCnOverlay).Assembly.GetManifestResourceStream("MUnique.OpenMU.DataModel.ForkSupport.AdminZhCnOverlay.json");
        Assert.That(stream, Is.Not.Null);
        using var doc = JsonDocument.Parse(stream!);
        var mr = doc.RootElement.GetProperty("modelResources");
        Assert.That(mr.EnumerateObject().Count(), Is.GreaterThanOrEqualTo(1350));
        foreach (var prop in mr.EnumerateObject())
        {
            Assert.That(AdminZhCnOverlay.TryGetModelResource(prop.Name, ZhCn), Is.EqualTo(prop.Value.GetString()));
            Assert.That(AdminZhCnOverlay.TryGetModelResource(prop.Name, En), Is.Null);
        }
    }

    /// <summary>
    /// Verifies locked currency captions and operational field hints.
    /// </summary>
    [Test]
    public void CurrencyCaptionsFollowServerConvention()
    {
        Assert.That(typeof(Account).GetPropertyCaption(nameof(Account.GoblinPoints), ZhCn), Is.EqualTo("小霸王币"));
        Assert.That(typeof(Account).GetPropertyCaption(nameof(Account.WCoinC), ZhCn), Is.EqualTo("游戏点数"));
        Assert.That(typeof(Account).GetPropertyCaption(nameof(Account.WCoinP), ZhCn), Is.EqualTo("促销点数"));
        Assert.That(typeof(Account).GetPropertyDescription(nameof(Account.GoblinPoints), ZhCn), Does.Contain("GoblinPoints"));
        Assert.That(typeof(Account).GetPropertyDescription(nameof(Account.WCoinC), ZhCn), Does.Contain("WCoinC"));
        Assert.That(typeof(Account).GetPropertyDescription(nameof(Account.WCoinP), ZhCn), Does.Contain("WCoinP"));
    }

    /// <summary>
    /// Verifies previously missing attribute names and descriptions resolve in Simplified Chinese
    /// without replacing customized administrator descriptions.
    /// </summary>
    [TestCase("Bonus Item Drop Rate", "额外物品掉落率")]
    [TestCase("Crafting bonus percentage", "合成成功率加成（百分比）")]
    [TestCase("Death Penalty Protection", "死亡惩罚保护")]
    [TestCase("Item Durability Protection", "装备耐久保护")]
    [TestCase("Hit Shock Chance", "受击僵直概率")]
    [TestCase("Shield Ratio", "防护值（SD）分摊比例")]
    [TestCase("Vulcanus Experience Rate", "囚禁之岛经验加成")]
    public void MissingAttributesAreLocalizedWithoutOverwritingCustomText(string designation, string expectedName)
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = ZhCn;
            var attr = new AttributeDefinition(Guid.NewGuid(), designation, string.Empty);
            Assert.That(attr.GetDisplayName(), Is.EqualTo(expectedName));
            Assert.That(attr.GetDisplayDescription(), Is.Not.Null.And.Not.Empty);

            attr.Description = "Administrator custom note";
            Assert.That(attr.GetDisplayDescription(), Is.EqualTo("Administrator custom note"));

            CultureInfo.CurrentUICulture = En;
            Assert.That(attr.GetDisplayName(), Is.EqualTo(designation));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    /// <summary>
    /// Verifies pure-string configuration entities show Chinese display hints without changing raw values.
    /// </summary>
    [Test]
    public void PureStringEntitiesLocalizeDisplayNameOnly()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = ZhCn;
            var profile = new ItemStatProfile { Name = "armor" };
            var server = new GameServerDefinition { Description = "Server 0" };
            var variant = new GameMapTerrainVariant { Description = "Peace" };
            Assert.That(profile.GetName(), Is.EqualTo("armor（防具公式）"));
            Assert.That(profile.Name, Is.EqualTo("armor"));
            Assert.That(server.GetName(), Is.EqualTo("1线（Server 0）"));
            Assert.That(server.Description, Is.EqualTo("Server 0"));
            Assert.That(variant.GetName(), Is.EqualTo("Peace（和平状态地形）"));
            Assert.That(variant.Description, Is.EqualTo("Peace"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    /// <summary>
    /// Verifies plugin text overrides and common admin error translations (including wrapped suffixes).
    /// </summary>
    [Test]
    public void PlugInOverridesAndAdminMessagesTranslateInZhCn()
    {
        Assert.That(AdminZhCnOverlay.LocalizePlugInText("DragonRoarSkillPlugIn_Name", "格斗家范围技能（Dragon Roar）", ZhCn), Is.EqualTo("幽冥青龙拳技能"));
        Assert.That(AdminZhCnOverlay.LocalizePlugInText(null, "请检查苔藓商店的 WCoin (C) 与召唤术士配置", ZhCn), Is.EqualTo("请检查摩斯商店的 游戏点数 与召唤术师配置"));
        Assert.That(AdminZhCnOverlay.TranslateAdminMessage("Account not found.", ZhCn), Is.EqualTo("未找到该账号。"));
        Assert.That(AdminZhCnOverlay.TranslateAdminMessage("Account not found.", En), Is.EqualTo("Account not found."));
        Assert.That(AdminZhCnOverlay.TranslateAdminMessage("发生意外错误：Drop chance must be between zero and one.", ZhCn), Is.EqualTo("发生意外错误：掉落概率必须介于 0 到 1 之间（小数）。"));
        Assert.That(AdminZhCnOverlay.TranslateAdminMessage("There is no item 44 in group 13.", ZhCn), Is.EqualTo("分组 13 中不存在编号为 44 的物品。"));
    }
}
