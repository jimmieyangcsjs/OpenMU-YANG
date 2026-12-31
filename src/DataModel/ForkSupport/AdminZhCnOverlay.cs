// <copyright file="AdminZhCnOverlay.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.DataModel.ForkSupport;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>
/// Provides fork-isolated Simplified Chinese captions, operational descriptions, entity display hints,
/// plugin terminology overrides, and common admin error translations without modifying upstream resources.
/// </summary>
public static class AdminZhCnOverlay
{
    private const string ResourceName = "MUnique.OpenMU.DataModel.ForkSupport.AdminZhCnOverlay.json";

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
    /// Tries to resolve a Simplified Chinese model resource caption or description override.
    /// </summary>
    /// <param name="key">The model resource key (for example <c>GameConfiguration_ExperienceRate_Description</c>).</param>
    /// <param name="culture">The optional target culture.</param>
    /// <returns>The localized text override, or <c>null</c> when not applicable.</returns>
    public static string? TryGetModelResource(string key, CultureInfo? culture = null)
    {
        if (string.IsNullOrEmpty(key) || !IsSimplifiedChinese(culture))
        {
            return null;
        }

        return Data.Value.ModelResources.TryGetValue(key, out var value) ? value : null;
    }

    /// <summary>
    /// Tries to get a Simplified Chinese display hint for a pure-string configuration entity value
    /// without altering the underlying stored value.
    /// </summary>
    /// <param name="entityType">The runtime entity type (walks base types to handle generated proxies).</param>
    /// <param name="rawValue">The stored English string value.</param>
    /// <param name="culture">The optional target culture.</param>
    /// <returns>The localized display hint, or <c>null</c> when not found or not in Simplified Chinese.</returns>
    public static string? TryGetEntityDisplayName(Type entityType, string? rawValue, CultureInfo? culture = null)
    {
        if (string.IsNullOrEmpty(rawValue) || !IsSimplifiedChinese(culture))
        {
            return null;
        }

        var map = Data.Value.EntityDisplayNames;
        for (Type? current = entityType; current is not null; current = current.BaseType)
        {
            if (map.TryGetValue(current.Name, out var entries)
                && entries.TryGetValue(rawValue, out var localized))
            {
                return localized;
            }
        }

        return null;
    }

    /// <summary>
    /// Applies Simplified Chinese overrides and terminology normalization to plugin names and descriptions.
    /// </summary>
    /// <param name="plugInKey">The optional <c>DisplayAttribute</c> resource key.</param>
    /// <param name="text">The already-resolved localized plugin text.</param>
    /// <param name="culture">The optional target culture.</param>
    /// <returns>The normalized Simplified Chinese text, or the original <paramref name="text"/>.</returns>
    public static string? LocalizePlugInText(string? plugInKey, string? text, CultureInfo? culture = null)
    {
        if (!IsSimplifiedChinese(culture))
        {
            return text;
        }

        if (!string.IsNullOrEmpty(plugInKey)
            && Data.Value.PlugInOverrides.TryGetValue(plugInKey, out var exact))
        {
            return exact;
        }

        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var result = text;
        foreach (var (from, to) in Data.Value.PlugInTermReplacements)
        {
            if (result.Contains(from, StringComparison.Ordinal))
            {
                result = result.Replace(from, to, StringComparison.Ordinal);
            }
        }

        return result;
    }

    /// <summary>
    /// Translates common English administrative error or status messages into Simplified Chinese.
    /// Handles exact matches, regex patterns, and wrapped error suffixes after a colon.
    /// </summary>
    /// <param name="message">The message to display.</param>
    /// <param name="culture">The optional target culture.</param>
    /// <returns>The translated message when matched in Simplified Chinese; otherwise the original message.</returns>
    public static string TranslateAdminMessage(string message, CultureInfo? culture = null)
    {
        if (string.IsNullOrEmpty(message) || !IsSimplifiedChinese(culture))
        {
            return message;
        }

        var direct = TranslateSingle(message);
        if (direct is not null)
        {
            return direct;
        }

        foreach (var sep in new[] { "：", ": " })
        {
            var idx = message.IndexOf(sep, StringComparison.Ordinal);
            if (idx >= 0 && idx + sep.Length < message.Length)
            {
                var suffix = message[(idx + sep.Length)..];
                var translatedSuffix = TranslateSingle(suffix);
                if (translatedSuffix is not null)
                {
                    return string.Concat(message[..(idx + sep.Length)], translatedSuffix);
                }
            }
        }

        return message;
    }

