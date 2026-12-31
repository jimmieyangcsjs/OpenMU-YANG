// <copyright file="AttributeZhCnOverlay.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.AttributeSystem.ForkSupport;

using System.Globalization;
using System.Text.Json;

/// <summary>
/// Provides fork-isolated Simplified Chinese names and operational descriptions for built-in
/// <see cref="AttributeDefinition"/> entries without editing upstream resource files.
/// </summary>
internal static class AttributeZhCnOverlay
{
    private const string ResourceName = "MUnique.OpenMU.AttributeSystem.ForkSupport.AttributeZhCnOverlay.json";

    private static readonly Lazy<OverlayData> Data = new(Load);

    /// <summary>
    /// Determines whether the specified culture uses Simplified Chinese.
    /// </summary>
    /// <param name="culture">The culture to inspect; falls back to <see cref="CultureInfo.CurrentUICulture"/>.</param>
    /// <returns><c>true</c> for <c>zh-CN</c>, <c>zh-Hans</c>, or neutral <c>zh</c>; otherwise <c>false</c>.</returns>
    public static bool IsSimplifiedChinese(CultureInfo? culture = null)
    {
        var name = (culture ?? CultureInfo.CurrentUICulture).Name;
        return name.Equals("zh-CN", StringComparison.OrdinalIgnoreCase)
               || name.Equals("zh", StringComparison.OrdinalIgnoreCase)
               || name.StartsWith("zh-Hans", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Tries to get a Simplified Chinese display name override for an attribute designation.
    /// </summary>
    /// <param name="designation">The stored English attribute designation.</param>
    /// <param name="culture">The optional target culture.</param>
    /// <returns>The localized name override, or <c>null</c> when not applicable.</returns>
    public static string? TryGetName(string? designation, CultureInfo? culture = null)
    {
        if (string.IsNullOrEmpty(designation) || !IsSimplifiedChinese(culture))
        {
            return null;
        }

        return Data.Value.Names.TryGetValue(designation, out var localized) ? localized : null;
    }

    /// <summary>
    /// Tries to get a Simplified Chinese operational description for an attribute without overwriting customized descriptions.
    /// </summary>
    /// <param name="designation">The stored English attribute designation.</param>
    /// <param name="originalDescription">The attribute's current stored description.</param>
    /// <param name="neutralResourceDescription">The upstream neutral resource description, if any.</param>
    /// <param name="culture">The optional target culture.</param>
    /// <returns>The localized description, or <c>null</c> when customized or not applicable.</returns>
    public static string? TryGetDescription(
        string? designation,
        string? originalDescription,
        string? neutralResourceDescription,
        CultureInfo? culture = null)
    {
        if (string.IsNullOrEmpty(designation) || !IsSimplifiedChinese(culture))
        {
            return null;
        }

        if (!Data.Value.Descriptions.TryGetValue(designation, out var localized))
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(originalDescription))
        {
            return localized;
        }

        if (string.Equals(originalDescription, neutralResourceDescription, StringComparison.Ordinal))
        {
            return localized;
        }

        if (Data.Value.BuiltInDescriptions.TryGetValue(designation, out var known)
            && known.Contains(originalDescription, StringComparer.Ordinal))
        {
            return localized;
        }

        return null;
    }

    private static OverlayData Load()
    {
        using var stream = typeof(AttributeZhCnOverlay).Assembly.GetManifestResourceStream(ResourceName);
        if (stream is null)
        {
            return new OverlayData();
        }

        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;
        var names = ReadStringMap(root, "names");
        var descriptions = ReadStringMap(root, "descriptions");
        var builtInDescriptions = ReadStringArrayMap(root, "builtInDescriptions");
        return new OverlayData(names, descriptions, builtInDescriptions);
    }

    private static Dictionary<string, string> ReadStringMap(JsonElement root, string propertyName)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!root.TryGetProperty(propertyName, out var element) || element.ValueKind != JsonValueKind.Object)
        {
            return result;
        }

        foreach (var prop in element.EnumerateObject())
        {
            if (prop.Value.ValueKind == JsonValueKind.String && prop.Value.GetString() is { } value)
            {
                result[prop.Name] = value;
            }
        }

        return result;
    }

    private static Dictionary<string, HashSet<string>> ReadStringArrayMap(JsonElement root, string propertyName)
    {
        var result = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        if (!root.TryGetProperty(propertyName, out var element) || element.ValueKind != JsonValueKind.Object)
        {
            return result;
        }

        foreach (var prop in element.EnumerateObject())
        {
            if (prop.Value.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in prop.Value.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && item.GetString() is { } value)
                {
                    set.Add(value);
                }
            }

            result[prop.Name] = set;
        }

        return result;
    }

    private sealed class OverlayData
    {
        public OverlayData()
            : this(
                new Dictionary<string, string>(StringComparer.Ordinal),
                new Dictionary<string, string>(StringComparer.Ordinal),
                new Dictionary<string, HashSet<string>>(StringComparer.Ordinal))
        {
        }

        public OverlayData(
            Dictionary<string, string> names,
            Dictionary<string, string> descriptions,
            Dictionary<string, HashSet<string>> builtInDescriptions)
        {
            this.Names = names;
            this.Descriptions = descriptions;
            this.BuiltInDescriptions = builtInDescriptions;
        }

        public Dictionary<string, string> Names { get; }

        public Dictionary<string, string> Descriptions { get; }

        public Dictionary<string, HashSet<string>> BuiltInDescriptions { get; }
    }
}
