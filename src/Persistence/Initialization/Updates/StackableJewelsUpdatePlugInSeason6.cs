// <copyright file="StackableJewelsUpdatePlugInSeason6.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.Items;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Makes the core jewels and crafting talismans stackable up to 255 pieces and scales jewel prices per piece for Season 6.
/// </summary>
[PlugIn]
[Display(Name = nameof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources.StackableJewelsUpdatePlugInBase_Name), Description = nameof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources.StackableJewelsUpdatePlugInBase_Description), ResourceType = typeof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources))]
[Guid("05B9E440-AC09-40A4-83CA-DF0074AEE293")]
public class StackableJewelsUpdatePlugInSeason6 : StackableJewelsUpdatePlugInBase
{
    private static readonly (byte Group, short Number)[] Talismans =
    [
        (CraftingTalismans.Group, CraftingTalismans.TalismanOfLuckNumber),
        (CraftingTalismans.Group, CraftingTalismans.TalismanOfChaosAssemblyNumber),
    ];

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override IEnumerable<UpdateDependency> DependsOn =>
    [
        typeof(AddItemPriceDefinitionsPlugInSeason6).GUID,
        typeof(AddCraftingTalismansUpdatePlugIn).GUID,
    ];

    /// <inheritdoc />
    protected override IReadOnlyList<(byte Group, short Number)> AdditionalStackableItems => Talismans;
}