    private static string? TranslateSingle(string text)
    {
        var data = Data.Value;
        if (data.AdminErrorExact.TryGetValue(text, out var exact))
        {
            return exact;
        }

        foreach (var (regex, replacement) in data.AdminErrorPatterns)
        {
            if (regex.IsMatch(text))
            {
                return regex.Replace(text, replacement);
            }
        }

        return null;
    }

    private static OverlayData Load()
    {
        using var stream = typeof(AdminZhCnOverlay).Assembly.GetManifestResourceStream(ResourceName);
        if (stream is null)
        {
            return new OverlayData();
        }

        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;
        return new OverlayData(
            ReadStringMap(root, "modelResources"),
            ReadNestedStringMap(root, "entityDisplayNames"),
            ReadStringMap(root, "plugInOverrides"),
            ReadPairs(root, "plugInTermReplacements"),
            ReadStringMap(root, "adminErrorExact"),
            ReadPatterns(root, "adminErrorPatterns"));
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

    private static Dictionary<string, Dictionary<string, string>> ReadNestedStringMap(JsonElement root, string propertyName)
    {
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        if (!root.TryGetProperty(propertyName, out var element) || element.ValueKind != JsonValueKind.Object)
        {
            return result;
        }

        foreach (var group in element.EnumerateObject())
        {
            if (group.Value.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var inner = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var entry in group.Value.EnumerateObject())
            {
                if (entry.Value.ValueKind == JsonValueKind.String && entry.Value.GetString() is { } value)
                {
                    inner[entry.Name] = value;
                }
            }

            result[group.Name] = inner;
        }

        return result;
    }

    private static List<(string From, string To)> ReadPairs(JsonElement root, string propertyName)
    {
        var result = new List<(string, string)>();
        if (!root.TryGetProperty(propertyName, out var element) || element.ValueKind != JsonValueKind.Array)
        {
            return result;
        }

        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Array && item.GetArrayLength() == 2)
            {
                var from = item[0].GetString();
                var to = item[1].GetString();
                if (!string.IsNullOrEmpty(from) && to is not null)
                {
                    result.Add((from, to));
                }
            }
        }

        return result;
    }

    private static List<(Regex Pattern, string Replacement)> ReadPatterns(JsonElement root, string propertyName)
    {
        var result = new List<(Regex, string)>();
        if (!root.TryGetProperty(propertyName, out var element) || element.ValueKind != JsonValueKind.Array)
        {
            return result;
        }

        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Array && item.GetArrayLength() == 2)
            {
                var pattern = item[0].GetString();
                var replacement = item[1].GetString();
                if (!string.IsNullOrEmpty(pattern) && replacement is not null)
                {
                    result.Add((new Regex(pattern, RegexOptions.Compiled | RegexOptions.CultureInvariant), replacement));
                }
            }
        }

        return result;
    }

    private sealed class OverlayData
    {
        public OverlayData()
            : this(
                new Dictionary<string, string>(StringComparer.Ordinal),
                new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal),
                new Dictionary<string, string>(StringComparer.Ordinal),
                new List<(string, string)>(),
                new Dictionary<string, string>(StringComparer.Ordinal),
                new List<(Regex, string)>())
        {
        }

        public OverlayData(
            Dictionary<string, string> modelResources,
            Dictionary<string, Dictionary<string, string>> entityDisplayNames,
            Dictionary<string, string> plugInOverrides,
            List<(string From, string To)> plugInTermReplacements,
            Dictionary<string, string> adminErrorExact,
            List<(Regex Pattern, string Replacement)> adminErrorPatterns)
        {
            this.ModelResources = modelResources;
            this.EntityDisplayNames = entityDisplayNames;
            this.PlugInOverrides = plugInOverrides;
            this.PlugInTermReplacements = plugInTermReplacements;
            this.AdminErrorExact = adminErrorExact;
            this.AdminErrorPatterns = adminErrorPatterns;
        }

        public Dictionary<string, string> ModelResources { get; }

        public Dictionary<string, Dictionary<string, string>> EntityDisplayNames { get; }

        public Dictionary<string, string> PlugInOverrides { get; }

        public List<(string From, string To)> PlugInTermReplacements { get; }

        public Dictionary<string, string> AdminErrorExact { get; }

        public List<(Regex Pattern, string Replacement)> AdminErrorPatterns { get; }
    }
}
