// <copyright file="ChineseLocalizationSupport.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.ForkSupport;

using System.Globalization;
using System.Text;
using MUnique.OpenMU.GameLogic.Properties;

/// <summary>
/// Centralized Simplified Chinese (zh-CN) compatibility helpers for OpenMU-YANG.
/// Keeping these helpers in one fork-owned file keeps upstream diffs minimal and merge-safe.
/// </summary>
public static class ChineseLocalizationSupport
{
    /// <summary>
    /// The maximum UTF-8 byte length for a character name in standard MU Online fixed-width packets.
    /// Each Simplified Chinese character uses 3 bytes in UTF-8, allowing up to 3 Chinese characters (9 bytes).
    /// </summary>
    public const int MaxCharacterNameUtf8Bytes = 10;

    /// <summary>
    /// The maximum UTF-8 byte length for a guild name in standard MU Online fixed-width packets.
    /// Each Simplified Chinese character uses 3 bytes in UTF-8, allowing up to 2 Chinese characters (6 bytes)
    /// or mixed Chinese/ASCII within 8 bytes.
    /// </summary>
    public const int MaxGuildNameUtf8Bytes = 8;

    /// <summary>
    /// Default character name pattern allowing either:
    /// - 3 to 10 ASCII letters/digits, OR
    /// - 2 to 10 characters containing at least one CJK Unified Ideograph (U+4E00..U+9FFF) mixed with ASCII letters/digits.
    /// Combined with <see cref="MaxCharacterNameUtf8Bytes"/> (10 UTF-8 bytes), this prevents packet truncation corruption.
    /// </summary>
    public const string DefaultCharacterNameRegex = @"^(?:[a-zA-Z0-9]{3,10}|(?=.*[\u4e00-\u9fff])[a-zA-Z0-9\u4e00-\u9fff]{2,10})$";

    /// <summary>
    /// Validates that a name fits within a fixed-width UTF-8 packet slot without truncation artifacts.
    /// </summary>
    /// <param name="name">The name to validate.</param>
    /// <param name="maxUtf8Bytes">The maximum allowed UTF-8 byte length.</param>
    /// <returns><c>true</c>, if the name fits safely in UTF-8; otherwise, <c>false</c>.</returns>
    public static bool IsValidUtf8PacketName(string name, int maxUtf8Bytes)
    {
        if (string.IsNullOrEmpty(name))
        {
            return false;
        }

        // U+FFFD appears when a fixed-byte packet truncated a multi-byte UTF-8 sequence on the wire.
        if (name.Contains('\uFFFD', StringComparison.Ordinal))
        {
            return false;
        }

        if (name.Any(char.IsControl))
        {
            return false;
        }

        return Encoding.UTF8.GetByteCount(name) <= maxUtf8Bytes;
    }

    /// <summary>
    /// Validates a guild name for non-empty content and safe UTF-8 wire encoding (max 8 bytes).
    /// </summary>
    /// <param name="guildName">The guild name.</param>
    /// <returns><c>true</c>, if the guild name is valid; otherwise, <c>false</c>.</returns>
    public static bool IsValidGuildName(string guildName)
    {
        return !string.IsNullOrWhiteSpace(guildName)
               && IsValidUtf8PacketName(guildName, MaxGuildNameUtf8Bytes);
    }

    /// <summary>
    /// Resolves an account's stored <c>LanguageIsoCode</c> (e.g. <c>"zh"</c>, <c>"zh-CN"</c>, <c>"de"</c>)
    /// to a concrete culture so .NET <see cref="System.Resources.ResourceManager"/> finds specific
    /// resource satellites like <c>PlayerMessage.zh-CN.resx</c> instead of falling back from neutral <c>"zh"</c> to English.
    /// </summary>
    /// <param name="languageIsoCode">The language code stored on the account.</param>
    /// <returns>The resolved <see cref="CultureInfo"/>.</returns>
    public static CultureInfo ResolvePlayerCulture(string? languageIsoCode)
    {
        if (string.IsNullOrWhiteSpace(languageIsoCode))
        {
            return CultureInfo.CurrentCulture;
        }

        var available = CultureHelper.GetAvailableCultures<PlayerMessage>();
        var exactAvailable = available.FirstOrDefault(cu => string.Equals(cu.Name, languageIsoCode, StringComparison.OrdinalIgnoreCase));
        if (exactAvailable is not null)
        {
            return exactAvailable;
        }

        var isoAvailable = available.FirstOrDefault(cu =>
            string.Equals(cu.TwoLetterISOLanguageName, languageIsoCode, StringComparison.OrdinalIgnoreCase)
            || string.Equals(cu.ThreeLetterISOLanguageName, languageIsoCode, StringComparison.OrdinalIgnoreCase));
        if (isoAvailable is not null)
        {
            return isoAvailable;
        }

        return CultureInfo.GetCultures(CultureTypes.AllCultures)
            .FirstOrDefault(cu =>
                string.Equals(cu.Name, languageIsoCode, StringComparison.OrdinalIgnoreCase)
                || string.Equals(cu.TwoLetterISOLanguageName, languageIsoCode, StringComparison.OrdinalIgnoreCase)
                || string.Equals(cu.ThreeLetterISOLanguageName, languageIsoCode, StringComparison.OrdinalIgnoreCase))
            ?? CultureInfo.CurrentCulture;
    }
}
