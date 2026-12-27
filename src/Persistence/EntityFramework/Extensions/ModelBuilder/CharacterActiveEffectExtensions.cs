// <copyright file="CharacterActiveEffectExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework.Extensions.ModelBuilder;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MUnique.OpenMU.Persistence.EntityFramework.Model;

/// <summary>
/// Extensions for the <see cref="EntityTypeBuilder{TEntity}"/> of <see cref="CharacterActiveEffect"/>.
/// </summary>
internal static class CharacterActiveEffectExtensions
{
    /// <summary>
    /// Applies the settings for the <see cref="CharacterActiveEffect"/> entity.
    /// </summary>
    /// <param name="builder">The builder.</param>
    public static void Apply(this EntityTypeBuilder<CharacterActiveEffect> builder)
    {
        builder.HasIndex(effect => new { effect.CharacterId, effect.MagicEffectNumber }).IsUnique();
        builder.HasOne<Character>()
            .WithMany()
            .HasForeignKey(effect => effect.CharacterId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
