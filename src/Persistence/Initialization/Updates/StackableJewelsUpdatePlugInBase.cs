// <copyright file="StackableJewelsUpdatePlugInBase.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;

/// <summary>
/// Base update plug-in which makes the core jewels stackable up to 255 pieces and scales their NPC price per piece.
/// </summary>
/// <remarks>
/// Fresh databases for version 0.97k inherit <see cref="Version097d.Items.Jewels"/> and <see cref="Items.ItemPriceDefinitions"/>,
/// so no separate 0.97k update plug-in is added; version 0.97d has no standalone data initialization key.
/// </remarks>
public abstract class StackableJewelsUpdatePlugInBase : UpdatePlugInBase
{
    /// <summary>
    /// The plug in name.
    /// </summary>
    internal const string PlugInName = "Make jewels stackable up to 255";

    /// <summary>
    /// The plug in description.
    /// </summary>
    internal const string PlugInDescription = "Sets the maximum durability (stack size) of the core jewels (and crafting talismans in Season 6) to 255 and enables per-piece price scaling on the jewel price definitions.";

    /// <summary>
    /// The maximum stack size (durability) applied by this update.
    /// </summary>
    internal const byte StackSize = 255;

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

    /// <inheritdoc />
    public override string Name => PlugInName;

    /// <inheritdoc />
    public override string Description => PlugInDescription;

    /// <inheritdoc />
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Gets additional items beyond the core jewels whose maximum durability should be set to <see cref="StackSize"/>.
    /// </summary>
    protected virtual IReadOnlyList<(byte Group, short Number)> AdditionalStackableItems => [];

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        foreach (var (group, number) in CoreJewels)
        {
            if (gameConfiguration.Items.FirstOrDefault(i => i.Group == group && i.Number == number) is not { } item)
            {
                continue;
            }

            if (item.Durability != StackSize)
            {
                item.Durability = StackSize;
            }

            if (item.PriceDefinition is { } priceDefinition && priceDefinition.QuantityScaling != ItemPriceQuantityScaling.PerPiece)
            {
                priceDefinition.QuantityScaling = ItemPriceQuantityScaling.PerPiece;
            }
        }

        foreach (var (group, number) in this.AdditionalStackableItems)
        {
            if (gameConfiguration.Items.FirstOrDefault(i => i.Group == group && i.Number == number) is { } item
                && item.Durability != StackSize)
            {
                item.Durability = StackSize;
            }
        }

        return ValueTask.CompletedTask;
    }
}
