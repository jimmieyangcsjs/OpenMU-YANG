// <copyright file="ActiveEffectPersistence.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.ForkSupport;

using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Stages and restores persistent consumable magic effects (<see cref="CharacterActiveEffect"/>)
/// so timed buffs survive logout, channel switches, and server restarts.
/// </summary>
/// <remarks>
/// Only item-consumed effects with <see cref="MagicEffectDefinition.StopByDeath"/> set to <c>false</c>,
/// <see cref="MagicEffectDefinition.SendDuration"/> set to <c>true</c>, and at least one power-up definition
/// are persisted. Combat skill buffs, debuffs, GM marks, and short un-timed effects remain memory-only.
/// </remarks>
internal static class ActiveEffectPersistence
{
    /// <summary>
    /// Matches <c>MagicEffectsList.InvisibleEffectStartIndex</c>; effects at or above this id are not sent to clients.
    /// </summary>
    private const short InvisibleEffectStartIndex = 200;

    private static readonly TimeSpan MinimumRemainingDurationToSave = TimeSpan.FromSeconds(1);

    private static readonly TimeSpan UpdateThreshold = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Stages additions, updates, and removals of persistent active effects into the player's
    /// persistence context. The caller commits them via <see cref="IContext.SaveChangesAsync"/>.
    /// </summary>
    /// <param name="player">The player whose active effects should be staged.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static async ValueTask StageSaveAsync(Player player, CancellationToken cancellationToken = default)
    {
        if (player.IsTemplatePlayer
            || player.SelectedCharacter is not { } character
            || player.PersistenceContext is not IPlayerContext playerContext)
        {
            return;
        }

        var characterId = character.GetId();
        if (characterId == Guid.Empty)
        {
            return;
        }

        var now = DateTime.UtcNow;
        var gameConfiguration = player.GameContext.Configuration;
        var snapshot = player.MagicEffectList.GetActiveEffectsSnapshot();
        var activeEffects = new Dictionary<short, (MagicEffect Effect, DateTime ExpiresAt)>();
        foreach (var effect in snapshot)
        {
            if (effect.IsDisposed || effect.IsDisposing)
            {
                continue;
            }

            var remaining = effect.TimeLeft;
            if (remaining <= MinimumRemainingDurationToSave || !IsPersistableEffect(gameConfiguration, effect.Definition))
            {
                continue;
            }

            activeEffects[effect.Id] = (effect, now + remaining);
        }

        var existingRows = await playerContext.GetCharacterActiveEffectsAsync(characterId, cancellationToken).ConfigureAwait(false);
        var existingByNumber = new Dictionary<short, CharacterActiveEffect>(existingRows.Count);
        foreach (var row in existingRows)
        {
            if (!existingByNumber.TryAdd(row.MagicEffectNumber, row))
            {
                await playerContext.DeleteAsync(row).ConfigureAwait(false);
                continue;
            }

            if (!activeEffects.TryGetValue(row.MagicEffectNumber, out var active))
            {
                await playerContext.DeleteAsync(row).ConfigureAwait(false);
                continue;
            }

            if (Math.Abs((row.ExpiresAt - active.ExpiresAt).TotalSeconds) > UpdateThreshold.TotalSeconds)
            {
                row.ExpiresAt = active.ExpiresAt;
            }

            var durationSeconds = ClampDurationSeconds(active.Effect.Duration);
            if (row.InitialDurationSeconds != durationSeconds && durationSeconds > row.InitialDurationSeconds)
            {
                row.InitialDurationSeconds = durationSeconds;
            }
        }

        foreach (var (effectNumber, (effect, expiresAt)) in activeEffects)
        {
            if (existingByNumber.ContainsKey(effectNumber))
            {
                continue;
            }

            var entry = playerContext.CreateNew<CharacterActiveEffect>();
            entry.CharacterId = characterId;
            entry.MagicEffectNumber = effectNumber;
            entry.ExpiresAt = expiresAt;
            entry.InitialDurationSeconds = ClampDurationSeconds(effect.Duration);
        }
    }

