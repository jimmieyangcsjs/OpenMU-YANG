// <copyright file="ConsumableBuffProductDelivery.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.ForkSupport;

using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.CashShop;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Delivers time-limited consumable buff products (seals, scrolls, auras, cherry blossom, Jack O'Lantern)
/// directly from cash shop storage as active persistent buffs using the exact <see cref="CashShopProduct.Duration"/>
/// (e.g. 7 days or 30 days), without occupying inventory slots or altering the shared <see cref="ItemDefinition"/>.
/// </summary>
internal sealed class ConsumableBuffProductDelivery : ICashShopProductDeliveryPlugIn
{
    /// <inheritdoc />
    public ItemIdentifier Key => default;

    /// <summary>
    /// Determines whether this delivery handles the specified cash shop product.
    /// </summary>
    /// <param name="product">The product.</param>
    /// <returns><c>true</c> if the product is a time-limited consumable buff; otherwise, <c>false</c>.</returns>
    public static bool CanHandle(CashShopProduct product)
    {
        return product.Duration > TimeSpan.Zero
               && product.ItemDefinition?.ConsumeEffect is { } effect
               && effect.PowerUpDefinitions.Any(def => def.Boost is not null && def.TargetAttribute is not null);
    }

    /// <inheritdoc />
    public bool CanDeliver(CashShopProduct product) => CanHandle(product);

    /// <inheritdoc />
    public async ValueTask<CashShopUseResult> DeliverAsync(Player player, CashShopProduct product)
    {
        if (player.Attributes is null
            || product.Duration <= TimeSpan.Zero
            || product.ItemDefinition?.ConsumeEffect is not { } effectDefinition)
        {
            return CashShopUseResult.CannotUse;
        }

        var boosts = effectDefinition.PowerUpDefinitions
            .Where(def => def.Boost is not null && def.TargetAttribute is not null)
            .Select(def => new MagicEffect.ElementWithTarget(player.Attributes.CreateElement(def), def.TargetAttribute!))
            .ToArray();
        if (boosts.Length == 0)
        {
            return CashShopUseResult.CannotUse;
        }

        if (!ExperienceSealRules.CanUseSeal(player, effectDefinition, out var sealError))
        {
            await player.InvokeViewPlugInAsync<IShowMessagePlugIn>(p => p.ShowMessageAsync(sealError!, MessageType.BlueNormal)).ConfigureAwait(false);
            return CashShopUseResult.CannotUse;
        }

        var totalDuration = product.Duration * Math.Max(product.Quantity, 1);

        // Extend remaining duration when the same buff is already active; otherwise replace same-SubType effect.
        if (player.MagicEffectList.TryGetActiveEffectOfSubType(effectDefinition.SubType) is { } existingEffect)
        {
            if (existingEffect.Definition.Number == effectDefinition.Number && existingEffect.TimeLeft > TimeSpan.Zero)
            {
                totalDuration += existingEffect.TimeLeft;
            }

            await existingEffect.DisposeAsync().ConfigureAwait(false);
        }

        await ExperienceSealRules.RemoveConflictingSealsAsync(player, effectDefinition).ConfigureAwait(false);

        var effect = new MagicEffect(totalDuration, effectDefinition, boosts);
        await player.MagicEffectList.AddEffectAsync(effect).ConfigureAwait(false);

        // CashShopActions.UseStorageItemAsync commits via player.SaveProgressAsync(), which calls
        // ActiveEffectPersistence.StageSaveAsync(player) once right before SaveChangesAsync().
        return CashShopUseResult.Success;
    }

    /// <inheritdoc />
    public ValueTask DeliveredAsync(Player player, CashShopProduct product)
    {
        return ValueTask.CompletedTask;
    }
}
