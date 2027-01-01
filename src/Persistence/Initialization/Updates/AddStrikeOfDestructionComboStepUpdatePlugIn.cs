// <copyright file="AddStrikeOfDestructionComboStepUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.Skills;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// This update adds <see cref="SkillNumber.StrikeofDestruction"/> as a final step (step 3) to the Blade Knight combo definition.
/// </summary>
[PlugIn]
[Display(Name = nameof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources.AddStrikeOfDestructionComboStepUpdatePlugIn_Name), Description = nameof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources.AddStrikeOfDestructionComboStepUpdatePlugIn_Description), ResourceType = typeof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources))]
[Guid("C0AE54F0-8BD9-42E4-B89D-BEFA8843AC0A")]
public class AddStrikeOfDestructionComboStepUpdatePlugIn : UpdatePlugInBase
{
    /// <summary>
    /// The plug in name.
    /// </summary>
    internal const string PlugInName = "Add Strike of Destruction as combo step 3";

    /// <summary>
    /// The plug in description.
    /// </summary>
    internal const string PlugInDescription = "This update adds Strike of Destruction (#232) as a final step (order 3) to the Blade Knight skill combo definition, allowing Blade Knights and Blade Masters to finish a combo with it.";

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInName;

    /// <inheritdoc />
    public override string Description => PlugInDescription;

    /// <inheritdoc />
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        var bladeKnight = gameConfiguration.CharacterClasses.FirstOrDefault(c => c.Number == (byte)CharacterClassNumber.BladeKnight);
        if (bladeKnight?.ComboDefinition is not { } comboDefinition)
        {
            return ValueTask.CompletedTask;
        }

        var strikeOfDestruction = gameConfiguration.Skills.FirstOrDefault(s => s.Number == (short)SkillNumber.StrikeofDestruction);
        if (strikeOfDestruction is null)
        {
            return ValueTask.CompletedTask;
        }

        if (comboDefinition.Steps.FirstOrDefault(s => s.Order == 3 && s.Skill == strikeOfDestruction) is { } existingStep)
        {
            existingStep.IsFinalStep = true;
            return ValueTask.CompletedTask;
        }

        var step = context.CreateNew<SkillComboStep>();
        step.Skill = strikeOfDestruction;
        step.Order = 3;
        step.IsFinalStep = true;
        comboDefinition.Steps.Add(step);
        return ValueTask.CompletedTask;
    }
}
