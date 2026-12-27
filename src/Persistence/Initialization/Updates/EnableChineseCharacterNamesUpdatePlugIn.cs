// <copyright file="EnableChineseCharacterNamesUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.ForkSupport;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Updates the default ASCII-only <see cref="GameConfiguration.CharacterNameRegex"/> to allow
/// Simplified Chinese (CJK) and mixed Chinese/ASCII character names within the 10-byte UTF-8 packet limit.
/// Custom regexes modified by administrators are left untouched.
/// </summary>
[PlugIn]
[Display(Name = PlugInName, Description = PlugInDescription)]
[Guid("FBF49B37-7204-4334-83C1-848F38209135")]
public class EnableChineseCharacterNamesUpdatePlugIn : UpdatePlugInBase
{
    /// <summary>
    /// The plug-in name.
    /// </summary>
    internal const string PlugInName = "启用简体中文角色名支持";

    /// <summary>
    /// The plug-in description.
    /// </summary>
    internal const string PlugInDescription = "将默认的纯英文角色名正则升级为支持简体中文与中英文混排（2~10 字符，受 10 字节 UTF-8 包长上限约束，最多 3 个汉字）。若管理员已自定义正则则保持不变。";

    private const string LegacyDefaultRegex = "^[a-zA-Z0-9]{3,10}$";

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInName;

    /// <inheritdoc />
    public override string Description => PlugInDescription;

    /// <inheritdoc />
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 27, 4, 5, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        if (string.Equals(gameConfiguration.CharacterNameRegex, LegacyDefaultRegex, StringComparison.Ordinal))
        {
            gameConfiguration.CharacterNameRegex = ChineseLocalizationSupport.DefaultCharacterNameRegex;
        }

        return ValueTask.CompletedTask;
    }
}