    /// <summary>
    /// Restores unexpired persistent effects onto a player after entering the world,
    /// and cleans up expired or obsolete database rows.
    /// </summary>
    /// <param name="player">The player entering the world.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static async ValueTask RestoreAsync(Player player, CancellationToken cancellationToken = default)
    {
        if (player.IsTemplatePlayer
            || player.SelectedCharacter is not { } character
            || player.Attributes is null
            || player.PersistenceContext is not IPlayerContext playerContext)
        {
            return;
        }

        var characterId = character.GetId();
        if (characterId == Guid.Empty)
        {
            return;
        }

        var savedEffects = await playerContext.GetCharacterActiveEffectsAsync(characterId, cancellationToken).ConfigureAwait(false);
        if (savedEffects.Count == 0)
        {
            return;
        }

        var now = DateTime.UtcNow;
        var gameConfiguration = player.GameContext.Configuration;
        var deletedAny = false;

        foreach (var saved in savedEffects)
        {
            var remaining = saved.ExpiresAt - now;
            var definition = gameConfiguration.MagicEffects.FirstOrDefault(e => e.Number == saved.MagicEffectNumber);
            if (remaining <= MinimumRemainingDurationToSave
                || definition is null
                || !IsPersistableEffect(gameConfiguration, definition))
            {
                await playerContext.DeleteAsync(saved).ConfigureAwait(false);
                deletedAny = true;
                continue;
            }

            var boosts = definition.PowerUpDefinitions
                .Where(def => def.Boost is not null && def.TargetAttribute is not null)
                .Select(def => new MagicEffect.ElementWithTarget(player.Attributes.CreateElement(def), def.TargetAttribute!))
                .ToArray();
            if (boosts.Length == 0)
            {
                await playerContext.DeleteAsync(saved).ConfigureAwait(false);
                deletedAny = true;
                continue;
            }

            if (player.MagicEffectList.TryGetActiveEffectOfSubType(definition.SubType) is { } existing)
            {
                await existing.DisposeAsync().ConfigureAwait(false);
            }

            await ExperienceSealRules.RemoveConflictingSealsAsync(player, definition).ConfigureAwait(false);

            var effect = new MagicEffect(remaining, definition, boosts);
            await player.MagicEffectList.AddEffectAsync(effect).ConfigureAwait(false);
        }

        if (deletedAny)
        {
            await playerContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Re-sends surviving visible active effects to the owning player after respawn or map change,
    /// because clients such as MuMain call <c>g_CharacterClearBuff</c> inside <c>CreateCharacterPointer</c>
    /// on both <c>ReceiveRevival</c> and <c>ReceiveJoinMapServer</c>.
    /// </summary>
    /// <param name="player">The player whose active effects should be re-sent.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static async ValueTask ResendActiveEffectsAsync(Player player)
    {
        if (player.IsTemplatePlayer
            || player.IsDisposed
            || player.IsDisposing
            || player.SelectedCharacter is null)
        {
            return;
        }

        foreach (var effect in player.MagicEffectList.GetActiveEffectsSnapshot())
        {
            if (effect.IsDisposed
                || effect.IsDisposing
                || effect.Id >= InvisibleEffectStartIndex
                || effect.TimeLeft <= TimeSpan.Zero)
            {
                continue;
            }

            await player.InvokeViewPlugInAsync<IActivateMagicEffectPlugIn>(
                p => p.ActivateMagicEffectAsync(effect, player)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Determines whether the given <see cref="MagicEffectDefinition"/> qualifies for persistence.
    /// </summary>
    /// <param name="gameConfiguration">The game configuration.</param>
    /// <param name="definition">The magic effect definition.</param>
    /// <returns><c>true</c> if the effect should be persisted across sessions; otherwise, <c>false</c>.</returns>
    internal static bool IsPersistableEffect(GameConfiguration gameConfiguration, MagicEffectDefinition definition)
    {
        if (definition is GameMasterMagicEffectDefinition
            || definition.StopByDeath
            || !definition.SendDuration
            || definition.PowerUpDefinitions.Count == 0)
        {
            return false;
        }

        return gameConfiguration.Items.Any(item => item.ConsumeEffect?.Number == definition.Number);
    }

    private static int ClampDurationSeconds(TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
        {
            return 0;
        }

        return duration.TotalSeconds >= int.MaxValue ? int.MaxValue : (int)Math.Ceiling(duration.TotalSeconds);
    }
}
