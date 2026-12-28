// <copyright file="ExperienceSealRules.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.ForkSupport;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// Enforces class eligibility and cross-tier mutual exclusion for experience seals:
/// normal seals (13/43, 13/44, 13/62) stack with each other and are restricted to non-master classes;
/// master seals (13/93, 13/94) stack with each other and are restricted to master classes;
/// normal and master experience seals never remain active at the same time.
/// Seal of Sustenance (13/45, effect 31) is available to both normal and master classes and stacks freely.
/// </summary>
internal static class ExperienceSealRules
{
    /// <summary>
    /// MagicEffectDefinition numbers for normal experience seals (13/43, 13/44, 13/62).
    /// Seal of Sustenance (13/45, effect 31) is intentionally excluded so both normal and master classes can use it.
    /// </summary>
    internal static readonly IReadOnlySet<short> NormalSealEffectNumbers = new HashSet<short>
    {
        29, // Seal of Ascension (13/43)
        30, // Seal of Wealth (13/44)
        87, // Seal of Healing (13/62)
    };

    /// <summary>
    /// MagicEffectDefinition numbers for master experience seals (13/93, 13/94).
    /// </summary>
    internal static readonly IReadOnlySet<short> MasterSealEffectNumbers = new HashSet<short>
    {
        101, // Master Seal of Ascension (13/93)
        102, // Master Seal of Wealth (13/94)
    };

    /// <summary>
    /// Checks whether the given effect belongs to the normal experience seal tier.
    /// </summary>
    /// <param name="effect">The magic effect definition.</param>
    /// <returns><c>true</c> if it is a normal experience seal; otherwise, <c>false</c>.</returns>
    public static bool IsNormalExperienceSeal(MagicEffectDefinition effect)
        => NormalSealEffectNumbers.Contains(effect.Number);

    /// <summary>
    /// Checks whether the given effect belongs to the master experience seal tier.
    /// </summary>
    /// <param name="effect">The magic effect definition.</param>
    /// <returns><c>true</c> if it is a master experience seal; otherwise, <c>false</c>.</returns>
    public static bool IsMasterExperienceSeal(MagicEffectDefinition effect)
        => MasterSealEffectNumbers.Contains(effect.Number);

    /// <summary>
    /// Determines whether the player's current character class may activate the given effect.
    /// Non-seal effects are always allowed.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="effect">The incoming effect definition.</param>
    /// <param name="errorMessage">The localized error message when blocked; otherwise <c>null</c>.</param>
    /// <returns><c>true</c> if allowed; otherwise, <c>false</c>.</returns>
    public static bool CanUseSeal(Player player, MagicEffectDefinition effect, out string? errorMessage)
    {
        var isNormal = IsNormalExperienceSeal(effect);
        var isMasterSeal = IsMasterExperienceSeal(effect);
        if (!isNormal && !isMasterSeal)
        {
            errorMessage = null;
            return true;
        }

        var isMasterClass = player.SelectedCharacter?.CharacterClass?.IsMasterClass == true;
        if (isNormal && isMasterClass)
        {
            errorMessage = "大师职业无法使用普通经验印章，请使用大师经验印章。";
            return false;
        }

        if (isMasterSeal && !isMasterClass)
        {
            errorMessage = "仅大师职业可使用大师经验印章，普通角色请使用普通经验印章。";
            return false;
        }

        errorMessage = null;
        return true;
    }

    /// <summary>
    /// Disposes any active experience seals from the opposite tier before activating <paramref name="incoming"/>.
    /// Seals within the same tier are kept so they stack freely.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="incoming">The effect about to be activated.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static async ValueTask RemoveConflictingSealsAsync(Player player, MagicEffectDefinition incoming)
    {
        var incomingNormal = IsNormalExperienceSeal(incoming);
        var incomingMaster = IsMasterExperienceSeal(incoming);
        if (!incomingNormal && !incomingMaster)
        {
            return;
        }

        var opposite = incomingNormal ? MasterSealEffectNumbers : NormalSealEffectNumbers;
        var conflicting = player.MagicEffectList
            .GetActiveEffectsSnapshot()
            .Where(e => !e.IsDisposed && !e.IsDisposing && opposite.Contains(e.Definition.Number))
            .ToList();

        foreach (var effect in conflicting)
        {
            await effect.DisposeAsync().ConfigureAwait(false);
        }
    }
}
