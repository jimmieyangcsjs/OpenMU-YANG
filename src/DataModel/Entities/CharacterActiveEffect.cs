// <copyright file="CharacterActiveEffect.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.DataModel.Entities;

/// <summary>
/// A persistent consumable magic effect (e.g. seal, scroll, elixir, aura, cherry blossom, Jack O'Lantern)
/// which remains active on a character across logout, channel switches, and server restarts.
/// </summary>
/// <remarks>
/// Modeled as a separate aggregate root referencing <see cref="CharacterId"/> so the upstream
/// <see cref="Character"/> entity stays unmodified for clean upstream merges.
/// </remarks>
[AggregateRoot]
public class CharacterActiveEffect
{
    /// <summary>
    /// Gets or sets the identifier.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the character which owns the active effect.
    /// </summary>
    public Guid CharacterId { get; set; }

    /// <summary>
    /// Gets or sets the numeric identifier (<see cref="Configuration.MagicEffectDefinition.Number"/>) of the effect.
    /// </summary>
    public short MagicEffectNumber { get; set; }

    /// <summary>
    /// Gets or sets the UTC timestamp at which the effect expires.
    /// </summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>
    /// Gets or sets the original duration of the effect in seconds when applied.
    /// </summary>
    public int InitialDurationSeconds { get; set; }
}
