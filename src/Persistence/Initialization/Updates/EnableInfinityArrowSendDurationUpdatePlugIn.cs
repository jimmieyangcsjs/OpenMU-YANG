// <copyright file="EnableInfinityArrowSendDurationUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.Persistence.Initialization.Skills;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// This update sets <see cref="MagicEffectDefinition.SendDuration"/> to <c>true</c> on the
/// <see cref="MagicEffectNumber.InfiniteArrow"/> magic effect so clients receive its countdown
/// and MU Helper can refresh it before expiration.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.EnableInfinityArrowSendDurationUpdatePlugIn_Name), Description = nameof(PlugInResources.EnableInfinityArrowSendDurationUpdatePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("1283ED71-8A8D-467E-9779-2CDCB2E89F6F")]
public class EnableInfinityArrowSendDurationUpdatePlugIn : UpdatePlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInResources.EnableInfinityArrowSendDurationUpdatePlugIn_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.EnableInfinityArrowSendDurationUpdatePlugIn_Description;

    /// <inheritdoc />
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2027, 1, 2, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    public override IEnumerable<UpdateDependency> DependsOn => [typeof(HideSkillEffectTimesPlugIn).GUID];

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        foreach (var effect in gameConfiguration.MagicEffects.Where(e => e.Number == (short)MagicEffectNumber.InfiniteArrow))
        {
            if (!effect.SendDuration)
            {
                effect.SendDuration = true;
            }
        }

        return ValueTask.CompletedTask;
    }
}
